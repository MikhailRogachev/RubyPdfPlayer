#!/usr/bin/env python3
"""Build a compact Markdown map of a project for documentation work.

Usage:
    python map_project.py <project_root> [--depth N] [--top N]

Read-only: never modifies the project. Standard library only.
Tuned for .NET / WPF as well: skips bin/, obj/, .vs/, TestResults/, counts
.xaml, finds App.xaml and .csproj/.slnx/Directory.*.props/global.json, and
summarizes each .csproj (target framework, output type, references).
Output (Markdown, to stdout, UTF-8):
  - languages and size
  - entry points, config/dependency files
  - agent notes (CLAUDE.md, AGENTS.md, plans) and existing docs
  - directory tree with file and line counts
  - largest source files (good candidates to read first)
"""
import argparse
import json
import os
import re
import sys
from collections import Counter, defaultdict
from pathlib import Path

IGNORE_DIRS = {
    ".git", ".hg", ".svn", "node_modules", "__pycache__", ".venv", "venv", "env",
    ".mypy_cache", ".pytest_cache", ".ruff_cache", ".tox", "dist", "build", "out",
    ".next", ".nuxt", "target", ".idea", ".vscode", "coverage", ".cache",
    ".gradle", "vendor", "site-packages", ".terraform",
    "bin", "obj", ".vs", "TestResults", "packages", "artifacts",
}
LANG = {
    ".py": "Python", ".js": "JavaScript", ".jsx": "JavaScript", ".mjs": "JavaScript",
    ".ts": "TypeScript", ".tsx": "TypeScript", ".go": "Go", ".rs": "Rust",
    ".java": "Java", ".kt": "Kotlin", ".cs": "C#", ".rb": "Ruby", ".php": "PHP",
    ".swift": "Swift", ".c": "C", ".h": "C/C++", ".cpp": "C++", ".hpp": "C++",
    ".sh": "Shell", ".ps1": "PowerShell", ".sql": "SQL", ".vue": "Vue",
    ".svelte": "Svelte", ".dart": "Dart", ".scala": "Scala", ".lua": "Lua",
    ".r": "R", ".jl": "Julia", ".ex": "Elixir", ".exs": "Elixir",
    ".xaml": "XAML",
}
ENTRY_NAMES = {
    "main.py", "__main__.py", "app.py", "manage.py", "wsgi.py", "asgi.py", "cli.py",
    "server.py", "main.go", "main.rs", "index.js", "index.ts", "main.js", "main.ts",
    "server.js", "server.ts", "app.js", "app.ts", "Program.cs", "Main.java",
    "App.xaml",
}
CONFIG_NAMES = {
    "package.json", "pyproject.toml", "setup.py", "setup.cfg", "requirements.txt",
    "Pipfile", "go.mod", "Cargo.toml", "pom.xml", "build.gradle", "build.gradle.kts",
    "Gemfile", "composer.json", "Dockerfile", "docker-compose.yml",
    "docker-compose.yaml", "compose.yaml", "compose.yml", "Makefile", "justfile",
    ".env.example", ".env.sample", "tsconfig.json", "config.yaml", "config.yml",
    "config.toml", "settings.py",
    "global.json", "Directory.Build.props", "Directory.Packages.props",
    "Directory.Build.targets", "nuget.config", "NuGet.config",
}
CONFIG_EXT = {".csproj", ".fsproj", ".vbproj", ".sln", ".slnx"}
AGENT_NOTES = {
    "CLAUDE.md", "AGENTS.md", "GEMINI.md", ".cursorrules", "PLAN.md", "TODO.md",
    "NOTES.md", "SPEC.md", "DESIGN.md", "ROADMAP.md",
}
DOC_EXT = {".md", ".rst", ".adoc", ".txt"}
MAX_READ_BYTES = 2_000_000


def count_lines(path: Path) -> int:
    try:
        if path.stat().st_size > MAX_READ_BYTES:
            return 0
        with open(path, "rb") as f:
            return sum(1 for _ in f)
    except OSError:
        return 0


def is_runnable_script(path: Path, ext: str) -> bool:
    """Python file with a __main__ guard, or any script with a shebang."""
    if ext not in (".py", ".sh", "") or path.name in ENTRY_NAMES:
        return False
    try:
        if path.stat().st_size > MAX_READ_BYTES:
            return False
        text = path.read_text(encoding="utf-8", errors="ignore")
    except OSError:
        return False
    if ext == ".py" and re.search(r"^if __name__ == ['\"]__main__['\"]\s*:", text, re.M):
        return True
    return text.startswith("#!") and ext != ".py"


def package_json_info(path: Path) -> list[str]:
    try:
        data = json.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return []
    out = []
    for key in ("name", "main", "module", "bin"):
        if key in data:
            out.append(f"{key}: {json.dumps(data[key], ensure_ascii=False)}")
    scripts = data.get("scripts") or {}
    for name, cmd in list(scripts.items())[:15]:
        out.append(f"script `{name}`: `{cmd}`")
    return out


