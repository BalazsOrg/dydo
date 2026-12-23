// Tidy-tree layout. Every box hangs under one layout parent: a root context file that references it,
// AGENTS.md when both do, or else the in-neighbour over a non-back edge with the largest out-degree,
// the biggest index that references it. Other arrows are overlays. A subtree owns a horizontal band
// of its own, so boxes never overlap whatever their sizes.

import {rootsFirst} from './graph.mjs';

export const ui = {legend: true, stats: false, rank: false};
export const GAPX = 150;
const CW = 250, CH = 118, EW = 460, EH = 420, GAPY = 14, WRAP = 18, FANGAP = 40;
const RANK_MIN = 0.7, RANK_MAX = 2.4;
const ROOT_ORDER = ['AGENTS.md', 'CLAUDE.md'];

function kindRank(n){
  if(n.kind === 'resource') return 0;
  if(n.title.startsWith('principle-')) return 1;
  return n.kind === 'skill' ? 2 : 3;
}

// Box scale under PageRank sizing: the library's lowest rank maps to RANK_MIN and its highest to
// RANK_MAX, on a log scale, so every rank gets its own size and none is clamped.
function rankScale(n, lo, hi){
  return hi > lo ? RANK_MIN + (RANK_MAX - RANK_MIN) * Math.log(n.rank / lo) / Math.log(hi / lo) : 1;
}

// A box's width, height and text scale. PageRank sizing scales collapsed and expanded boxes alike.
function boxSize(n, lo, hi){
  const s = ui.rank ? rankScale(n, lo, hi) : 1;
  const [w, h] = expanded.has(n.id) ? [EW, EH] : [CW, CH];
  return [Math.round(w * s), Math.round(h * s), s];
}

function treeParents(L){
  L.nodes.forEach(n => { n.kids = []; n.parent = null; });
  L.edges.forEach(e => { e.tree = false; });
  // A root context file's reference pulls first, AGENTS.md's before CLAUDE.md's; any other by its
  // source's out-degree.
  const pull = e => { const s = L.byId[e.s]; return s.kind === 'root' ? [1, -ROOT_ORDER.indexOf(s.id)] : [0, s.out.length]; };
  const stronger = (a, b) => { const [ra, xa] = pull(a), [rb, xb] = pull(b); return ra !== rb ? ra > rb : xa > xb; };
  // A root context file hangs under nothing: it is where the tree starts. So its references are
  // parents even where they close a cycle; any other back-edge could close a loop of parents.
  L.nodes.filter(n => n.kind !== 'root').forEach(n => {
    let best = null;
    n.inc.forEach(e => {
      if(e.back && L.byId[e.s].kind !== 'root') return;
      if(!best || stronger(e, best)) best = e;
    });
    if(best){ n.parent = best.s; best.tree = true; L.byId[best.s].kids.push(n); }
  });
  L.nodes.forEach(n => n.kids.sort((a, b) => (kindRank(a) - kindRank(b)) || a.title.localeCompare(b.title)));
}

// Column x per tree depth, each as wide as its widest box.
function columns(roots){
  const widths = [];
  const walk = (n, d) => { widths[d] = Math.max(widths[d] || 0, n.w); n.kids.forEach(k => walk(k, d + 1)); };
  roots.forEach(r => walk(r, 0));
  const xs = [20];
  widths.forEach((w, d) => { xs[d + 1] = xs[d] + w + GAPX; });
  return xs;
}

export function layout(L){
  const ranks = L.nodes.map(n => n.rank), lo = Math.min(...ranks), hi = Math.max(...ranks);
  L.nodes.forEach(n => { [n.w, n.h, n.s] = boxSize(n, lo, hi); });
  treeParents(L);
  const linked = n => n.out.length || n.inc.length;
  const roots = L.nodes.filter(n => (linked(n) || n.kind === 'root') && !n.parent).sort(rootsFirst);
  const xs = columns(roots);
  let y = 20;
  roots.forEach(r => { y = place(r, 0, y, xs) + 90; });
  const isolated = L.nodes.filter(n => !linked(n) && n.kind !== 'root');
  L.isoY = null;
  if(!isolated.length) return;
  const cols = Math.max(4, Math.ceil(Math.sqrt(isolated.length * 2)));
  let gx = 20, gy = roots.length ? y + 60 : 20, rowH = 0;
  L.isoY = gy - 40;
  isolated.forEach((n, i) => {
    n.x = gx; n.y = gy; rowH = Math.max(rowH, n.h); gx += n.w + 24;
    if((i + 1) % cols === 0){ gx = 20; gy += rowH + 24; rowH = 0; }
  });
}

// Places n's subtree from y = top down and returns the bottom of its band.
function place(n, depth, top, xs){
  n.x = xs[depth];
  const branch = n.kids.filter(k => k.kids.length), leaves = n.kids.filter(k => !k.kids.length);
  let y = top;
  branch.forEach(k => { y = place(k, depth + 1, y, xs) + GAPY * 3; });
  if(leaves.length) y = fan(leaves, xs[depth + 1], y);
  const kidsBottom = n.kids.length ? y - (leaves.length ? GAPY : GAPY * 3) : top;
  if(n.kids.length){
    const first = n.kids.reduce((m, k) => Math.min(m, k.y), Infinity);
    n.y = Math.max(top, (first + kidsBottom) / 2 - n.h / 2);
  } else n.y = top;
  return Math.max(kidsBottom, n.y + n.h);
}

// Leaf children wrap into side-by-side columns, one group per kind, below the branch children.
function fan(leaves, x0, top){
  const groups = [0, 1, 2, 3].map(r => leaves.filter(k => kindRank(k) === r)).filter(g => g.length);
  let bottom = top, x = x0;
  groups.forEach(g => {
    const cols = Math.ceil(g.length / WRAP), per = Math.ceil(g.length / cols);
    for(let c = 0; c < cols; c++){
      const col = g.slice(c * per, (c + 1) * per);
      let cy = top;
      col.forEach(k => { k.x = x; k.y = cy; cy += k.h + GAPY; });
      x += Math.max(...col.map(k => k.w)) + FANGAP;
      bottom = Math.max(bottom, cy);
    }
  });
  return bottom;
}
