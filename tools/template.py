#!/usr/bin/env python3
"""Shadowstar.tech repo template tool.

  python tools/template.py build            Regenerate SVG assets and README auto-blocks
  python tools/template.py build --check    Exit 1 if anything is out of date (CI)
  python tools/template.py social           Render assets/social-preview.png (needs Pillow)
  python tools/template.py rename --repo NewRepo [--owner Org] [--name "New Name"] [--tagline "..."]
                                            Re-brand every file for a new project, then build

Everything is driven by template.json at the repo root. Standard library only
(Pillow is optional and used for the social preview PNG).
"""
from __future__ import annotations

import argparse
import html
import json
import math
import random
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
CONFIG = ROOT / "template.json"
ASSETS = ROOT / "assets"
README = ROOT / "README.md"
CHANGELOG = ROOT / "CHANGELOG.md"

TITLE_FONT = "Bahnschrift, 'Segoe UI', 'Helvetica Neue', Arial, sans-serif"
MONO_FONT = "Consolas, 'Cascadia Mono', Menlo, 'DejaVu Sans Mono', monospace"

# The Shadowstar bolt: two chrome chevrons, traced from the brand mark (263 x 575 box).
BOLT_W, BOLT_H = 263, 575
BOLT_UP = [(160, 12), (15, 212), (130, 362), (80, 212)]
BOLT_LO = [(122, 200), (240, 345), (92, 555), (178, 348)]

THEMES = {
    "dark": {
        "bg": "#07080a", "edge": "#000000", "edge_op": 0.45, "glint": "#ffffff",
        "title": [("0", "#ffffff"), (".45", "#e4e7eb"), (".5", "#8d949d"), (".78", "#d3d7dc"), ("1", "#f6f7f8")],
        "shadow": "#000000", "shadow_op": ".7", "type": "#c9ced6", "cursor": "#e6e9ed", "brand": "#8b929b",
        "fade": "#07080a",
    },
    "light": {
        "bg": "#eef0f3", "edge": "#ffffff", "edge_op": 0.7, "glint": "#ffffff",
        "title": [("0", "#3b4047"), (".45", "#1d2025"), (".5", "#6b727b"), (".78", "#2a2e34"), ("1", "#4a5058")],
        "shadow": "#000000", "shadow_op": ".18", "type": "#353a41", "cursor": "#1d2025", "brand": "#5b626b",
        "fade": "#eef0f3",
    },
}


# ----------------------------------------------------------------------------- helpers
def load_config() -> dict:
    return json.loads(CONFIG.read_text(encoding="utf-8"))


def esc(text: str) -> str:
    return html.escape(str(text), quote=True)


def pts(points) -> str:
    return " ".join(f"{x:.1f},{y:.1f}" for x, y in points)


def write(path: Path, content: str, check: bool, changed: list) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    old = path.read_text(encoding="utf-8") if path.exists() else None
    if old != content:
        changed.append(path.relative_to(ROOT).as_posix())
        if not check:
            path.write_text(content, encoding="utf-8", newline="\n")


def stops(items) -> str:
    return "".join(f'<stop offset="{o}" stop-color="{c}"/>' for o, c in items)


# ----------------------------------------------------------------------------- brand pieces
def chrome_defs(p: str) -> str:
    """Gradients for the chrome bolt. `p` prefixes ids so several bolts can share a file."""
    return (
        f'<linearGradient id="{p}a" x1="0" y1="0" x2="1" y2="1">'
        + stops([("0", "#ffffff"), (".3", "#f0f2f4"), (".55", "#b4b9c0"), (".75", "#eceef1"), ("1", "#9aa0a8")])
        + "</linearGradient>"
        f'<linearGradient id="{p}b" x1="1" y1="0" x2="0" y2="1">'
        + stops([("0", "#eceef1"), (".45", "#a9aeb5"), (".8", "#6f757d"), ("1", "#c7cbd0")])
        + "</linearGradient>"
    )


def _inset(poly, k):
    cx = sum(x for x, _ in poly) / len(poly)
    cy = sum(y for _, y in poly) / len(poly)
    return [(cx + (x - cx) * k, cy + (y - cy) * k) for x, y in poly]


