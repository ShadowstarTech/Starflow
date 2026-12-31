"""Looks after the shared flows folder.

  python tools/flows.py show FILE     print a published flow and what to look at before approving it
  python tools/flows.py add FILE [GROUP]   add it: the code file, index.json, and the tables in flows/README.md
  python tools/flows.py table         rebuild the tables from index.json (--check only compares)

FILE is one row from the Publish form as JSON: name, about, credit, and code.
Each listing is one line in its own .txt file: the same SF1. code Starflow copies and imports. It holds one flow, or every
flow in a folder.
A code is short, not secret. Anyone can unpack it, so nothing private belongs in one.
"""
from __future__ import annotations

import base64
import gzip
import hashlib
import io
import json
import re
import sys
import unicodedata
import uuid
from pathlib import Path

FOLDER = Path(__file__).resolve().parent.parent / "flows"
START, END = "<!-- FLOWS:START -->", "<!-- FLOWS:END -->"
UNPACKED_MAX = 512 * 1024
SECTIONS = ("When", "Do", "Until", "After")

# Headings in the list, in this order. SharedIndex.cs has the same names, and a test compares them.
GROUPS = ("Alerts", "Status", "Social", "Duties", "Sound and Display", "Looks", "Travel", "More")

# Card types that need another plugin. A test in Starflow.Tests holds this against the plugin's own list.
NEEDS = {
    "glamour": "Glamourer", "glamour-revert": "Glamourer", "glamour-item": "Glamourer", "glamour-show": "Glamourer",
    "penumbra-mod": "Penumbra", "penumbra-collection": "Penumbra", "penumbra-reset": "Penumbra",
    "lifestream": "Lifestream",
    "moodle": "Moodles", "moodle-on": "Moodles", "moodle-keep": "Moodles", "moodle-made": "Moodles", "moodle-moment": "Moodles", "look-change": "Glamourer",
}


# The first word of each ready-made command in PopularCommands.cs.
COMMANDS = {
    "/delvui": "DelvUI", "/porch": "orchestrion", "/petname": "PetRenamer", "/heels": "SimpleHeels", "/tweaks": "SimpleTweaksPlugin", "/splatoon": "Splatoon",
    "/disabletts": "TextToTalk", "/enabletts": "TextToTalk", "/canceltts": "TextToTalk", "/tttpreset": "TextToTalk",
    "/umbra-toolbar-profile": "Umbra", "/umbra-aux": "Umbra",
}
CONTROLS = {"pandora-feature": "PandorasBox", "orchestrion-song": "orchestrion", "customize-profile": "CustomizePlus"}


def unpack(code: str) -> list[dict]:
    code = code.strip()
    if not code.startswith("SF1."):
        raise SystemExit("Not a Starflow share code.")
    raw = base64.urlsafe_b64decode(code[4:] + "=" * (-len(code[4:]) % 4))
    with gzip.GzipFile(fileobj=io.BytesIO(raw)) as gz:
        text = gz.read(UNPACKED_MAX + 1)
    if len(text) > UNPACKED_MAX:
        raise SystemExit("Too big.")
    flows = json.loads(text)
    flows = flows if isinstance(flows, list) else [flows]
    if not flows or not all(isinstance(flow, dict) and flow.get("Cards") for flow in flows):
        raise SystemExit("Not flows with cards.")
    return flows


def pack(flows: dict | list[dict]) -> str:
    if isinstance(flows, list) and len(flows) == 1:
        flows = flows[0]
    raw = json.dumps(flows, separators=(",", ":"), ensure_ascii=False).encode("utf-8")
    return "SF1." + base64.urlsafe_b64encode(gzip.compress(raw, 9, mtime=0)).decode().rstrip("=")


def mark(code: str) -> str:
    """Changes when the file does. SharedIndex.cs works it out the same way."""
    return hashlib.sha256(code.strip().encode("utf-8")).hexdigest()[:10]


def same(a: list[dict], b: list[dict]) -> bool:
    """Whether two listings do the same thing, whatever they are called."""
    def bare(flow: dict) -> list:
        return [{k: v for k, v in card.items() if k not in ("Id", "Note")} for card in flow["Cards"]]
    return [bare(f) for f in a] == [bare(f) for f in b]


def load(path: str) -> tuple[dict, list[dict]]:
    sent = json.loads(Path(path).read_text(encoding="utf-8"))
    return sent, unpack(sent["code"])


