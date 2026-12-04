// The layout tree on any tab: a file a root context file references hangs under that root, AGENTS.md
// before CLAUDE.md, whatever cycles the references close; every other box hangs under a file that
// references it; the parents form a tree, and no two boxes overlap.
import {boxes} from './claims-panels.mjs';

const ROOT_ORDER = ['AGENTS.md', 'CLAUDE.md'];

// Each box's layout parent, and every way the drawn tree breaks the rules above.
const tree = d => d.fn(order => {
  const bad = [], rank = id => order.indexOf(id);
  for(const n of cur.nodes){
    const roots = n.inc.map(e => e.s).filter(s => cur.byId[s].kind === 'root').sort((a, b) => rank(a) - rank(b));
    const want = n.kind === 'root' ? null : roots[0];
    if(want !== undefined && n.parent !== want) bad.push(`${n.id} hangs under ${n.parent}, not ${want}`);
    if(n.parent && !n.inc.some(e => e.s === n.parent && e.tree)) bad.push(`${n.id} hangs under ${n.parent}, which draws no tree arrow to it`);
    if(n.parent && !cur.byId[n.parent].kids.includes(n)) bad.push(`${n.parent} does not list ${n.id} among its children`);
    for(let m = n, seen = new Set(); m; m = cur.byId[m.parent]){
      if(seen.has(m)){ bad.push(`${n.id}'s chain of parents loops`); break; }
      seen.add(m);
    }
  }
  return {bad, parents: Object.fromEntries(cur.nodes.map(n => [n.id, n.parent]))};
}, ROOT_ORDER);

// Opens the tab and claims the rules there, plus each file's expected parent in want.
export async function layoutClaim({d, claim, assert, openTab}, key, want = {}, why = ''){
  await claim(`layout [${key}]: root context files hold what they reference, AGENTS.md first; a tree without overlaps${why}`, async () => {
    await openTab(key);
    const t = await tree(d), {overlap} = await boxes(d);
    const off = Object.entries(want).filter(([id, p]) => t.parents[id] !== p).map(([id, p]) => `${id} hangs under ${t.parents[id]}, not ${p}`);
    assert(!off.length && !t.bad.length, [...new Set([...off, ...t.bad])].slice(0, 4).join('; '));
    assert(!overlap, `boxes overlap: ${overlap}`);
    return Object.entries(want).map(([id, p]) => `${id} under ${p}`).join(', ');
  });
}