def bolt(x: float, y: float, height: float, p: str, shimmer: bool = True, outline: str = "#1c1f23") -> str:
    """Chrome Shadowstar bolt with bevel and an optional moving shine."""
    s = height / BOLT_H
    parts = [f'<g transform="translate({x:.1f} {y:.1f}) scale({s:.4f})">',
             f'<clipPath id="{p}clip"><polygon points="{pts(BOLT_UP)}"/><polygon points="{pts(BOLT_LO)}"/></clipPath>']
    for poly, grad, inner in ((BOLT_UP, "a", "b"), (BOLT_LO, "b", "a")):
        parts.append(f'<polygon points="{pts(poly)}" fill="url(#{p}{grad})" stroke="{outline}" '
                     f'stroke-width="6" stroke-linejoin="miter" stroke-miterlimit="4"/>')
        parts.append(f'<polygon points="{pts(_inset(poly, 0.8))}" fill="url(#{p}{inner})" opacity=".45"/>')
        parts.append(f'<polygon points="{pts(poly)}" fill="none" stroke="#ffffff" stroke-opacity=".55" stroke-width="2"/>')
    if shimmer:
        parts.append(
            f'<g clip-path="url(#{p}clip)"><rect x="-160" y="0" width="120" height="{BOLT_H}" '
            f'fill="#ffffff" opacity=".55" transform="skewX(-20)">'
            f'<animate attributeName="x" values="-200;420;420" keyTimes="0;.35;1" dur="5s" repeatCount="indefinite"/>'
            f'<animate attributeName="opacity" values="0;.6;0;0" keyTimes="0;.17;.35;1" dur="5s" repeatCount="indefinite"/>'
            f"</rect></g>")
    parts.append("</g>")
    return "".join(parts)


def lowpoly(w, h, cols, rows, seed, theme, glints=7, top_fade=False):
    """Low-poly facet field like the brand backdrop. Returns (defs, body)."""
    rnd = random.Random(seed)
    cw, rh = w / cols, h / rows
    grid = [[(
        x * cw + (rnd.uniform(-.4, .4) * cw if 0 < x < cols else 0),
        y * rh + (rnd.uniform(-.4, .4) * rh if 0 < y < rows else 0),
    ) for x in range(cols + 1)] for y in range(rows + 1)]
    tris = []
    for y in range(rows):
        for x in range(cols):
            a, b, c, d = grid[y][x], grid[y][x + 1], grid[y + 1][x], grid[y + 1][x + 1]
            tris += [(a, b, d), (a, d, c)] if rnd.random() < .5 else [(a, b, c), (b, d, c)]
    dark = theme == "dark"
    out, bright = [], []
    for t in tris:
        cx = sum(p[0] for p in t) / 3 / w
        cy = sum(p[1] for p in t) / 3 / h
        light = cx * (1 - cy * .7)  # light falls from the upper right, like the brand art
        if dark:
            v = int(10 + 26 * light + rnd.uniform(0, 12))
            if cx > .45 and rnd.random() < .035:
                v = int(rnd.uniform(70, 150))
                bright.append(t)
            col = f"#{v:02x}{min(v + 1, 255):02x}{min(v + 4, 255):02x}"
        else:
            v = int(214 + 30 * light + rnd.uniform(-6, 8))
            v = max(0, min(v, 255))
            if cx > .45 and rnd.random() < .035:
                v = 255
                bright.append(t)
            col = f"#{v:02x}{v:02x}{min(v + 2, 255):02x}"
        out.append(f'<polygon points="{pts(t)}" fill="{col}"/>')
    cfg = THEMES[theme]
    body = [f'<g stroke="{cfg["edge"]}" stroke-opacity="{cfg["edge_op"]}" stroke-width=".8" stroke-linejoin="round">',
            *out, "</g>"]
    pool = [t for t in tris if sum(p[0] for p in t) / 3 > w * .4]
    for i, t in enumerate(rnd.sample(pool, min(glints, len(pool)))):
        begin = round(i * 0.9 + rnd.uniform(0, .6), 2)
        body.append(f'<polygon points="{pts(t)}" fill="{cfg["glint"]}" opacity="0">'
                    f'<animate attributeName="opacity" values="0;.5;0;0" keyTimes="0;.12;.3;1" dur="7s" '
                    f'begin="{begin}s" repeatCount="indefinite"/></polygon>')
    defs = ""
    if top_fade:
        defs = ('<linearGradient id="tf" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#fff" stop-opacity="0"/>'
                '<stop offset=".7" stop-color="#fff" stop-opacity="1"/></linearGradient>'
                f'<mask id="tm"><rect width="{w}" height="{h}" fill="url(#tf)"/></mask>')
        body = ['<g mask="url(#tm)">', *body, "</g>"]
    return defs, "".join(body)