def needs(flows: dict | list[dict]) -> list[str]:
    found = []
    for card in (c for flow in (flows if isinstance(flows, list) else [flows]) for c in flow["Cards"]):
        kind, value, option = card["Type"], (card.get("Value") or "").strip(), card.get("Option") or ""
        if kind in NEEDS:
            name = NEEDS[kind]
        elif kind in ("plugin-set", "plugin-setting", "plugin-live"):
            name = value
        elif kind in ("plugin-read", "plugin-event", "plugin-call"):
            name = value.split(".")[0]
        elif kind == "save-value" and card.get("Number") == 2:
            name = value.split(".")[0]
        elif kind == "save-value" and card.get("Number") == 3:
            name = value
        elif kind == "title" and option == "honorific":
            name = "Honorific"
        elif kind == "plugin-control":
            name = value if option in ("open-main", "open-config") else CONTROLS.get(option, "YesAlready")
        elif kind == "command" and value.split(" ")[0] in COMMANDS:
            name = COMMANDS[value.split(" ")[0]]
        else:
            continue
        if name and name not in found:
            found.append(name)
    return found


def look(flow: dict) -> list[str]:
    """What a person should read before saying yes."""
    notes = []
    for card in flow["Cards"]:
        kind, value = card["Type"], card.get("Value") or ""
        text = " ".join(str(card.get(k) or "") for k in ("Value", "Option", "Extra", "Detail", "Note"))
        where = f"{card['Section']}: {kind}"
        # A card Publish emptied and switched off for the next player to fill in.
        if card.get("Off") and not (value or card.get("Option") or card.get("Extra")) and (card.get("Note") or "").startswith(("Pick your own", "Write your own", "Add your own")):
            continue
        if kind == "command":
            notes.append(f"{where} sends {value!r}")
        elif kind in ("plugin-call", "plugin-control", "plugin-set", "collection"):
            notes.append(f"{where} changes a plugin: {text.strip()!r}")
        elif kind in ("logout", "close-game", "lifestream", "webhook"):
            notes.append(f"{where} {value!r}")
        elif kind == "setting":
            notes.append(f"{where} writes {value} = {card.get('Extra')}")
        elif kind == "sound" and value:
            notes.append(f"{where} HAS A FILE PATH: {value!r}")
        elif kind == "open-link":
            notes.append(f"{where} offers to open a link: {text.strip()!r}")
        elif kind in ("chat", "emote", "ability", "nearby-name", "character", "tell", "invited", "friend"):
            notes.append(f"{where} other people can set this off, or it names someone: {text.strip()!r}")
        elif kind == "answer":
            notes.append(f"{where} answers for the player: {text.strip()!r}")
        elif kind == "flow-set":
            notes.append(f"{where} turns a flow or folder {'on' if card.get('Flag', True) else 'off'}")
        elif kind in ("notice", "speak", "search-comment", "toast", "banner", "save-value", "title") and value:
            notes.append(f"{where} typed text: {value!r}")
        if card.get("Note"):
            notes.append(f"{where} note: {card['Note']!r}")
        if re.search(r"\b[A-Z][a-z'\-]{1,14} [A-Z][A-Za-z'\-]{1,14}\b", text) and kind not in ("zone", "region", "duty", "effect", "weather", "mount", "status"):
            notes.append(f"{where} COULD BE A PLAYER'S NAME: {text.strip()!r}")
        if re.search(r"://|www\.|/api/webhooks", text, re.I):
            notes.append(f"{where} HAS A LINK: {text.strip()!r}")
    return notes


def show(path: str) -> int:
    sent, flows = load(path)
    print(f"{sent['name']}\n  {sent['about']}\n  by {sent.get('credit') or '(no name)'}   needs: {', '.join(needs(flows)) or 'nothing'}")
    for entry in read_index():
        if same(flows, unpack((FOLDER / entry["File"]).read_text(encoding="utf-8"))):
            print(f"Already shared as {entry['Name']}.")
    for flow in flows:
        if len(flows) > 1:
            print(f"\n{flow.get('Folder') or ''}/{flow['Name']}  {flow.get('Notes') or ''}")
        show_one(flow)
    return 0


def show_one(flow: dict) -> None:
    print(f"  mode {flow.get('Mode')}, on stop {flow.get('OnStop')}, priority {flow.get('Priority', 0)}, ignores quiet: {flow.get('IgnoreQuiet', False)}")
    for section in SECTIONS:
        for card in (c for c in flow["Cards"] if c["Section"] == section):
            kept = {k: v for k, v in card.items() if v not in ("", None, False, 0) and k not in ("Id", "Section", "Type") and (k, v) not in (("Repeat", 1), ("Flag", True))}
            print(f"  {section:<6} {card['Type']:<20} {json.dumps(kept, ensure_ascii=False)}")
    notes = look(flow)
    print("Look at:" if notes else "Nothing stands out.")
    for note in notes:
        print("  - " + note)


