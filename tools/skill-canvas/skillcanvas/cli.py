"""Build the skill canvas: one self-contained HTML page mapping four skill libraries.

  tools/skill-canvas/build [--out PATH] [--cache DIR]

dydo's skills come from this working tree's skills/; pstack, tstack and Matt Pocock's skills are
fetched once at their pinned commits into the cache. Both paths are gitignored.
"""
import argparse
from pathlib import Path

from skillcanvas import collect, page, refs, sources

HERE = Path(__file__).resolve().parent.parent


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n\n")[0])
    ap.add_argument("--out", type=Path, default=HERE / "out" / "index.html")
    ap.add_argument("--cache", type=Path, default=HERE / ".cache")
    args = ap.parse_args()
    root = sources.repo_root(HERE)
    dydo = sources.dydo(root)
    plan = [(dydo, sources.working_tree(root, dydo))] + [(lib, sources.pinned(lib, args.cache)) for lib in sources.EXTERNAL]
    libraries = []
    for lib, tree in plan:
        base, nodes, skills = collect.collect(lib, tree)
        edges, unresolved, missing = refs.resolve(lib, base, nodes, skills)
        libraries.append(page.library_data(lib, nodes, edges, missing))
        sha = lib.sha if "+" in lib.sha else lib.sha[:12]
        roots = ", ".join(n["name"] for n in nodes.values() if n["kind"] == "root") or "none"
        print(f"{lib.label:12} {sha:16} {len(nodes):4} files {len(edges):4} links "
              f"{len(unresolved):4} unresolved  root context: {roots}")
    args.out.parent.mkdir(parents=True, exist_ok=True)
    args.out.write_text(page.html(libraries), encoding="utf-8")
    print(f"{args.out} {args.out.stat().st_size // 1024} KB")


if __name__ == "__main__":
    main()