def typing(lines, x, y, size, color, cursor):
    """Self-hosted typing effect: each line is revealed char by char, held, erased, repeated."""
    cw = size * 0.6
    type_s, erase_s, hold_s, gap_s = .065, .028, 1.9, .35
    spans, t = [], 0.0
    for s in lines:
        n = len(s)
        spans.append((s, t, t + n * type_s, t + n * type_s + hold_s))
        t += n * type_s + hold_s + n * erase_s + gap_s
    total = t
    parts, cursor_frames = [], []
    for i, (s, t0, t1, t2) in enumerate(spans):
        n = len(s)
        frames = [(0.0, 0.0)]
        frames += [(t0 + k * type_s, k * cw) for k in range(1, n + 1)]
        frames += [(t2 + (n - k) * erase_s, k * cw) for k in range(n - 1, -1, -1)]
        cursor_frames += [(ft, fw) for ft, fw in frames if ft > 0 or i == 0]
        kt, vals, last = [], [], -1.0
        for ft, fw in frames:
            k = round(ft / total, 4)
            if k <= last:
                vals[-1] = f"{fw:.1f}"
                continue
            kt.append(f"{k}")
            vals.append(f"{fw:.1f}")
            last = k
        parts.append(
            f'<clipPath id="tc{i}"><rect x="{x}" y="{y - size}" width="0" height="{size * 1.4:.0f}">'
            f'<animate attributeName="width" calcMode="discrete" values="{";".join(vals)}" '
            f'keyTimes="{";".join(kt)}" dur="{total:.2f}s" repeatCount="indefinite"/></rect></clipPath>'
            f'<text x="{x}" y="{y}" clip-path="url(#tc{i})" font-family="{MONO_FONT}" font-size="{size}" '
            f'fill="{color}" textLength="{n * cw:.1f}" lengthAdjust="spacingAndGlyphs">{esc(s)}</text>')
    cursor_frames.sort()
    kt, vals, last = [], [], -1.0
    for ft, fw in cursor_frames:
        k = round(ft / total, 4)
        if k <= last:
            vals[-1] = f"{x + fw + 2:.1f}"
            continue
        kt.append(f"{k}")
        vals.append(f"{x + fw + 2:.1f}")
        last = k
    parts.append(
        f'<rect x="{x}" y="{y - size * .85:.1f}" width="{size * .5:.1f}" height="{size * 1.05:.1f}" fill="{cursor}">'
        f'<animate attributeName="x" calcMode="discrete" values="{";".join(vals)}" keyTimes="{";".join(kt)}" '
        f'dur="{total:.2f}s" repeatCount="indefinite"/>'
        f'<animate attributeName="opacity" values="1;1;0;0" keyTimes="0;.5;.5;1" dur="1s" repeatCount="indefinite"/>'
        f"</rect>")
    return "".join(parts)