def pyproject_info(path: Path) -> list[str]:
    try:
        import tomllib  # Python 3.11+
    except ImportError:
        return []
    try:
        data = tomllib.loads(path.read_text(encoding="utf-8"))
    except (OSError, ValueError):
        return []
    project = data.get("project", {})
    out = []
    if "name" in project:
        out.append(f"name: {project['name']}")
    for name, target in (project.get("scripts") or {}).items():
        out.append(f"console script `{name}` → `{target}`")
    poetry_scripts = data.get("tool", {}).get("poetry", {}).get("scripts") or {}
    for name, target in poetry_scripts.items():
        out.append(f"poetry script `{name}` → `{target}`")
    return out


def csproj_info(path: Path) -> list[str]:
    import xml.etree.ElementTree as ET
    try:
        tree = ET.parse(path)
    except (OSError, ET.ParseError):
        return []
    out = []
    for tag in ("TargetFramework", "TargetFrameworks", "OutputType", "UseWPF"):
        for el in tree.iter(tag):
            if el.text:
                out.append(f"{tag}: {el.text.strip()}")
    for el in tree.iter("ProjectReference"):
        out.append(f"project ref: {el.get('Include')}")
    pkgs = [el.get("Include") for el in tree.iter("PackageReference") if el.get("Include")]
    if pkgs:
        out.append("packages: " + ", ".join(pkgs))
    return out


def main() -> int:
    ap = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    ap.add_argument("root", help="project root directory")
    ap.add_argument("--depth", type=int, default=3, help="tree depth (default 3)")
    ap.add_argument("--top", type=int, default=15, help="largest files to list")
    args = ap.parse_args()
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")  # Windows consoles default to cp1252

    root = Path(args.root).resolve()
    if not root.is_dir():
        print(f"error: {root} is not a directory", file=sys.stderr)
        return 2

    langs_files: Counter = Counter()
    langs_lines: Counter = Counter()
    dir_files: dict = defaultdict(int)
    dir_lines: dict = defaultdict(int)
    entries, configs, notes, docs, sources = [], [], [], [], []

    for dirpath, dirnames, filenames in os.walk(root):
        rel_dir = Path(dirpath).relative_to(root)
        dirnames[:] = sorted(d for d in dirnames if d not in IGNORE_DIRS
                             # skills are agent tooling, not the documented project
                             and not (rel_dir.parts[-1:] == (".claude",) and d == "skills"))
        for name in sorted(filenames):
            path = Path(dirpath) / name
            rel = rel_dir / name
            ext = path.suffix.lower()
            lines = 0
            if ext in LANG:
                lines = count_lines(path)
                langs_files[LANG[ext]] += 1
                langs_lines[LANG[ext]] += lines
                sources.append((lines, rel))
            # aggregate counts into every ancestor directory up to the root
            parts = rel_dir.parts
            for i in range(len(parts) + 1):
                key = Path(*parts[:i]) if i else Path(".")
                dir_files[key] += 1
                dir_lines[key] += lines
            if name in ENTRY_NAMES or is_runnable_script(path, ext):
                entries.append(rel)
            if name in CONFIG_NAMES or ext in CONFIG_EXT:
                configs.append(rel)
            if name in AGENT_NOTES or ".claude" in rel.parts or name.lower().endswith(".plan.md"):
                notes.append(rel)
            elif ext in DOC_EXT and name.lower() not in {"requirements.txt", "license.txt"}:
                docs.append(rel)

    p = print
    p(f"# Project map: `{root.name}`\n")
    total_lines = sum(langs_lines.values())
    p(f"Source files: {sum(langs_files.values())}, lines of code: {total_lines}\n")

    p("## Languages")
    for lang, n in langs_files.most_common():
        p(f"- {lang}: {n} files, {langs_lines[lang]} lines")
    p()

    p("## Entry points (by name or __main__ guard — verify by reading)")
    for e in entries or ["(none found by name — look in config files below)"]:
        p(f"- `{e}`" if isinstance(e, Path) else f"- {e}")
    p()

    p("## Config and dependency files")
    for c in configs or ["(none)"]:
        if not isinstance(c, Path):
            p(f"- {c}")
            continue
        p(f"- `{c}`")
        extra = []
        if c.name == "package.json":
            extra = package_json_info(root / c)
        elif c.name == "pyproject.toml":
            extra = pyproject_info(root / c)
        elif c.suffix.lower() in (".csproj", ".fsproj", ".vbproj"):
            extra = csproj_info(root / c)
        for line in extra:
            p(f"  - {line}")
    p()

    p("## Agent notes (intent — verify against code)")
    for n in notes or ["(none)"]:
        p(f"- `{n}`" if isinstance(n, Path) else f"- {n}")
    p()

    p("## Existing documentation")
    for d in docs or ["(none)"]:
        p(f"- `{d}`" if isinstance(d, Path) else f"- {d}")
    p()

    p(f"## Directory tree (depth {args.depth}; files / lines of code)")
    for d in sorted(dir_files, key=lambda x: x.parts):
        depth = len(d.parts)
        if depth > args.depth:
            continue
        label = "./" if d == Path(".") else f"{d.name}/"
        p(f"{'  ' * depth}- {label} — {dir_files[d]} files / {dir_lines[d]} lines")
    p()

    p(f"## Largest source files (top {args.top})")
    for lines, rel in sorted(sources, key=lambda x: -x[0])[: args.top]:
        p(f"- `{rel}` — {lines} lines")
    return 0


if __name__ == "__main__":
    sys.exit(main())
