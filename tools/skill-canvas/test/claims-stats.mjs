// Criterion 6: every measure in the statistics panel, each compared with the oracle's own count
// from the embedded data, plus the per-box PageRank the sizing draws from.
import {oracle, binsMatch, binRange} from './oracle.mjs';

const fmt = x => Math.round(x).toLocaleString('en-US');
const near = (a, b) => Math.abs(a - b) < 1e-9;
const sameSet = (a, b) => a.length === b.length && [...a].sort().join('\n') === [...b].sort().join('\n');

// What the panel shows: tiles, histogram bars, and the files each list names, with their numbers.
const shown = d => d.fn(() => {
  const at = k => document.querySelector(`#stats [data-stat="${k}"]`);
  const tiles = Object.fromEntries([...document.querySelectorAll('#stats .tile')].map(t => [t.dataset.stat, t.querySelector('b').textContent]));
  // A histogram as drawn: each column's visible axis label and count label, and the on-screen height
  // of its bar. Tooltips are never read; text or a bar the reader cannot see reads as absent.
  const seen = el => { const c = getComputedStyle(el), r = el.getBoundingClientRect();
    return c.display !== 'none' && c.visibility === 'visible' && +c.opacity > 0 && c.fill !== 'none' && r.width > 0 && r.height > 0; };
  const bars = k => [...at(k).querySelectorAll('svg.hist > g')].map(g => {
    const [count, axis] = [...g.querySelectorAll('text')].map(t => seen(t) ? t.textContent.trim() : '');
    const bar = g.querySelector('.bar');
    return {label: axis ?? '', shown: count ?? '', height: bar && seen(bar) ? bar.getBoundingClientRect().height : 0};
  });
  const items = k => [...at(k).querySelectorAll('li')].map(li => ({id: li.querySelector('a[data-go]').dataset.go,
    num: li.querySelector('.num')?.textContent}));
  return {tiles, hist: Object.fromEntries(['links-dist', 'in-hist', 'out-hist', 'depth'].map(k => [k, bars(k)])),
    deepest: [...at('depth').querySelectorAll('.lead a[data-go]')].map(a => a.dataset.go),
    unreachable: items('unreachable').map(x => x.id), unreachableText: at('unreachable').querySelector('.lead').textContent,
    cycles: [...at('cycles').querySelectorAll('li[data-cycle]')].map(li => [...li.querySelectorAll('a[data-go]')].map(a => a.dataset.go)),
    cycleText: at('cycles').textContent, largest: items('largest'), top: items('top-pagerank')};
});

// Whether a drawn histogram shows exactly the given values: its bins, read from their visible count
// labels, count every value once; a bar stands over each non-empty bin and only there; and bar
// heights are in proportion to the recomputed counts. The tallest bar spans the 72-unit plot, and a
// bar shorter than 2 units is drawn at 2 so it stays visible.
function drawnMatch(columns, values){
  if(!columns.length) return 'no columns drawn';
  const want = columns.map(c => { const [lo, hi] = binRange(c.label); return values.filter(v => v >= lo && v <= hi).length; });
  const counted = binsMatch(columns.map(c => ({label: c.label, count: c.shown === '' ? 0 : +c.shown})), values);
  if(counted) return `count labels: ${counted}`;
  if(columns.some((c, i) => c.shown !== (want[i] ? String(want[i]) : ''))) return 'a count label is not a plain count';
  const max = Math.max(...want), tall = Math.max(...columns.map(c => c.height));
  if(columns.filter(c => c.height).length !== want.filter(Boolean).length) return `${columns.filter(c => c.height).length} bars for ${want.filter(Boolean).length} non-empty bins`;
  const off = columns.map((c, i) => [c, want[i], tall * want[i] / max]).filter(([c, w, h]) => w && Math.abs(c.height - Math.max(h, 2 * tall / 72)) > 0.75);
  return off.length ? `bar heights ${off.map(([c, w]) => `${c.label}:${c.height.toFixed(1)}px for ${w}`).join(' ')} not in proportion (tallest ${tall.toFixed(1)}px for ${max})` : '';
}

