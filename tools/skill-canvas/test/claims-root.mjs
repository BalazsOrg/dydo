// Criterion 10 on the dydo tab: the repo-root AGENTS.md is a box of its own kind, the layout root
// and an entry, with an arrow into every skill its text references.

const ROOT = 'AGENTS.md';

// The files AGENTS.md's text references, read here by the generator's rules: a markdown link or
// bare path to a file of the library, and a /skill, backtick or bold mention of a real skill.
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
      const r = p?.getBoundingClientRect(), e = cur.edges.find(x => x.s === src && x.t === 'CLAUDE.md');
      return {key: cur.key, drawn: !!p && getComputedStyle(p).display !== 'none' && r.width + r.height > 0,
        ev: e?.ev ?? [], agents: !!cur.byId['AGENTS.md'], root: cur.byId['CLAUDE.md']?.kind};
    }, ASK_MATT);
    assert(s.key === 'matt' && s.root === 'root' && !s.agents, `tab ${s.key}, CLAUDE.md is ${s.root}, AGENTS.md drawn apart: ${s.agents}`);
    assert(s.drawn && s.ev.some(x => x.includes('AGENTS.md')), `arrow drawn ${s.drawn}, evidence ${JSON.stringify(s.ev)}`);
    return s.ev.join(' | ');
  });
}

export async function rootClaims({d, claim, assert, shot, fresh, openTab}){
  await fresh();
  await aliasClaim({d, claim, assert, openTab});
  await fresh();
  const L = (await d.data()).find(l => l.key === 'dydo');
  await claim('root [dydo]: AGENTS.md is a box of its own kind, drawn unlike any other box, with its own legend entry', async () => {
    const s = await d.fn(id => {
      const box = document.querySelector(`#world .n.root[data-id="${CSS.escape(id)}"]`);
      const look = el => { const c = getComputedStyle(el); return `${c.backgroundColor} ${c.borderTopStyle} ${c.borderTopColor}`; };
      const others = [...document.querySelectorAll('#world .n:not(.root)')].map(look);
      return {box: !!box, tag: box?.querySelector('.tag.root')?.textContent, root: box && look(box), like: others.filter(o => o === look(box)).length,
        legend: document.querySelector('#lg-root')?.textContent, legendShown: !!document.querySelector('#lg-root')?.offsetParent};
    }, ROOT);
    assert(s.box && s.tag === 'root context', `no root box for ${ROOT} (tag ${s.tag})`);
    assert(!s.like, `the root box looks like ${s.like} other boxes: ${s.root}`);
    assert(s.legendShown && /root context file/.test(s.legend), `legend entry: ${s.legend}`);
    return s.root;
  });
  await claim('root [dydo]: AGENTS.md is the layout root and an entry point', async () => {
    const s = await d.fn(id => {
      const n = cur.byId[id], tops = cur.nodes.filter(m => !m.parent && m.kind !== 'root' && (m.out.length || m.inc.length));
      return {parent: n.parent, entry: n.entry, x: n.x, minX: Math.min(...cur.nodes.map(m => m.x)),
        y: n.y, below: tops.every(m => m.y > n.y), kids: n.kids.map(k => k.id)};
    }, ROOT);
    assert(s.parent === null && s.entry, `parent ${s.parent}, entry ${s.entry}`);
    assert(s.x === s.minX && s.below, `at ${s.x},${s.y}; leftmost ${s.minX}; every other tree below it: ${s.below}`);
    assert(s.kids.length, 'nothing hangs under it');
    return `hangs ${s.kids.length} file${s.kids.length === 1 ? '' : 's'}: ${s.kids.join(', ')}`;
  });
  await claim('root [dydo]: AGENTS.md draws an arrow into every skill its text references, and only those', async () => {
    const want = referenced(L);
    const got = L.edges.filter(e => e.s === ROOT).map(e => e.t).sort();
    assert(want.length && JSON.stringify(got) === JSON.stringify(want), `arrows to ${got}, its text references ${want}`);
    const lit = await d.fn(id => {
      centerOn(id);
      const r = document.querySelector(`#world .n[data-id="${CSS.escape(id)}"] .d`).getBoundingClientRect();
      return {x: r.left + 30, y: r.top + r.height / 2};
    }, ROOT);
    await d.click(lit);
    const ui = await d.ev(`({out: document.querySelectorAll('#eg path.e.out').length,
      listed: [...document.querySelectorAll('#srefs a[data-go]')].slice(0, ${got.length}).map(a => a.dataset.go).sort()})`);
    assert(ui.out === got.length && JSON.stringify(ui.listed) === JSON.stringify(got), `lit ${ui.out} arrows, side panel lists ${ui.listed}`);
    await d.ev(`(() => { view.k = .8; centerOn(${JSON.stringify(ROOT)}); })()`);
    await shot('root-context.png');
    await d.ev(`select(null)`);
    return `arrows to ${got.join(', ')}`;
  });
}