# ----------------------------------------------------------------------------- assets
def banner(cfg: dict, theme: str) -> str:
    w, h = 1280, 320
    t = THEMES[theme]
    defs, field = lowpoly(w, h, 22, 6, f"banner-{cfg['repo']}", theme)
    name = cfg["name"].upper()
    size = 76 if len(name) <= 14 else max(44, int(76 * 14 / len(name)))
    return (
        f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}" '
        f'role="img" aria-label="{esc(cfg["name"])} - {esc(cfg["tagline"])}">'
        f"<title>{esc(cfg['name'])}</title><defs>{defs}{chrome_defs('b')}"
        f'<linearGradient id="tt" x1="0" y1="0" x2="0" y2="1">{stops(t["title"])}</linearGradient>'
        f'<linearGradient id="lf" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="{t["fade"]}" stop-opacity=".92"/>'
        f'<stop offset=".42" stop-color="{t["fade"]}" stop-opacity=".25"/><stop offset=".7" stop-color="{t["fade"]}" stop-opacity="0"/></linearGradient>'
        f'<radialGradient id="vg" cx=".5" cy=".5" r=".75"><stop offset=".6" stop-color="{t["fade"]}" stop-opacity="0"/>'
        f'<stop offset="1" stop-color="{t["fade"]}" stop-opacity=".75"/></radialGradient>'
        f'<clipPath id="card"><rect width="{w}" height="{h}" rx="18"/></clipPath></defs>'
        f'<g clip-path="url(#card)"><rect width="{w}" height="{h}" fill="{t["bg"]}"/>{field}'
        f'<rect width="{w}" height="{h}" fill="url(#lf)"/><rect width="{w}" height="{h}" fill="url(#vg)"/></g>'
        f'{bolt(52, 26, 268, "b")}'
        f'<text x="235" y="153" font-family="{TITLE_FONT}" font-weight="700" font-size="{size}" letter-spacing="4" '
        f'fill="{t["shadow"]}" opacity="{t["shadow_op"]}">{esc(name)}</text>'
        f'<text x="232" y="150" font-family="{TITLE_FONT}" font-weight="700" font-size="{size}" letter-spacing="4" '
        f'fill="url(#tt)">{esc(name)}</text>'
        f'<polygon points="232,170 812,170 804,179 240,179" fill="url(#ba)" stroke="#1c1f23" stroke-opacity=".6"/>'
        f'<polygon points="826,170 860,170 852,179 818,179" fill="url(#ba)" stroke="#1c1f23" stroke-opacity=".6"/>'
        f'{typing(cfg["typing"], 234, 228, 24, t["type"], t["cursor"])}'
        f'<text x="{w - 40}" y="{h - 30}" text-anchor="end" font-family="{TITLE_FONT}" font-size="15" '
        f'letter-spacing="6" fill="{t["brand"]}">SHADOWSTAR.TECH</text>'
        f'<rect x=".5" y=".5" width="{w - 1}" height="{h - 1}" rx="18" fill="none" stroke="#8b929b" stroke-opacity=".35"/>'
        "</svg>\n")


def logo() -> str:
    pad = 20
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{BOLT_W + pad * 2}" height="{BOLT_H + pad * 2}" '
            f'viewBox="0 0 {BOLT_W + pad * 2} {BOLT_H + pad * 2}" role="img" aria-label="Shadowstar.tech">'
            f"<title>Shadowstar.tech</title><defs>{chrome_defs('l')}</defs>{bolt(pad, pad, BOLT_H, 'l')}</svg>\n")


def divider() -> str:
    w, h = 900, 44
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}" role="img" aria-label="divider">'
            f"<defs>{chrome_defs('d')}"
            '<linearGradient id="bar" x1="0" y1="0" x2="0" y2="1">'
            + stops([("0", "#ffffff"), (".45", "#e1e4e8"), (".55", "#8d949d"), ("1", "#d3d7dc")])
            + '</linearGradient></defs>'
            '<polygon points="40,18 404,18 412,27 48,27" fill="url(#bar)" stroke="#1c1f23" stroke-opacity=".7"/>'
            '<polygon points="488,18 852,18 860,27 496,27" fill="url(#bar)" stroke="#1c1f23" stroke-opacity=".7"/>'
            f'{bolt(434, 1, 42, "d")}</svg>\n')


def footer(theme: str) -> str:
    w, h = 1280, 150
    t = THEMES[theme]
    defs, field = lowpoly(w, h, 24, 3, f"footer-{theme}", theme, glints=5, top_fade=True)
    return (f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}" role="img" aria-label="Shadowstar.tech">'
            f"<defs>{defs}{chrome_defs('f')}</defs>{field}"
            f'{bolt(w / 2 - 17, 30, 80, "f")}'
            f'<text x="{w / 2}" y="{h - 16}" text-anchor="middle" font-family="{TITLE_FONT}" font-size="13" '
            f'letter-spacing="7" fill="{t["brand"]}">SHADOWSTAR.TECH</text></svg>\n')


