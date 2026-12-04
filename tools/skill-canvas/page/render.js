// Drawing: boxes, arrows, the view transform, and the focus of a selected box.

const $ = s => document.querySelector(s);
const vp = $('#vp'), world = $('#world'), eg = $('#eg');
const ui = {legend: true, stats: false, rank: false};
let cur = null, view = {x: 40, y: 40, k: .6}, expanded = new Set(), allExpanded = false, selected = null, showAll = true;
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

function relayout(anchorId){
  const n = anchorId && cur.byId[anchorId], before = n && {x: n.x, y: n.y};
  layout(cur); render();
  // Keep the toggled box where it was on screen.
  if(n){ view.x += (before.x - n.x) * view.k; view.y += (before.y - n.y) * view.k; applyView(); }
}

function applyView(){ world.style.transform = `translate(${view.x}px,${view.y}px) scale(${view.k})`; }

// The canvas area not covered by the statistics panel or the file panel.
function freeArea(){
  const left = ui.stats ? 392 : 0, right = selected ? Math.min(560, innerWidth) : 0;
  return {left, w: Math.max(200, vp.clientWidth - left - right), h: vp.clientHeight};
}

function fit(){
  const L = cur;
  if(!L.nodes.length) return;
  let x0 = Infinity, y0 = Infinity, x1 = -Infinity, y1 = -Infinity;
  L.nodes.forEach(n => { x0 = Math.min(x0, n.x); y0 = Math.min(y0, n.y); x1 = Math.max(x1, n.x + n.w); y1 = Math.max(y1, n.y + n.h); });
  const A = freeArea(), top = 52;
  const k = Math.min(1.2, (A.w - 40) / (x1 - x0), (A.h - top - 20) / (y1 - y0));
  view = {k, x: A.left + (A.w - (x1 - x0) * k) / 2 - x0 * k, y: top + (A.h - top - (y1 - y0) * k) / 2 - y0 * k};
  applyView();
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

function select(id){ selected = id; applyFocus(); }

function centerOn(id){
  const n = cur.byId[id], A = freeArea();
  view.x = A.left + A.w / 2 - (n.x + n.w / 2) * view.k;
  view.y = A.h / 2 - (n.y + n.h / 2) * view.k;
  applyView();
}