export async function statsClaims({d, claim, assert, openTab, setToggle}){
  const libs = await d.data();
  await setToggle('#tStats', true);
  for(const L of libs){
    const o = oracle(L);
    let s;
    await claim(`stats [${L.key}]: the tiles count skills plus resources, other kinds apart, and the links`, async () => {
      await openTab(L.key);
      s = await shown(d);
      const want = {chars: fmt(o.chars('skill') + o.chars('resource')), skills: String(L.nodes.filter(n => n.kind === 'skill').length),
        resources: String(L.nodes.filter(n => n.kind === 'resource').length), links: String(L.edges.length),
        'avg-in': (L.edges.length / L.nodes.length).toFixed(2), 'avg-out': (L.edges.length / L.nodes.length).toFixed(2)};
      const agents = L.nodes.filter(n => n.kind === 'agent').length;
      if(agents) Object.assign(want, {agents: String(agents), 'agent-chars': fmt(o.chars('agent'))});
      const roots = L.nodes.filter(n => n.kind === 'root').length;
      if(roots) Object.assign(want, {roots: String(roots), 'root-chars': fmt(o.chars('root'))});
      const wrong = Object.keys(want).filter(k => s.tiles[k] !== want[k]), extra = Object.keys(s.tiles).filter(k => !(k in want));
      assert(!wrong.length && !extra.length, `shown ${JSON.stringify(s.tiles)}, expected ${JSON.stringify(want)}`);
      return `${want.chars} chars in skills and resources${agents ? `, ${want['agent-chars']} in ${agents} agents apart` : ''}` +
        `${roots ? `, ${want['root-chars']} in root context apart` : ''}`;
    });
    await claim(`stats [${L.key}]: the in-, out-, links-per-file and depth histograms count every file right`, async () => {
      const deg = {'in-hist': o.ids.map(o.inDeg), 'out-hist': o.ids.map(o.outDeg), 'links-dist': o.ids.map(i => o.inDeg(i) + o.outDeg(i)),
        depth: [...o.depth.values()]};
      const bad = Object.entries(deg).map(([k, v]) => [k, drawnMatch(s.hist[k], v)]).filter(([, m]) => m);
      assert(!bad.length, bad.map(([k, m]) => `${k}: ${m}`).join('; '));
      return Object.entries(s.hist).map(([k, h]) => `${k} ${h.filter(b => b.height).length} bars`).join(', ');
    });
    await claim(`stats [${L.key}]: depth, unreachable files and cycles match the reference graph`, async () => {
      const max = Math.max(0, ...o.depth.values());
      assert(s.deepest.length && s.deepest.every(i => o.depth.get(i) === max), `deepest shown ${s.deepest}, the deepest files are ${max} hops away`);
      assert(sameSet(s.unreachable, o.unreachable), `unreachable shown ${s.unreachable.length}: ${s.unreachable.slice(0, 4)}…, expected ${o.unreachable.length}`);
      // What points into an unreachable file is never reachable itself, but it need not be a cycle.
      const fromAcyclic = L.edges.find(e => o.unreachable.includes(e.t) && !o.cycles.some(c => c.includes(e.s)));
      assert(o.unreachable.length ? /nothing reachable from an entry points to them/.test(s.unreachableText) : true,
        `the unreachable files are explained as "${s.unreachableText}"`);
      assert(!fromAcyclic || !/only a cycle/.test(s.unreachableText),
        `"${s.unreachableText}" though ${fromAcyclic?.s} points to ${fromAcyclic?.t} and is in no cycle`);
      const comps = c => c.map(x => [...x].sort().join(' ')).sort();
      assert(JSON.stringify(comps(s.cycles)) === JSON.stringify(comps(o.cycles)),
        `cycles shown ${s.cycles.map(c => c.length)}, expected ${o.cycles.map(c => c.length)}`);
      assert(!s.cycleText.includes('⇄'), 'a cycle is shown as a chain of pairs');
      return `depth ${max}, ${o.unreachable.length} unreachable, ${o.cycles.length} cycles`;
    });
    await claim(`stats [${L.key}]: the largest files and the top files by PageRank are the right files`, async () => {
      const bySize = [...o.ids].sort((a, b) => [...o.byId[b].text].length - [...o.byId[a].text].length);
      s.largest.forEach((x, i) => assert(x.num === `${fmt([...o.byId[x.id].text].length)} chars` &&
        [...o.byId[x.id].text].length === [...o.byId[bySize[i]].text].length, `largest #${i + 1} is ${x.id} (${x.num})`));
      const byRank = [...o.ids].sort((a, b) => o.rank.get(b) - o.rank.get(a));
      assert(s.top.length === Math.min(10, o.ids.length) && s.largest.length === Math.min(8, o.ids.length), 'list lengths');
      s.top.forEach((x, i) => assert(x.num === o.rank.get(x.id).toFixed(4) && x.num === o.rank.get(byRank[i]).toFixed(4),
        `top #${i + 1} is ${x.id} at ${x.num}; its rank is ${o.rank.get(x.id).toFixed(4)}, #${i + 1}'s is ${o.rank.get(byRank[i]).toFixed(4)}`));
    });
    await claim(`PageRank [${L.key}]: every box carries its own file's rank`, async () => {
      const drawn = await d.ev(`[...document.querySelectorAll('#world .n')].map(n => [n.dataset.id, +n.dataset.rank])`);
      const wrong = drawn.filter(([id, r]) => !near(r, o.rank.get(id)));
      assert(drawn.length === o.ids.length && !wrong.length, `${wrong.length} of ${drawn.length} boxes carry another rank, e.g. ${wrong[0]}`);
    });
  }
  await setToggle('#tStats', false);
}
