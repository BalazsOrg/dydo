"""Write a page built from fixture libraries, for the browser check's edge cases:

  fixture_page.py <out.html>

"hostile" holds text that ends or reshapes a script element if it reaches the page raw, and a
three-file cycle alpha -> beta -> gamma -> alpha in which alpha and gamma do not link directly, entered
from delta. "empty" has no files. "roots" chains AGENTS.md -> alpha -> beta -> CLAUDE.md -> beta, so
the depth-first walk from AGENTS.md finds CLAUDE.md's reference to beta closing a cycle. In "tie" both
root context files reference shared, and CLAUDE.md references more files than AGENTS.md.
"""
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

from skillcanvas import collect, page, refs  # noqa: E402
from skillcanvas.sources import Library, Tree  # noqa: E402

HOSTILE = "A comment opens <!--<script> here, and </script> closes nothing. Then run /beta now.\n"
LIBRARIES = {
    Library("hostile", "hostile", "fixture", "0" * 40): {
        "skills/alpha/SKILL.md": "---\nname: alpha\ndescription: Holds markup.\n---\n" + HOSTILE,
        "skills/beta/SKILL.md": "---\nname: beta\n---\nThen run /gamma now.\n",
        "skills/gamma/SKILL.md": "---\nname: gamma\n---\nBack to /alpha now.\n",
        "skills/delta/SKILL.md": "---\nname: delta\n---\nStart at /alpha now.\n",
    },
    Library("empty", "empty", "fixture", "1" * 40): {},
    Library("roots", "roots", "fixture", "2" * 40): {
        "AGENTS.md": "Start at /alpha now.\n",
        "skills/alpha/SKILL.md": "---\nname: alpha\n---\nThen run /beta now.\n",
        "skills/beta/SKILL.md": "---\nname: beta\n---\nRead CLAUDE.md next.\n",
        "CLAUDE.md": "Back to /beta now.\n",
    },
    Library("tie", "tie", "fixture", "3" * 40): {
        "AGENTS.md": "Read /shared now.\n",
        "CLAUDE.md": "Read /shared now, /one now and /two now.\n",
        "skills/shared/SKILL.md": "---\nname: shared\n---\nShared.\n",
        "skills/one/SKILL.md": "---\nname: one\n---\nOne.\n",
        "skills/two/SKILL.md": "---\nname: two\n---\nTwo.\n",
    },
}


def main(out):
    libraries = []
    for lib, files in LIBRARIES.items():
        base, nodes, skills = collect.collect(lib, Tree(dict(files)))
        edges, _, missing = refs.resolve(lib, base, nodes, skills)
        libraries.append(page.library_data(lib, nodes, edges, missing))
    Path(out).parent.mkdir(parents=True, exist_ok=True)
    Path(out).write_text(page.html(libraries), encoding="utf-8")


main(sys.argv[1])