def read_index() -> list[dict]:
    try:
        entries = json.loads((FOLDER / "index.json").read_text(encoding="utf-8"))
    except json.JSONDecodeError as error:
        raise SystemExit(f"flows/index.json is broken, so nobody can load the list: {error}")
    for entry in entries:
        if not (FOLDER / entry["File"]).is_file():
            raise SystemExit(f"flows/index.json lists {entry['File']}, which isn't in the folder.")
        if entry.get("Group", GROUPS[-1]) not in GROUPS:
            raise SystemExit(f"{entry['File']} is under {entry['Group']!r}. Pick one of: {', '.join(GROUPS)}.")
    return entries


def write_index(entries: list[dict]) -> None:
    for entry in entries:
        code = (FOLDER / entry["File"]).read_text(encoding="utf-8")
        entry.pop("Flows", None)
        entry["Mark"] = mark(code)
        if (count := len(unpack(code))) > 1:
            entry["Flows"] = count
    rows = ",\n".join("  { " + ", ".join(f"{json.dumps(k)}: {json.dumps(v, ensure_ascii=False)}" for k, v in e.items()) + " }" for e in entries)
    (FOLDER / "index.json").write_text(f"[\n{rows}\n]\n", encoding="utf-8", newline="\n")


def safe(text: str) -> str:
    """Player text as plain text in a Markdown table."""
    text = re.sub(r"\s+", " ", text).strip().replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")
    return re.sub(r"([\\`*_\[\]|~!#])", r"\\\1", text)


def table(check: bool = False) -> int:
    rows = []
    entries = sorted(read_index(), key=lambda e: e["Name"].lower())
    for group in GROUPS:
        inside = [e for e in entries if e.get("Group", GROUPS[-1]) == group]
        if not inside:
            continue
        rows += ["", f"### {group}", "", "| Flow | What it does | Needs | By |", "|:--|:--|:--|:--|"]
        for e in inside:
            count = f" ({e['Flows']} flows)" if e.get("Flows", 1) > 1 else ""
            rows.append(f"| [{safe(e['Name'])}]({e['File']}){count} | {safe(e.get('Description', ''))} | {safe(', '.join(e.get('Needs') or []))} | {safe(e.get('Author', ''))} |")
    rows.append("")
    path = FOLDER / "README.md"
    before = path.read_text(encoding="utf-8")
    if START not in before or END not in before:
        raise SystemExit("flows/README.md has lost its FLOWS markers.")
    head, rest = before.split(START, 1)
    after = head + START + "\n" + "\n".join(rows) + "\n" + END + rest.split(END, 1)[1]
    if after == before:
        print("flows/README.md is up to date.")
        return 0
    if check:
        print("flows/README.md is behind. Run: python tools/flows.py table")
        return 1
    path.write_text(after, encoding="utf-8", newline="\n")
    print("Updated flows/README.md")
    return 0


def add(path: str, group: str = GROUPS[-1]) -> int:
    if group not in GROUPS:
        raise SystemExit(f"Pick one of: {', '.join(GROUPS)}.")
    sent, flows = load(path)
    entries = read_index()
    plain = unicodedata.normalize("NFKD", sent["name"]).encode("ascii", "ignore").decode()
    slug = re.sub(r"[^a-z0-9]+", "-", plain.lower()).strip("-")[:50].strip("-") or "flow"
    taken = {p.name.lower() for p in FOLDER.iterdir()}
    name, n = f"{slug}.txt", 2
    while name in taken:
        name, n = f"{slug}-{n}.txt", n + 1

    # The ids inside a folder stay, since its cards can point at each other.
    if len(flows) == 1:
        flows[0].update(Id=uuid.uuid4().hex, Name=sent["name"], Notes=sent["about"], Folder="")
    for flow in flows:
        flow["Enabled"] = False
    (FOLDER / name).write_text(pack(flows) + "\n", encoding="utf-8", newline="\n")
    entries.append({"File": name, "Name": sent["name"], "Description": sent["about"], "Needs": needs(flows), "Author": sent.get("credit") or "A player", "Group": group})
    write_index(entries)
    print(f"Added flows/{name}")
    table()
    print("Now run the check: dotnet test Starflow.Tests --filter RepoIndexMatchesFiles")
    return 0


def main() -> int:
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    args = sys.argv[1:]
    if len(args) == 2 and args[0] == "show":
        return show(args[1])
    if len(args) in (2, 3) and args[0] == "add":
        return add(*args[1:])
    if args and args[0] == "table":
        return table("--check" in args)
    print(__doc__)
    return 2


if __name__ == "__main__":
    raise SystemExit(main())
