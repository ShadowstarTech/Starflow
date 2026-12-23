"""Looks after the shared flows folder.

  python tools/flows.py show FILE     print a published flow and what to look at before approving it
  python tools/flows.py add FILE      add it: the flow file, index.json, and the table in flows/README.md
  python tools/flows.py table         rebuild the table from index.json (--check only compares)

FILE is what the Publish service holds for one flow: JSON with name, about, author, and code.
"""
from __future__ import annotations

import base64
import gzip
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

# Card types that need another plugin. A test in Starflow.Tests holds this against the plugin's own list.
NEEDS = {
    "glamour": "Glamourer", "glamour-revert": "Glamourer",
    "penumbra-mod": "Penumbra", "penumbra-collection": "Penumbra", "penumbra-reset": "Penumbra",
    "lifestream": "Lifestream",
}


def unpack(code: str) -> dict:
    code = code.strip()
    if not code.startswith("SF1."):
        raise SystemExit("Not a Starflow share code.")
    raw = base64.urlsafe_b64decode(code[4:] + "=" * (-len(code[4:]) % 4))
    with gzip.GzipFile(fileobj=io.BytesIO(raw)) as gz:
        text = gz.read(UNPACKED_MAX + 1)
    if len(text) > UNPACKED_MAX:
        raise SystemExit("Too big.")
    flow = json.loads(text)
    if not isinstance(flow, dict) or not flow.get("Cards"):
        raise SystemExit("Not one flow with cards.")
    return flow


def load(path: str) -> tuple[dict, dict]:
    sent = json.loads(Path(path).read_text(encoding="utf-8"))
    return sent, unpack(sent["code"])


def needs(flow: dict) -> list[str]:
    found = []
    for card in flow["Cards"]:
        kind, value, option = card["Type"], (card.get("Value") or "").strip(), card.get("Option") or ""
        if kind in NEEDS:
            name = NEEDS[kind]
        elif kind in ("plugin-set", "plugin-setting"):
            name = value
        elif kind in ("plugin-read", "plugin-event", "plugin-call"):
            name = value.split(".")[0]
        elif kind == "plugin-control":
            name = value if option in ("open-main", "open-config") else "PandorasBox" if option == "pandora-feature" else "YesAlready"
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
        text = " ".join(str(card.get(k) or "") for k in ("Value", "Option", "Extra", "Note"))
        where = f"{card['Section']}: {kind}"
        if kind == "command":
            notes.append(f"{where} sends {value!r}")
        elif kind in ("plugin-call", "plugin-control", "plugin-set", "collection"):
            notes.append(f"{where} changes a plugin: {text.strip()!r}")
        elif kind in ("logout", "close-game", "lifestream", "webhook"):
            notes.append(f"{where} {value!r}")
        elif kind == "setting":
            notes.append(f"{where} writes {value} = {card.get('Extra')}")
        elif kind in ("chat", "emote", "nearby-name", "character"):
            notes.append(f"{where} other people can set this off, or it names someone: {text.strip()!r}")
        if re.search(r"://|www\.|/api/webhooks", text, re.I):
            notes.append(f"{where} HAS A LINK: {text.strip()!r}")
    return notes


def show(path: str) -> int:
    sent, flow = load(path)
    print(f"{sent['name']}\n  {sent['about']}\n  by {sent.get('author') or '(no name)'}   needs: {', '.join(needs(flow)) or 'nothing'}")
    print(f"  mode {flow.get('Mode')}, on stop {flow.get('OnStop')}, priority {flow.get('Priority', 0)}, ignores quiet: {flow.get('IgnoreQuiet', False)}")
    for section in SECTIONS:
        for card in (c for c in flow["Cards"] if c["Section"] == section):
            kept = {k: v for k, v in card.items() if v not in ("", None, False, 0) and k not in ("Id", "Section", "Type") and (k, v) not in (("Repeat", 1), ("Flag", True))}
            print(f"  {section:<6} {card['Type']:<20} {json.dumps(kept, ensure_ascii=False)}")
    print("Look at:" if look(flow) else "Nothing stands out.")
    for note in look(flow):
        print("  - " + note)
    return 0


def read_index() -> list[dict]:
    try:
        entries = json.loads((FOLDER / "index.json").read_text(encoding="utf-8"))
    except json.JSONDecodeError as error:
        raise SystemExit(f"flows/index.json is broken, so nobody can load the list: {error}")
    for entry in entries:
        if not (FOLDER / entry["File"]).is_file():
            raise SystemExit(f"flows/index.json lists {entry['File']}, which isn't in the folder.")
    return entries


def write_index(entries: list[dict]) -> None:
    rows = ",\n".join("  { " + ", ".join(f"{json.dumps(k)}: {json.dumps(v, ensure_ascii=False)}" for k, v in e.items()) + " }" for e in entries)
    (FOLDER / "index.json").write_text(f"[\n{rows}\n]\n", encoding="utf-8", newline="\n")


def safe(text: str) -> str:
    """Player text as plain text in a Markdown table."""
    text = re.sub(r"\s+", " ", text).strip().replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")
    return re.sub(r"([\\`*_\[\]|~!#])", r"\\\1", text)


def table(check: bool = False) -> int:
    rows = ["| Flow | What it does | Needs | By |", "|:--|:--|:--|:--|"]
    for e in sorted(read_index(), key=lambda e: e["Name"].lower()):
        rows.append(f"| [{safe(e['Name'])}]({e['File']}) | {safe(e.get('Description', ''))} | {safe(', '.join(e.get('Needs') or []))} | {safe(e.get('Author', ''))} |")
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


def add(path: str) -> int:
    sent, flow = load(path)
    entries = read_index()
    plain = unicodedata.normalize("NFKD", sent["name"]).encode("ascii", "ignore").decode()
    slug = re.sub(r"[^a-z0-9]+", "-", plain.lower()).strip("-")[:50].strip("-") or "flow"
    taken = {p.name.lower() for p in FOLDER.iterdir()}
    name, n = f"{slug}.json", 2
    while name in taken or name == "index.json":
        name, n = f"{slug}-{n}.json", n + 1

    flow.update(Id=uuid.uuid4().hex, Name=sent["name"], Notes=sent["about"], Folder="", Enabled=False)
    (FOLDER / name).write_text(json.dumps(flow, indent=2, ensure_ascii=False) + "\n", encoding="utf-8", newline="\n")
    entries.append({"File": name, "Name": sent["name"], "Description": sent["about"], "Needs": needs(flow), "Author": sent.get("author") or "A player"})
    write_index(entries)
    print(f"Added flows/{name}")
    table()
    print("Now run the check: dotnet test Starflow.Tests --filter RepoIndexMatchesFiles")
    return 0


def main() -> int:
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    args = sys.argv[1:]
    if len(args) == 2 and args[0] in ("show", "add"):
        return {"show": show, "add": add}[args[0]](args[1])
    if args and args[0] == "table":
        return table("--check" in args)
    print(__doc__)
    return 2


if __name__ == "__main__":
    raise SystemExit(main())
