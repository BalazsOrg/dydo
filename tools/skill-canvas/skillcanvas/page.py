"""Assemble the self-contained page from the template, its stylesheets, its scripts and the data."""
import json
import re
from pathlib import Path

PAGE = Path(__file__).resolve().parent.parent / "page"
SCRIPTS = ("graph.mjs", "layout.mjs", "render.mjs", "stats.mjs", "interact.mjs", "main.mjs")
# The scripts share the page's one scope: their module lines tell a reader and the linters which script
# owns a name, and the page is built without them. render.mjs's view state is shared without any.
MODULE_RE = re.compile(r"^import .*;\n|^export (?=const |function )", re.M)
SLOT_RE = re.compile(r"/\*@(STYLE|DATA|SCRIPT)@\*/")
# Inside a script element "<!--", "<script" and "</script" each change how the HTML parser reads on,
# so no markup character reaches the page raw; JSON reads the escapes back as the same characters.
JSON_ESCAPES = str.maketrans({"<": "\\u003c", ">": "\\u003e", "&": "\\u0026",
                              "\u2028": "\\u2028", "\u2029": "\\u2029"})


def library_data(lib, nodes, edges, missing):
    return dict(
        key=lib.key, label=lib.label, repo=lib.repo, sha=lib.sha, principleMissing=missing,
        nodes=[dict(id=nid, title=n["name"], kind=n["kind"], skill=n["skill"],
                    desc=n["fm"].get("description", ""),
                    dmi=str(n["fm"].get("disable-model-invocation", "")).lower() == "true",
                    chars=len(n["text"]), text=n["text"]) for nid, n in nodes.items()],
        edges=[dict(s=e["source"], t=e["target"], k=sorted(e["kinds"]), ev=e["evidence"]) for e in edges])


def html(libraries):
    """The page's HTML; every slot is filled in one pass so no library text is ever read as a slot."""
    data = json.dumps(libraries, separators=(",", ":"), ensure_ascii=False).translate(JSON_ESCAPES)
    slots = dict(STYLE=(PAGE / "style.css").read_text(encoding="utf-8"), DATA=data,
                 SCRIPT="\n".join(MODULE_RE.sub("", (PAGE / s).read_text(encoding="utf-8")) for s in SCRIPTS))
    return SLOT_RE.sub(lambda m: slots[m.group(1)], (PAGE / "template.html").read_text(encoding="utf-8"))