def screen(cfg: dict, variant: int) -> str:
    """Placeholder product screenshot: a dark app window drawn in the brand style."""
    w, h = 1200, 675
    rnd = random.Random(f"screen-{variant}")
    title = cfg["name"] + (" - Dashboard" if variant == 1 else " - Settings")
    body = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}" role="img" aria-label="{esc(title)} (placeholder)">',
            f"<defs>{chrome_defs('s')}</defs>",
            f'<rect width="{w}" height="{h}" rx="14" fill="#0b0c0f" stroke="#2b2f36"/>',
            f'<rect width="{w}" height="44" rx="14" fill="#14161a"/><rect y="30" width="{w}" height="14" fill="#14161a"/>',
            '<circle cx="26" cy="22" r="6" fill="#ff5f57"/><circle cx="46" cy="22" r="6" fill="#febc2e"/><circle cx="66" cy="22" r="6" fill="#28c840"/>',
            f'<text x="{w / 2}" y="27" text-anchor="middle" font-family="{TITLE_FONT}" font-size="14" fill="#8b929b">{esc(title)}</text>',
            '<rect x="0" y="44" width="220" height="631" fill="#0f1114"/>',
            bolt(24, 64, 52, "s", shimmer=False),
            f'<text x="56" y="98" font-family="{TITLE_FONT}" font-size="17" font-weight="700" fill="#e4e7eb">{esc(cfg["name"])}</text>']
    for i, label in enumerate(["Overview", "Activity", "Projects", "Settings"]):
        active = (i == 0) if variant == 1 else (i == 3)
        y = 150 + i * 44
        if active:
            body.append(f'<rect x="12" y="{y - 22}" width="196" height="34" rx="8" fill="#1d2025"/>')
        body.append(f'<text x="34" y="{y}" font-family="{TITLE_FONT}" font-size="15" fill="{"#f0f2f4" if active else "#8b929b"}">{label}</text>')
    if variant == 1:
        for i, (lbl, val) in enumerate([("Uptime", "99.98%"), ("Requests", "1.2M"), ("Latency", "38 ms")]):
            x = 250 + i * 312
            body.append(f'<rect x="{x}" y="70" width="290" height="110" rx="12" fill="#14161a" stroke="#23262c"/>'
                        f'<text x="{x + 22}" y="108" font-family="{TITLE_FONT}" font-size="14" fill="#8b929b">{lbl}</text>'
                        f'<text x="{x + 22}" y="154" font-family="{TITLE_FONT}" font-size="34" font-weight="700" fill="#e4e7eb">{val}</text>')
        body.append('<rect x="250" y="204" width="914" height="300" rx="12" fill="#14161a" stroke="#23262c"/>')
        line = [(270 + i * 44, 460 - 150 * (0.5 + 0.4 * math.sin(i / 2.6) + rnd.uniform(-.12, .12))) for i in range(21)]
        body.append(f'<polyline points="{pts(line)}" fill="none" stroke="#c9ced6" stroke-width="3" stroke-linejoin="round"/>')
        body.append(f'<polygon points="{pts(line + [(1150, 490), (270, 490)])}" fill="#c9ced6" opacity=".07"/>')
        for i in range(4):
            y = 530 + i * 34
            body.append(f'<rect x="250" y="{y}" width="914" height="26" rx="6" fill="{"#121418" if i % 2 else "#16181c"}"/>'
                        f'<rect x="266" y="{y + 9}" width="{rnd.randint(160, 420)}" height="8" rx="4" fill="#3a3f47"/>')
    else:
        for i in range(6):
            y = 90 + i * 92
            body.append(f'<rect x="250" y="{y}" width="914" height="74" rx="12" fill="#14161a" stroke="#23262c"/>'
                        f'<rect x="274" y="{y + 22}" width="{rnd.randint(140, 260)}" height="10" rx="5" fill="#8b929b"/>'
                        f'<rect x="274" y="{y + 44}" width="{rnd.randint(280, 520)}" height="8" rx="4" fill="#3a3f47"/>')
            on = rnd.random() < .6
            body.append(f'<rect x="1090" y="{y + 25}" width="48" height="26" rx="13" fill="{"#c9ced6" if on else "#2b2f36"}"/>'
                        f'<circle cx="{1125 if on else 1103}" cy="{y + 38}" r="9" fill="{"#0b0c0f" if on else "#8b929b"}"/>')
    body.append(f'<text x="{w - 18}" y="{h - 16}" text-anchor="end" font-family="{MONO_FONT}" font-size="12" fill="#4a5058">placeholder - replace with a real screenshot</text>')
    body.append("</svg>\n")
    return "".join(body)


