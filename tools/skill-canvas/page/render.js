// Drawing: boxes, arrows, the view transform, and the focus of a selected box.

const $ = s => document.querySelector(s);
const vp = $('#vp'), world = $('#world'), eg = $('#eg');
const ui = {legend: true, stats: false, rank: false};
// The scale a file reached from a link is drawn at, at least; and the least scale its text is drawn
// at, box sizing included, when the box is zoomed out to fit across the free canvas: a title at 5.2px,
// prose at 4.4px. At LEGIBLE an expanded box is 184px wide, so it fits the 240px of canvas the panels
// leave at 1024px.
const READABLE = .6, LEGIBLE = .4;
let cur = null, view = {x: 40, y: 40, k: READABLE},expanded = new Set(), allExpanded = false, selected = null, showAll = true;
const CHEVRON = '<svg viewBox="0 0 16 16" aria-hidden="true"><path d="M6 3.5 10.5 8 6 12.5"/></svg>';

const esc = s => String(s).replace(/[&<>"]/g, c => ({'&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;'}[c]));
const fmt = x => Math.round(x).toLocaleString('en-US');
// The commit cut to k hex digits, keeping a "+dirty" mark on the working tree's.
const shortSha = (sha, k) => sha.replace(/^[0-9a-f]+/, h => h.slice(0, k));

function edgePath(e){
  const s = cur.byId[e.s], t = cur.byId[e.t];
  if(t.x > s.x + s.w){
    const sx = s.x + s.w, sy = s.y + Math.min(s.h / 2, 46), tx = t.x, ty = t.y + Math.min(t.h / 2, 46);
    const mx = sx + Math.min(GAPX * .8, (tx - sx) / 2);
    return `M${sx},${sy} C${mx},${sy} ${mx},${ty} ${tx},${ty}`;
  }
  // Backward or same column: arc over the top.
  const sx = s.x + s.w / 2, sy = s.y, tx = t.x + t.w / 2, ty = t.y;
  const lift = 50 + Math.abs(sx - tx) * .12 + Math.abs(sy - ty) * .05;
  return `M${sx},${sy} C${sx},${Math.min(sy, ty) - lift} ${tx},${Math.min(sy, ty) - lift} ${tx},${ty}`;
}

function boxHtml(n){
  const ex = expanded.has(n.id), tags = [];
  if(n.entry) tags.push('<span class="tag entry">entry</span>');
  if(n.dmi) tags.push('<span class="tag dmi">user-only</span>');
  if(n.kind !== 'skill') tags.push(`<span class="tag ${n.kind}">${n.kind === 'root' ? 'root context' : n.kind}</span>`);
  tags.push(`<span class="tag">in ${n.inc.length} · out ${n.out.length}</span>`);
  return `<div class="hd" role="button" tabindex="0" aria-expanded="${ex}" title="${ex ? 'Collapse' : 'Expand'}">` +
    `<span class="cv">${CHEVRON}</span><div class="hx"><div class="t">${esc(n.title)}</div>` +
    `<div class="tg">${tags.join('')}</div></div></div>` +
    (n.desc ? `<div class="d">${esc(n.desc)}</div>` : '') +
    (ex ? `<pre class="prose">${esc(n.text)}</pre>` : '');
}

function render(){
  const L = cur;
  world.querySelectorAll('.n,.iso').forEach(x => x.remove());
  eg.innerHTML = '';
  const frag = document.createDocumentFragment();
  L.nodes.forEach(n => {
    const d = document.createElement('div');
    d.className = `n ${n.kind}${n.dmi ? ' dmi' : ''}${n.entry ? ' entry' : ''}${expanded.has(n.id) ? ' ex' : ''}`;
    d.dataset.id = n.id;
    d.dataset.rank = n.rank;
    Object.assign(d.style, {left: n.x + 'px', top: n.y + 'px', width: n.w + 'px', height: n.h + 'px'});
    d.style.setProperty('--s', n.s);
    d.innerHTML = boxHtml(n);
    frag.appendChild(d);
  });
  if(L.isoY != null){
    const lab = document.createElement('div');
    lab.className = 'iso';
    lab.style.cssText = `position:absolute;left:20px;top:${L.isoY}px;color:var(--muted);font-weight:600`;
    lab.textContent = 'No arrows in or out';
    frag.appendChild(lab);
  }
  world.appendChild(frag);
  const ns = 'http://www.w3.org/2000/svg';
  L.edges.forEach(e => {
    const p = document.createElementNS(ns, 'path');
    p.setAttribute('d', edgePath(e));
    p.setAttribute('class', 'e' + (e.back ? ' back' : '') + (e.tree ? ' tree' : ''));
    p.setAttribute('marker-end', 'url(#ah)');
    Object.assign(p.dataset, {s: e.s, t: e.t});
    e.el = p;
    eg.appendChild(p);
  });
  applyFocus();
}

// Lays the library out again after a box changed size, keeping the toggled box where it was on screen.
function relayout(anchorId){
  const n = anchorId && cur.byId[anchorId], before = n && {x: n.x, y: n.y};
  layout(cur); render();
  if(n){ view.x += (before.x - n.x) * view.k; view.y += (before.y - n.y) * view.k; applyView(); }
  keepSelectionVisible();
}

function applyView(){ world.style.transform = `translate(${view.x}px,${view.y}px) scale(${view.k})`; }

// What covers the canvas when open: the two panels, the toggles and the legend.
const PANELS = ['#stats', '#side', '#toggles', '#legend'];
const MARGIN = 16;

// The free canvas: the largest rectangle of the canvas that meets no open panel, in pixels from the
// canvas's top left. Each side of it lies on an edge of the canvas or of a panel, so trying every pair
// of those edges across and down finds it. Under 120px either way, too small to show a box, it is the
// whole canvas.
function freeArea(){
  const c = vp.getBoundingClientRect();
  const open = PANELS.map($).filter(el => el.getClientRects().length).map(el => el.getBoundingClientRect());
  const edges = (lo, hi, a, b) => [...new Set([lo, hi, ...open.flatMap(p => [p[a], p[b]])])].filter(v => v >= lo && v <= hi).sort((p, q) => p - q);
  const xs = edges(c.left, c.right, 'left', 'right'), ys = edges(c.top, c.bottom, 'top', 'bottom');
  let best = {x: 0, y: 0, w: c.width, h: c.height}, most = 0;
  xs.forEach((l, i) => xs.slice(i + 1).forEach(r => ys.forEach((t, j) => ys.slice(j + 1).forEach(b => {
    if((r - l) * (b - t) <= most || open.some(p => p.left < r && l < p.right && p.top < b && t < p.bottom)) return;
    most = (r - l) * (b - t);
    best = {x: l - c.left, y: t - c.top, w: r - l, h: b - t};
  }))));
  return best.w < 120 || best.h < 120 ? {x: 0, y: 0, w: c.width, h: c.height} : best;
}

// The one rule for where the selected box sits after anything moves the layout, the view or the
// panels: inside the free canvas. With readable, as for a link to a file, the box is first zoomed
// about its centre: in to READABLE when drawn smaller, and out, no further than READABLE, as far as it
// takes to fit whole. Then, readable or not, a box wider than the free canvas less its margins is
// zoomed out about its centre until it fits across, so no line of its prose runs under a panel; but
// never so far that its text is drawn under LEGIBLE. A box that is already in the free canvas stays
// put. One wholly out of it is centred in it; one partly out moves only as far as it must, MARGIN
// clear of the edge. Along a side where the box is still longer than the free canvas less its
// margins, its top left corner shows, and with it the header and the start of the prose: down the
// canvas for any box taller than it, and across only for one too wide even at LEGIBLE.
function keepSelectionVisible(readable = false){
  const n = selected && cur.byId[selected];
  if(!n) return;
  const A = freeArea();
  let k = view.k;
  if(readable) k = Math.max(READABLE, Math.min(k, (A.w - 2 * MARGIN) / n.w, (A.h - 2 * MARGIN) / n.h));
  k = Math.min(k, Math.max((A.w - 2 * MARGIN) / n.w, LEGIBLE / n.s));
  if(k !== view.k){
    const cx = view.x + (n.x + n.w / 2) * view.k, cy = view.y + (n.y + n.h / 2) * view.k;
    view = {k, x: cx - (n.x + n.w / 2) * k, y: cy - (n.y + n.h / 2) * k};
  }
  const x = view.x + n.x * view.k, y = view.y + n.y * view.k, w = n.w * view.k, h = n.h * view.k;
  const away = x + w <= A.x || x >= A.x + A.w || y + h <= A.y || y >= A.y + A.h;
  view.x += inSpan(x, w, A.x, A.w, away) - x;
  view.y += inSpan(y, h, A.y, A.h, away) - y;
  applyView();
}

// Where a box spanning p to p + size on one axis goes in the free span lo to lo + len: see above.
function inSpan(p, size, lo, len, away){
  const room = len - 2 * MARGIN;
  if(size > room) return p >= lo && p <= lo + 2 * MARGIN ? p : lo + MARGIN;
  if(away) return lo + (len - size) / 2;
  return p >= lo && p + size <= lo + len ? p : Math.min(Math.max(p, lo + MARGIN), lo + len - MARGIN - size);
}

// Shows the whole library in the middle of the free canvas, at 1.2 or as small as it takes.
function fit(){
  const L = cur;
  if(!L.nodes.length) return;
  let x0 = Infinity, y0 = Infinity, x1 = -Infinity, y1 = -Infinity;
  L.nodes.forEach(n => { x0 = Math.min(x0, n.x); y0 = Math.min(y0, n.y); x1 = Math.max(x1, n.x + n.w); y1 = Math.max(y1, n.y + n.h); });
  const A = freeArea(), k = Math.min(1.2, (A.w - 2 * MARGIN) / (x1 - x0), (A.h - 2 * MARGIN) / (y1 - y0));
  view = {k, x: A.x + (A.w - (x1 - x0) * k) / 2 - x0 * k, y: A.y + (A.h - (y1 - y0) * k) / 2 - y0 * k};
  applyView();
  keepSelectionVisible();
}

function applyFocus(){
  const L = cur;
  document.body.classList.toggle('focus', !!selected);
  world.querySelectorAll('.n').forEach(d => d.classList.remove('sel', 'nb'));
  L.edges.forEach(e => {
    e.el.classList.remove('out', 'in');
    e.el.setAttribute('marker-end', 'url(#ah)');
    e.el.style.display = (showAll || selected) ? '' : 'none';
  });
  if(!selected){ $('#side').classList.remove('open'); return; }
  const n = L.byId[selected], nb = new Set();
  world.querySelector(`.n[data-id="${CSS.escape(n.id)}"]`).classList.add('sel');
  n.out.forEach(e => { e.el.classList.add('out'); e.el.setAttribute('marker-end', 'url(#aho)'); nb.add(e.t); eg.appendChild(e.el); });
  n.inc.forEach(e => { e.el.classList.add('in'); e.el.setAttribute('marker-end', 'url(#ahi)'); nb.add(e.s); eg.appendChild(e.el); });
  if(!showAll) L.edges.forEach(e => { if(e.s !== n.id && e.t !== n.id) e.el.style.display = 'none'; });
  world.querySelectorAll('.n').forEach(d => { if(nb.has(d.dataset.id)) d.classList.add('nb'); });
  showSide(n);
}

function showSide(n){
  const L = cur;
  $('#side').classList.add('open');
  $('#stitle').textContent = n.title;
  $('#spath').textContent = `${n.id} · PageRank ${n.rank.toFixed(4)}${n.dmi ? ' · disable-model-invocation: true' : ''}${n.entry ? ' · entry' : ''}`;
  const row = (e, dir) => {
    const o = L.byId[dir === 'o' ? e.t : e.s];
    return `<div><span class="${dir}">${dir === 'o' ? '→' : '←'}</span> <a data-go="${esc(o.id)}">${esc(o.title)}</a> ` +
      `<span class="k">${e.k.join(', ')}${e.back ? ' · back-edge' : ''} — ${esc(e.ev.join(' | ').slice(0, 140))}</span></div>`;
  };
  $('#srefs').innerHTML = `<b class="o">Outgoing (${n.out.length})</b>${n.out.map(e => row(e, 'o')).join('')}` +
    `<b class="i">Incoming (${n.inc.length})</b>${n.inc.map(e => row(e, 'i')).join('')}`;
  $('#stext').textContent = n.text;
  $('#stext').scrollTop = 0;
}

// Selects a box, opening the file panel on it, or with null clears the selection and closes it.
function select(id, readable = false){ selected = id; applyFocus(); keepSelectionVisible(readable); }
