// An independent reading of one library's embedded data: what the statistics panel and PageRank
// sizing must show, computed here from the raw nodes and edges without any of the page's code.

// Breadth-first hops from a set of files; a file missing from the map is not reached.
function hops(out, from){
  const seen = new Map(from.map(i => [i, 0])), queue = [...from];
  for(let k = 0; k < queue.length; k++){
    for(const t of out.get(queue[k])) if(!seen.has(t)){ seen.set(t, seen.get(queue[k]) + 1); queue.push(t); }
  }
  return seen;
}

// PageRank by power iteration over id maps: damping d, a file without outgoing links spreads its
// rank evenly over every file.
function pagerank(ids, out, d = 0.85){
  const N = ids.length;
  let r = new Map(ids.map(i => [i, 1 / N]));
  for(let k = 0; k < 5000; k++){
    const sink = ids.reduce((a, i) => a + (out.get(i).length ? 0 : r.get(i)), 0);
    const next = new Map(ids.map(i => [i, (1 - d + d * sink) / N]));
    for(const i of ids) for(const t of out.get(i)) next.set(t, next.get(t) + d * r.get(i) / out.get(i).length);
    const delta = ids.reduce((a, i) => a + Math.abs(next.get(i) - r.get(i)), 0);
    r = next;
    if(delta < 1e-15) break;
  }
  return r;
}

export function oracle(L){
  const ids = L.nodes.map(n => n.id), byId = Object.fromEntries(L.nodes.map(n => [n.id, n]));
  const out = new Map(ids.map(i => [i, []])), inc = new Map(ids.map(i => [i, []]));
  for(const e of L.edges){ out.get(e.s).push(e.t); inc.get(e.t).push(e.s); }
  const entries = ids.filter(i => byId[i].kind === 'root' || (byId[i].kind !== 'resource' && !inc.get(i).length));
  const depth = hops(out, entries);
  const closure = new Map(ids.map(i => [i, hops(out, [i])]));
  const cycles = [], placed = new Set();
  for(const i of ids){
    if(placed.has(i)) continue;
    const comp = ids.filter(j => closure.get(i).has(j) && closure.get(j).has(i));
    comp.forEach(j => placed.add(j));
    if(comp.length > 1) cycles.push(comp.sort());
  }
  const chars = kind => L.nodes.filter(n => n.kind === kind).reduce((a, n) => a + [...n.text].length, 0);
  return {ids, byId, entries, depth, cycles, chars, rank: pagerank(ids, out),
    inDeg: i => inc.get(i).length, outDeg: i => out.get(i).length,
    unreachable: ids.filter(i => !depth.has(i)).sort()};
}

// A histogram bin's label as the inclusive range it counts: "3", "6–7" or "101+".
export function binRange(label){
  const m = label.match(/^(\d+)(?:–(\d+)|(\+))?$/);
  if(!m) throw new Error(`unreadable bin label "${label}"`);
  return [+m[1], m[3] ? Infinity : +(m[2] ?? m[1])];
}

// Whether shown bins count exactly the given values: each bin right, disjoint, and every value in one.
export function binsMatch(bins, values){
  const bad = bins.filter(b => {
    const [lo, hi] = binRange(b.label);
    return b.count !== values.filter(v => v >= lo && v <= hi).length;
  });
  const total = bins.reduce((a, b) => a + b.count, 0);
  return bad.length || total !== values.length
    ? `bins ${bad.map(b => `${b.label}:${b.count}`).join(' ')} wrong, ${total} counted of ${values.length}` : '';
}