# ----------------------------------------------------------------------------- README auto-blocks
TREE_NOTES = {
    ".github": "Build, release and README workflows",
    "assets": "Banners, divider, screenshots",
    "flows": "Shared flows, listed in the plugin's Shared flows browser",
    "images": "Plugin icon",
    "Starflow": "Plugin source",
    "Starflow.Tests": "Unit tests",
    "submit": "Web service behind Publish",
    "tools": "README art, auto-blocks, and the shared flows list",
    "template.json": "Name, tagline, links: one place to edit",
    "repo.json": "Dalamud plugin manifest",
    "README.md": "You are here",
    "CHANGELOG.md": "Release history (feeds the README)",
}
TREE_SKIP = {".git", "bin", "obj", "node_modules", "__pycache__", ".vs", ".idea", "Properties"}


def block_tree() -> str:
    lines = [f"{load_config()['repo']}/"]

    def walk(folder: Path, prefix: str, depth: int):
        items = sorted([p for p in folder.iterdir() if p.name not in TREE_SKIP],
                       key=lambda p: (not p.is_dir(), p.name.lower()))
        hidden = 0
        if depth == 0:
            items = [p for p in items if p.is_dir() or p.name in TREE_NOTES]
        elif len(items) > 8:
            # Long folders: list the subfolders, then count the files.
            files = [p for p in items if not p.is_dir()]
            items, hidden = [p for p in items if p.is_dir()], len(files)
        if hidden:
            items.append(None)
        for i, p in enumerate(items):
            if p is None:
                lines.append(f"{prefix}└── … {hidden} files")
                continue
            last = i == len(items) - 1
            label = p.name + ("/" if p.is_dir() else "")
            note = TREE_NOTES.get(p.name) if depth == 0 else None
            lines.append(f"{prefix}{'└── ' if last else '├── '}{label:<16}{'  # ' + note if note else ''}".rstrip())
            if p.is_dir() and depth < 1:
                walk(p, prefix + ("    " if last else "│   "), depth + 1)

    walk(ROOT, "", 0)
    return "```text\n" + "\n".join(lines) + "\n```"


def block_changelog() -> str:
    text = CHANGELOG.read_text(encoding="utf-8") if CHANGELOG.exists() else ""
    rows = []
    for m in re.finditer(r"^## \[(?P<v>[^\]]+)\](?: - (?P<d>[\d-]+))?\s*\n(?P<body>.*?)(?=^## \[|\Z)", text, re.M | re.S):
        bullets = [b.strip()[2:] for b in m.group("body").splitlines() if b.strip().startswith("- ")]
        if m.group("v").lower() == "unreleased" and not bullets:
            continue
        rows.append(f"| `{m.group('v')}` | {m.group('d') or '—'} | {bullets[0] if bullets else '—'} | {len(bullets)} |")
        if len(rows) == 3:
            break
    if not rows:
        return "_No releases yet._"
    return "| Version | Date | Highlight | Changes |\n|:--|:--|:--|:-:|\n" + "\n".join(rows)


def block_progress(readme: str) -> str:
    m = re.search(r"<!-- ROADMAP:START -->(.*?)<!-- ROADMAP:END -->", readme, re.S)
    items = re.findall(r"^\s*- \[( |x|X)\]", m.group(1), re.M) if m else []
    done, total = sum(1 for i in items if i.lower() == "x"), len(items)
    pct = round(100 * done / total) if total else 0
    bar = "▰" * round(pct / 10) + "▱" * (10 - round(pct / 10))
    color = "2ea043" if pct >= 75 else "d29922" if pct >= 40 else "8b929b"
    return (f'<img alt="Roadmap {pct}%" src="https://img.shields.io/badge/roadmap-{done}%2F{total}%20done-{color}?style=flat-square&labelColor=0b0c0e"/>'
            f"&nbsp; <code>{bar} {pct}%</code>")


