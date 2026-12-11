// Criterion 10: a library's repo-root AGENTS.md is a box of its own kind, the layout root and an
// entry, with an arrow into every file its text references. Each expectation is read from the
// embedded data, so an edit that adds or drops a reference in AGENTS.md, or drops its last one,
// leaves the check true; the fixture's roots library, whose AGENTS.md references a skill, holds the
// claim that arrows are drawn at all.

const ROOT = 'AGENTS.md';

// The files the root's text names by the generator's plainest rules: a markdown link or bare path
// that is a file's own id, and a /skill, backtick or bold mention of a real skill. The generator
// reads more ways to name a file, so these are the arrows the root must draw at least.
function referenced(L){
  const text = L.nodes.find(n => n.id === ROOT).text, ids = new Set(L.nodes.map(n => n.id));
  const skills = new Map(L.nodes.filter(n => n.kind === 'skill').map(n => [n.title, n.id]));
  const found = new Set();
  for(const m of text.matchAll(/\]\(([^)\s#]+\.md)|(?<![\w/.])((?:\.\.?\/)?(?:[\w.<>-]+\/)*[\w<>-]+\.md)\b/g)){
    const path = (m[1] || m[2]).replace(/^\.\//, '');
    if(ids.has(path) && path !== ROOT) found.add(path);
  }
  for(const m of text.matchAll(/`\/?([a-z0-9][a-z0-9-]*)`|(?<![\w/.:<])\/([a-z][a-z0-9-]+)\b(?![/.\w])|\*\*([^*\n]+?)\*\*/g)){
    const name = (m[1] || m[2] || m[3]).trim().replace(/\.$/, '');
    if(skills.has(name)) found.add(skills.get(name));
  }
  return [...found].sort();
}

// Matt Pocock's AGENTS.md is a symlink to CLAUDE.md: one node, which a reference to either reaches.
const ASK_MATT = 'skills/engineering/ask-matt/SKILL.md';

async function aliasClaim({d, claim, assert, openTab}){
  await claim('root [matt]: ask-matt names the AGENTS.md alias, and its arrow is drawn into CLAUDE.md', async () => {
    await openTab('matt');
    const s = await d.fn(src => {
      const p = document.querySelector(`#eg path.e[data-s="${CSS.escape(src)}"][data-t="CLAUDE.md"]`);
      const e = cur.edges.find(x => x.s === src && x.t === 'CLAUDE.md');
      return {key: cur.key, drawn: __seen(p),
        ev: e?.ev ?? [], agents: !!cur.byId['AGENTS.md'], root: cur.byId['CLAUDE.md']?.kind};
    }, ASK_MATT);
    assert(s.key === 'matt' && s.root === 'root' && !s.agents, `tab ${s.key}, CLAUDE.md is ${s.root}, AGENTS.md drawn apart: ${s.agents}`);
    assert(s.drawn && s.ev.some(x => x.includes('AGENTS.md')), `arrow drawn ${s.drawn}, evidence ${JSON.stringify(s.ev)}`);
    return s.ev.join(' | ');
  });
}

// On the open tab: AGENTS.md hangs under nothing, is an entry, starts the layout at its left and top,
// and holds exactly the files it references other than root context files, however many that is.
export async function rootLayoutClaim({d, claim, assert}, key){
  await claim(`root [${key}]: AGENTS.md is the layout root and an entry point, holding each file it references`, async () => {
    const s = await d.fn(id => {
      const n = cur.byId[id], tops = cur.nodes.filter(m => !m.parent && m.kind !== 'root' && (m.out.length || m.inc.length));
      return {key: cur.key, parent: n.parent, entry: n.entry, x: n.x, minX: Math.min(...cur.nodes.map(m => m.x)),
        y: n.y, below: tops.every(m => m.y > n.y), kids: n.kids.map(k => k.id).sort(),
        refs: [...new Set(n.out.map(e => e.t).filter(t => cur.byId[t].kind !== 'root'))].sort()};
    }, ROOT);
    assert(s.key === key, `the open tab is ${s.key}`);
    assert(s.parent === null && s.entry, `parent ${s.parent}, entry ${s.entry}`);
    assert(s.x === s.minX && s.below, `at ${s.x},${s.y}; leftmost ${s.minX}; every other tree below it: ${s.below}`);
    assert(JSON.stringify(s.kids) === JSON.stringify(s.refs), `holds ${s.kids}, references ${s.refs}`);
    return `holds ${s.kids.length} file${s.kids.length === 1 ? '' : 's'}${s.kids.length ? ': ' + s.kids.join(', ') : ''}`;
  });
}

// On the open tab: AGENTS.md draws an arrow into every file its text plainly names, and each arrow
// it draws cites text that AGENTS.md holds. Selecting it lights exactly those arrows and lists them
// in the side panel. atLeastOne also claims there is an arrow to draw.
export async function rootArrowsClaim({d, claim, assert, shot}, key, {atLeastOne = false, screenshot = null} = {}){
  const L = (await d.data()).find(l => l.key === key);
  await claim(`root [${key}]: AGENTS.md draws an arrow into every file its text references, each citing its text` +
    (atLeastOne ? ', and it references some' : ', however many that is'), async () => {
    const text = L.nodes.find(n => n.id === ROOT).text, out = L.edges.filter(e => e.s === ROOT);
    const got = out.map(e => e.t).sort(), missing = referenced(L).filter(t => !got.includes(t));
    const uncited = out.filter(e => !e.ev.length || !e.ev.every(x => text.includes(x))).map(e => e.t);
    assert(!missing.length, `no arrow to ${missing}, which its text references`);
    assert(!uncited.length, `arrows to ${uncited} cite no text of AGENTS.md`);
    assert(!atLeastOne || got.length, 'AGENTS.md draws no arrow');
    await d.show(ROOT);
    const at = await d.fn(id => {
      const r = document.querySelector(`#world .n[data-id="${CSS.escape(id)}"] .d`).getBoundingClientRect();
      return {x: r.left + 30, y: r.top + r.height / 2};
    }, ROOT);
    await d.click(at);
    // Only what a reader sees counts: a lit arrow that is painted, a listed link that is shown.
    const ui = await d.fn(n => ({sel: selected, out: [...document.querySelectorAll('#eg path.e.out')].filter(__seen).map(p => p.dataset.t).sort(),
      listed: [...document.querySelectorAll('#srefs a[data-go]')].filter(__seen).slice(0, n).map(a => a.dataset.go).sort(),
      drawn: [...document.querySelectorAll('#eg path.e[data-s="AGENTS.md"]')].filter(__seen).length}), got.length);
    assert(ui.sel === ROOT, `the click selected ${ui.sel}`);
    assert(JSON.stringify(ui.out) === JSON.stringify(got) && JSON.stringify(ui.listed) === JSON.stringify(got),
      `lit arrows painted to ${ui.out}, side panel shows ${ui.listed}, expected ${got}`);
    assert(ui.drawn === got.length, `${ui.drawn} of AGENTS.md's ${got.length} arrows are painted`);
    if(screenshot){
      await d.show(ROOT, .8);
      await shot(screenshot);
    }
    await d.ev(`select(null)`);
    return got.length ? `arrows to ${got.join(', ')}` : 'no arrows';
  });
}

export async function rootClaims(ctx){
  const {d, claim, assert, fresh} = ctx;
  await fresh();
  await aliasClaim(ctx);
  await fresh();
  await claim('root [dydo]: AGENTS.md is a box of its own kind, drawn unlike any other box, with its own legend entry', async () => {
    const s = await d.fn(id => {
      const box = document.querySelector(`#world .n.root[data-id="${CSS.escape(id)}"]`);
      const look = el => { const c = getComputedStyle(el); return `${c.backgroundColor} ${c.borderTopStyle} ${c.borderTopColor}`; };
      const others = [...document.querySelectorAll('#world .n:not(.root)')].map(look);
      const tag = box?.querySelector('.tag.root');
      return {box: __seen(box), tag: __seen(tag) && tag.textContent, root: box && look(box), like: others.filter(o => o === look(box)).length,
        legend: document.querySelector('#lg-root')?.textContent, legendShown: __seen(document.querySelector('#lg-root'))};
    }, ROOT);
    assert(s.box && s.tag === 'root context', `no root box for ${ROOT} (tag ${s.tag})`);
    assert(!s.like, `the root box looks like ${s.like} other boxes: ${s.root}`);
    assert(s.legendShown && /root context file/.test(s.legend), `legend entry: ${s.legend}`);
    return s.root;
  });
  await rootLayoutClaim(ctx, 'dydo');
  await rootArrowsClaim(ctx, 'dydo', {screenshot: 'root-context.png'});
}
