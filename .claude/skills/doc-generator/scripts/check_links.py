#!/usr/bin/env python3
"""Check relative links and anchors in Markdown docs; list TODO markers.

Usage:
    python check_links.py <file_or_dir> [...] [--root DIR] [--exclude DIR ...]

- Checks [text](path), [text](path#anchor), [text](#anchor) and images.
- External links (http, https, mailto, ...) are skipped.
- Anchors are compared with GitHub-style heading slugs (Cyrillic supported).
- Links starting with "/" are resolved against --root (default: current dir).
- Paths with spaces are reported: Markdown needs %20 or <angle brackets>.
- Links with {placeholders} are skipped; --exclude skips folders (e.g. templates).
- Also checks <img src="..."> and lists images in the given folders that no
  checked document references (e.g. unused screenshots in documentation/img/).
Read-only. Standard library only. Exit code 1 if broken links were found.
"""
import argparse
import re
import sys
from pathlib import Path
from urllib.parse import unquote

# The target is <in angle brackets>, or has no spaces; it may contain pairs of brackets, as in "window(1).png".
LINK_RE = re.compile(
    r"!?\[[^\]]*\]\(\s*(?:<([^>]+)>|((?:[^()\s<>]|\([^()\s]*\))+))(?:\s+[\"'][^\"']*[\"'])?\s*\)")
# "my window.png" without angle brackets: Markdown doesn't show it as a link at all.
SPACE_RE = re.compile(r"!?\[[^\]]*\]\(\s*([^<>\"'{}\[\]]*?\s[^<>\"'{}\[\]]*?\.(?:png|jpe?g|gif|svg|webp|md)(?:#[^)\s]*)?)\s*\)", re.I)
INLINE_CODE_RE = re.compile(r"`[^`]*`")
HEADING_RE = re.compile(r"^(#{1,6})\s+(.*?)\s*#*\s*$")
FENCE_RE = re.compile(r"^\s*(```|~~~)")
SCHEME_RE = re.compile(r"^[a-zA-Z][a-zA-Z0-9+.-]*:")
TODO_RE = re.compile(r"\bTODO\b\s*[:(]")  # real markers only: "TODO:" or "TODO("
PLACEHOLDER_RE = re.compile(r"\{[^}]*\}")  # template placeholders like {component}
IMG_TAG_RE = re.compile(r"<img\b[^>]*\bsrc=[\"']([^\"']+)[\"']", re.I)
IMAGE_EXT = {".png", ".jpg", ".jpeg", ".gif", ".svg", ".webp"}


def slugify(text: str) -> str:
    text = re.sub(r"\[([^\]]*)\]\([^)]*\)", r"\1", text)  # [x](y) -> x
    text = text.replace("`", "").strip().lower()
    text = re.sub(r"[^\w\- ]", "", text)
    return text.replace(" ", "-")


def iter_lines(path: Path):
    """Yield (line_no, line, in_code_block)."""
    in_fence = False
    for no, line in enumerate(path.read_text(encoding="utf-8", errors="replace").splitlines(), 1):
        if FENCE_RE.match(line):
            in_fence = not in_fence
            yield no, line, True
            continue
        yield no, line, in_fence


_anchor_cache: dict = {}


def anchors_of(path: Path) -> set:
    if path not in _anchor_cache:
        seen: dict = {}
        result = set()
        for _, line, in_code in iter_lines(path):
            m = None if in_code else HEADING_RE.match(line)
            if not m:
                continue
            slug = slugify(m.group(2))
            n = seen.get(slug, 0)
            result.add(slug if n == 0 else f"{slug}-{n}")
            seen[slug] = n + 1
        _anchor_cache[path] = result
    return _anchor_cache[path]


def collect(paths, excludes=(), exts=(".md", ".markdown")):
    excl = [Path(e).resolve() for e in excludes]
    for p in paths:
        p = Path(p)
        if p.is_dir():
            yield from sorted(x for x in p.rglob("*") if x.suffix.lower() in exts
                              and "node_modules" not in x.parts and ".git" not in x.parts
                              and not any(e in x.resolve().parents for e in excl))
        elif p.is_file():
            yield p


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("paths", nargs="+")
    ap.add_argument("--root", default=".", help="base for links starting with /")
    ap.add_argument("--exclude", action="append", default=[], help="folder to skip (repeatable)")
    args = ap.parse_args()
    root = Path(args.root).resolve()
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")  # Windows consoles default to cp1252

    broken, todos, files, links = [], [], 0, 0
    used: set = set()
    for md in collect(args.paths, args.exclude):
        files += 1
        for no, line, in_code in iter_lines(md):
            if in_code:
                continue
            visible = INLINE_CODE_RE.sub("", line)
            if TODO_RE.search(visible):
                todos.append(f"{md}:{no}: {line.strip()[:100]}")
            for target in SPACE_RE.findall(visible):
                links += 1
                broken.append(f"{md}:{no}: `{target}` — space in the path: write %20 or <{target}>")
            targets = [angle or plain for angle, plain in LINK_RE.findall(visible)]
            for target in targets + IMG_TAG_RE.findall(visible):
                if SCHEME_RE.match(target) or PLACEHOLDER_RE.search(target):
                    continue
                links += 1
                path_part, _, anchor = unquote(target).partition("#")
                if path_part:
                    base = root if path_part.startswith("/") else md.parent
                    dest = (base / path_part.lstrip("/")).resolve()
                    if not dest.exists():
                        broken.append(f"{md}:{no}: `{target}` — file not found")
                        continue
                    used.add(dest)
                else:
                    dest = md.resolve()
                if anchor and dest.is_file() and dest.suffix.lower() in (".md", ".markdown"):
                    if anchor.lower() not in anchors_of(dest):
                        broken.append(f"{md}:{no}: `{target}` — no heading #{anchor}")

    print(f"Checked {files} files, {links} internal links.\n")
    print(f"## Broken links: {len(broken)}")
    for b in broken:
        print(f"- {b}")
    images = sorted(
        x for p in args.paths if Path(p).is_dir() for x in Path(p).rglob("*")
        if x.suffix.lower() in IMAGE_EXT and x.resolve() not in used)
    print(f"\n## Unused images: {len(images)}")
    for img in images:
        print(f"- {img}")
    print(f"\n## TODO markers: {len(todos)}")
    for t in todos:
        print(f"- {t}")
    return 1 if broken else 0


if __name__ == "__main__":
    sys.exit(main())
