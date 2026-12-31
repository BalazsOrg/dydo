// Reference-graph analysis: adjacency, back-edges, PageRank and the statistics panel's measures.
// Nothing here touches the DOM.

// PageRank over n nodes and [source, target] index pairs: damping d, and the rank of a node
// without outgoing links (dangling mass) spread evenly over every node, so the ranks sum to 1.
function pagerank(n, edges, d = 0.85){
  const out = new Array(n).fill(0);
  edges.forEach(([s]) => out[s]++);
  let r = new Array(n).fill(1 / n);
  for(let it = 0; it < 1000; it++){
    let dangling = 0;
    for(let i = 0; i < n; i++) if(!out[i]) dangling += r[i];
    const next = new Array(n).fill((1 - d) / n + d * dangling / n);
    for(const [s, t] of edges) next[t] += d * r[s] / out[s];
    let diff = 0;
    for(let i = 0; i < n; i++) diff += Math.abs(next[i] - r[i]);
    r = next;
    if(diff < 1e-13) break;
  }
  return r;
}

const byOutDesc = byId => (a, b) => byId[b.t].out.length - byId[a.t].out.length;
// Root context files first, then other entries, then by out-degree: the order the tree hangs from.
export const rootsFirst = (a, b) => ((b.kind === 'root') - (a.kind === 'root')) || (b.entry - a.entry) || (b.out.length - a.out.length);

export function prep(L){
  const byId = {};
  L.nodes.forEach((n, i) => { byId[n.id] = n; n.ix = i; n.out = []; n.inc = []; });
  L.edges.forEach((e, i) => { e.i = i; byId[e.s].out.push(e); byId[e.t].inc.push(e); });
  L.byId = byId;
  // A root context file is always an entry; so is a skill or agent nothing references.
  L.nodes.forEach(n => { n.entry = n.kind === 'root' || (n.inc.length === 0 && n.kind !== 'resource'); });
  markBackEdges(L);
  const rank = pagerank(L.nodes.length, L.edges.map(e => [byId[e.s].ix, byId[e.t].ix]));
  L.nodes.forEach(n => { n.rank = rank[n.ix]; });
}

// Ordered DFS from entries, biggest indexes first: an edge into a node still on the stack closes a
// cycle and is drawn dashed; the rest form the DAG the layout hangs boxes on.
function markBackEdges(L){
  const byId = L.byId, state = {};
  const order = [...L.nodes].sort(rootsFirst);
  L.edges.forEach(e => { e.back = false; });
  for(const r of order){
    if(state[r.id]) continue;
    const stack = [[r, [...r.out].sort(byOutDesc(byId)), 0]];
    state[r.id] = 1;
    while(stack.length){
      const top = stack[stack.length - 1], [n, outs] = top;
      if(top[2] >= outs.length){ state[n.id] = 2; stack.pop(); continue; }
      const e = outs[top[2]++], t = byId[e.t];
      if(state[t.id] === 1){ e.back = true; continue; }
      if(!state[t.id]){ state[t.id] = 1; stack.push([t, [...t.out].sort(byOutDesc(byId)), 0]); }
    }
  }
}

// Strongly connected components with more than one file: each is a set of files that all reach
// each other, i.e. a reference cycle. Iterative Tarjan.
function cycles(L){
  const index = {}, low = {}, on = new Set(), st = [], comps = [];
  let next = 0;
  const enter = n => { index[n.id] = low[n.id] = next++; st.push(n); on.add(n.id); return [n, 0]; };
  // Follows the frame's next link; false when none is left.
  const advance = (work, frame) => {
    const n = frame[0];
    if(frame[1] >= n.out.length) return false;
    const t = L.byId[n.out[frame[1]++].t];
    if(!(t.id in index)) work.push(enter(t));
    else if(on.has(t.id)) low[n.id] = Math.min(low[n.id], index[t.id]);
    return true;
  };
  for(const root of L.nodes){
    if(root.id in index) continue;
    const work = [enter(root)];
    while(work.length){
      const frame = work[work.length - 1], n = frame[0];
      if(advance(work, frame)) continue;
      work.pop();
      if(work.length) { const p = work[work.length - 1][0]; low[p.id] = Math.min(low[p.id], low[n.id]); }
      if(low[n.id] !== index[n.id]) continue;
      const comp = [];
      let m;
      do { m = st.pop(); on.delete(m.id); comp.push(m); } while(m !== n);
      if(comp.length > 1) comps.push(comp);
    }
  }
  return comps.sort((a, b) => b.length - a.length);
}