def fill_blocks(readme: str) -> str:
    blocks = {"TREE": block_tree(), "CHANGELOG": block_changelog(), "PROGRESS": block_progress(readme)}
    for key, value in blocks.items():
        readme = re.sub(rf"(<!-- AUTO:{key}:START -->).*?(<!-- AUTO:{key}:END -->)",
                        lambda m: f"{m.group(1)}\n{value}\n{m.group(2)}", readme, flags=re.S)
    return readme


# ----------------------------------------------------------------------------- commands
def build(check: bool = False) -> int:
    cfg = load_config()
    changed: list[str] = []
    write(ASSETS / "banner-dark.svg", banner(cfg, "dark"), check, changed)
    write(ASSETS / "banner-light.svg", banner(cfg, "light"), check, changed)
    write(ASSETS / "footer-dark.svg", footer("dark"), check, changed)
    write(ASSETS / "footer-light.svg", footer("light"), check, changed)
    if cfg.get("brand_logo", True):
        write(ASSETS / "brand" / "logo.svg", logo(), check, changed)
    write(ASSETS / "divider.svg", divider(), check, changed)
    if cfg.get("screens", True):
        write(ASSETS / "screens" / "dashboard.svg", screen(cfg, 1), check, changed)
        write(ASSETS / "screens" / "settings.svg", screen(cfg, 2), check, changed)
    if README.exists():
        write(README, fill_blocks(README.read_text(encoding="utf-8")), check, changed)
    if changed:
        print(("Out of date:\n  " if check else "Updated:\n  ") + "\n  ".join(changed))
    else:
        print("Everything is up to date.")
    return 1 if (check and changed) else 0