// Breadth-first distance from the nearest entry; files missing from the map are unreachable.
function depths(L, from){
  const dist = new Map(from.map(n => [n.id, 0]));
  const queue = [...from];
  for(let i = 0; i < queue.length; i++){
    const n = queue[i];
    n.out.forEach(e => { if(!dist.has(e.t)){ dist.set(e.t, dist.get(n.id) + 1); queue.push(L.byId[e.t]); } });
  }
  return dist;
}

const BIN_EDGES = [0, 1, 2, 3, 4, 5, 6, 8, 11, 16, 26, 51, 101];
function binLabel(lo, hi){
  if(hi === lo) return String(lo);
  return hi === Infinity ? `${lo}+` : `${lo}–${hi}`;
}

function histogram(values){
  const max = Math.max(0, ...values);
  const bins = [];
  for(let i = 0; i < BIN_EDGES.length && BIN_EDGES[i] <= max; i++){
    const lo = BIN_EDGES[i], hi = i + 1 < BIN_EDGES.length ? BIN_EDGES[i + 1] - 1 : Infinity;
    bins.push({label: binLabel(lo, hi), count: values.filter(v => v >= lo && v <= hi).length});
  }
  return bins;
}

function median(xs){
  if(!xs.length) return 0;
  const s = [...xs].sort((a, b) => a - b), m = s.length >> 1;
  return s.length % 2 ? s[m] : (s[m - 1] + s[m]) / 2;
}
const topBy = (xs, key, k) => [...xs].sort((a, b) => key(b) - key(a)).slice(0, k);
const sum = (xs, key) => xs.reduce((a, x) => a + key(x), 0);

export function analyze(L){
  const N = L.nodes.length, E = L.edges.length, nodes = L.nodes;
  const ofKind = k => nodes.filter(n => n.kind === k);
  const entries = nodes.filter(n => n.entry);
  const dist = depths(L, entries);
  const depthVals = [...dist.values()];
  const pairs = new Set(L.edges.map(e => e.s + '\n' + e.t));
  const reach = entries.map(n => {
    const seen = depths(L, [n]);
    return {n, files: seen.size, chars: sum([...seen.keys()], id => L.byId[id].chars)};
  });
  const ranked = topBy(nodes, n => n.rank, N);
  return {
    files: N, skills: ofKind('skill').length, resources: ofKind('resource').length, agents: ofKind('agent').length,
    roots: ofKind('root').length,
    // The headline total is skills plus resources; other kinds of file are counted on their own.
    chars: sum([...ofKind('skill'), ...ofKind('resource')], n => n.chars),
    charsByKind: Object.fromEntries(['skill', 'resource', 'agent', 'root'].map(k => [k, sum(ofKind(k), n => n.chars)])),
    links: E, meanLinks: N ? E / N : 0, density: N > 1 ? E / (N * (N - 1)) : 0,
    medianIn: median(nodes.map(n => n.inc.length)), medianOut: median(nodes.map(n => n.out.length)),
    maxIn: topBy(nodes, n => n.inc.length, 1)[0], maxOut: topBy(nodes, n => n.out.length, 1)[0],
    degreeHist: histogram(nodes.map(n => n.inc.length + n.out.length)),
    inHist: histogram(nodes.map(n => n.inc.length)), outHist: histogram(nodes.map(n => n.out.length)),
    entries, depthHist: histogram(depthVals), maxDepth: Math.max(0, ...depthVals),
    deepest: nodes.filter(n => dist.get(n.id) === Math.max(0, ...depthVals) && depthVals.length),
    unreachable: nodes.filter(n => !dist.has(n.id)),
    cycles: cycles(L), backEdges: L.edges.filter(e => e.back).length,
    reciprocal: L.edges.filter(e => e.s < e.t && pairs.has(e.t + '\n' + e.s)).length,
    leaves: nodes.filter(n => !n.out.length).length,
    unreferencedResources: ofKind('resource').filter(n => !n.inc.length),
    largest: topBy(nodes, n => n.chars, 8), topRank: ranked.slice(0, 10),
    rankShareTopTenth: sum(ranked.slice(0, Math.max(1, Math.round(N / 10))), n => n.rank),
    attention: topBy(nodes, n => n.rank * n.chars, 6),
    reach: topBy(reach, r => r.chars, 6),
  };
}