def social() -> int:
    try:
        from PIL import Image, ImageDraw, ImageFont
    except ImportError:
        print("Pillow is not installed: pip install pillow")
        return 1
    cfg = load_config()
    src = ASSETS / "brand" / "backdrop.jpg"
    img = Image.open(src).convert("RGB")
    W, H = 1280, 640
    scale = max(W / img.width, H / img.height)
    img = img.resize((round(img.width * scale), round(img.height * scale)), Image.LANCZOS)
    left, top = 0, (img.height - H) // 2
    img = img.crop((left, top, left + W, top + H))
    # A project with its own icon shows that instead of the organization mark baked into the backdrop:
    # cover the mark with a mirrored clean strip from the right edge, then place the icon.
    icon_path = cfg.get("icon")
    if icon_path and (ROOT / icon_path).exists():
        strip = img.crop((W - 440, 0, W, H)).transpose(Image.FLIP_LEFT_RIGHT)
        fade = Image.new("L", (440, H), 255)
        for x in range(320, 440):
            fade.paste(int(255 * (440 - x) / 120), (x, 0, x + 1, H))
        img.paste(strip, (0, 0), fade)
        icon = Image.open(ROOT / icon_path).convert("RGBA").resize((280, 280), Image.LANCZOS)
        img.paste(icon, (64, (H - 280) // 2), icon)

    def font(size, bold=True):
        for name in ["bahnschrift.ttf", "segoeuib.ttf", "DejaVuSans-Bold.ttf", "arialbd.ttf"]:
            try:
                f = ImageFont.truetype(name, size)
                if name == "bahnschrift.ttf" and bold:
                    try:
                        f.set_variation_by_name("Bold")
                    except Exception:
                        pass
                return f
            except OSError:
                continue
        return ImageFont.load_default()

    title = cfg["name"].upper()
    tf = font(96)
    # chrome text: vertical gradient pasted through the text mask
    mask = Image.new("L", (W, H), 0)
    ImageDraw.Draw(mask).text((380, 210), title, font=tf, fill=255)
    grad = Image.new("RGB", (W, H))
    gd = ImageDraw.Draw(grad)
    bbox = mask.getbbox() or (0, 210, W, 320)
    stops_ = [(0, (255, 255, 255)), (.45, (228, 231, 235)), (.5, (141, 148, 157)), (.78, (211, 215, 220)), (1, (246, 247, 248))]
    for y in range(H):
        f = min(max((y - bbox[1]) / max(bbox[3] - bbox[1], 1), 0), 1)
        for (a, ca), (b, cb) in zip(stops_, stops_[1:]):
            if a <= f <= b:
                k = (f - a) / (b - a) if b > a else 0
                gd.line([(0, y), (W, y)], fill=tuple(int(ca[i] + (cb[i] - ca[i]) * k) for i in range(3)))
                break
    shadow = Image.new("L", (W, H), 0)
    ImageDraw.Draw(shadow).text((384, 214), title, font=tf, fill=200)
    img.paste((0, 0, 0), mask=shadow)
    img.paste(grad, mask=mask)
    d = ImageDraw.Draw(img)
    d.polygon([(382, 336), (1180, 336), (1170, 348), (392, 348)], fill=(200, 204, 210))
    sub = font(30, bold=False)
    words, line, lines = cfg["tagline"].split(), "", []
    for wd in words:
        if d.textlength((line + " " + wd).strip(), font=sub) > 800:
            lines.append(line)
            line = wd
        else:
            line = (line + " " + wd).strip()
    lines.append(line)
    for i, ln in enumerate(lines[:3]):
        d.text((384, 372 + i * 42), ln, font=sub, fill=(201, 206, 214))
    d.text((W - 48, H - 52), "SHADOWSTAR.TECH", font=font(22), fill=(139, 146, 155), anchor="ra")
    out = ASSETS / "social-preview.png"
    img.save(out, optimize=True)
    print(f"Wrote {out.relative_to(ROOT).as_posix()} ({out.stat().st_size // 1024} KB)")
    return 0


TEXT_EXT = {".md", ".json", ".yml", ".yaml", ".cs", ".csproj", ".sln", ".txt", ".svg", ".py", ".editorconfig", ".gitignore", ""}


def rename(new: dict) -> int:
    cfg = load_config()
    pairs = []
    if new.get("owner") or new.get("repo"):
        o, r = new.get("owner") or cfg["owner"], new.get("repo") or cfg["repo"]
        pairs.append((f"{cfg['owner']}/{cfg['repo']}", f"{o}/{r}"))
        pairs.append((f"{cfg['owner']}.png", f"{o}.png"))
    for key in ("tagline", "name", "repo", "owner"):
        if new.get(key) and new[key] != cfg[key]:
            pairs.append((cfg[key], new[key]))
    if not pairs:
        print("Nothing to change.")
        return 0
    touched = 0
    for path in sorted(ROOT.rglob("*")):
        if any(part in TREE_SKIP for part in path.parts) or not path.is_file():
            continue
        if path.suffix.lower() not in TEXT_EXT or path == Path(__file__).resolve():
            continue
        try:
            text = path.read_text(encoding="utf-8")
        except UnicodeDecodeError:
            continue
        updated = text
        for old, val in pairs:
            updated = updated.replace(old, val)
        if updated != text:
            path.write_text(updated, encoding="utf-8", newline="\n")
            touched += 1
    # rename files and folders named after the repo (deepest first)
    if new.get("repo") and new["repo"] != cfg["repo"]:
        for path in sorted(ROOT.rglob(f"*{cfg['repo']}*"), key=lambda p: -len(p.parts)):
            if any(part in TREE_SKIP for part in path.parts):
                continue
            path.rename(path.with_name(path.name.replace(cfg["repo"], new["repo"])))
    print(f"Re-branded {touched} files.")
    return build()


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    b = sub.add_parser("build")
    b.add_argument("--check", action="store_true")
    sub.add_parser("social")
    r = sub.add_parser("rename")
    for key in ("owner", "repo", "name", "tagline"):
        r.add_argument(f"--{key}")
    args = ap.parse_args()
    if args.cmd == "build":
        return build(args.check)
    if args.cmd == "social":
        return social()
    return rename({k: getattr(args, k) for k in ("owner", "repo", "name", "tagline")})


if __name__ == "__main__":
    sys.exit(main())
