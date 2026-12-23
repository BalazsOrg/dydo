// Tabs, header buttons and the three panel toggles.

import {prep} from './graph.mjs';
import {layout, ui} from './layout.mjs';
import {$, applyFocus, applyView, esc, fit, keepSelectionVisible, render, select, shortSha} from './render.mjs';
import {renderStats} from './stats.mjs';
import './interact.mjs';

const LIBS = JSON.parse(document.getElementById('data').textContent);
const states = {};
let allExpanded = false;

function showLib(key){
  if(cur) states[cur.key] = {view: {...view}, expanded: new Set(expanded), selected, allExpanded};
  cur = LIBS.find(l => l.key === key);
  const st = states[key];
  expanded = st ? st.expanded : new Set(); selected = st ? st.selected : null; allExpanded = st ? st.allExpanded : false;
  $('#expandAll').textContent = allExpanded ? 'Collapse all' : 'Expand all';
  document.querySelectorAll('.tab').forEach(t => t.classList.toggle('on', t.dataset.k === key));
  try { history.replaceState(null, '', '#' + key); } catch { /* file:// in some browsers */ }
  // The legend's text first: its height is part of what the free canvas leaves.
  const ent = cur.nodes.filter(n => n.entry).map(n => n.title);
  let meta = `${esc(cur.repo)} @ ${esc(shortSha(cur.sha, 12))} · ${cur.nodes.length} files · ${cur.edges.length} arrows · ` +
    `${cur.edges.filter(e => e.back).length} back-edges<br>entries: ${esc(ent.join(', '))}`;
  const pm = cur.nodes.find(n => n.title === 'poteto-mode');
  if(pm){
    const k = pm.out.filter(e => cur.byId[e.t].title.startsWith('principle-')).length;
    meta += `<br>poteto-mode → ${k} principle leaves; missed: ${cur.principleMissing.length ? esc(cur.principleMissing.join(', ')) : 'none'}`;
  }
  $('#meta').innerHTML = meta;
  renderStats();
  // The saved view, though PageRank sizing, the panels or the window may have changed since; the
  // selected box is then brought back into the free canvas.
  layout(cur); render();
  if(st){ view = st.view; applyView(); keepSelectionVisible(); } else fit();
}

function setToggle(name, on){
  ui[name] = on;
  const button = {legend: '#tLegend', stats: '#tStats', rank: '#tRank'}[name];
  $(button).setAttribute('aria-pressed', on);
  document.body.classList.toggle('legend-open', ui.legend);
  document.body.classList.toggle('stats-open', ui.stats);
  if(name === 'stats') renderStats();
  if(name === 'rank'){ layout(cur); render(); fit(); }
  else keepSelectionVisible();
}

LIBS.forEach(prep);
$('#tabs').innerHTML = LIBS.map(l =>
  `<button class="tab" data-k="${esc(l.key)}" title="${esc(l.repo)} ${esc(l.sha)}">${esc(l.label)}<small>${esc(shortSha(l.sha, 7))}</small></button>`).join('');
$('#tabs').addEventListener('click', e => { const b = e.target.closest('.tab'); if(b) showLib(b.dataset.k); });
$('#tLegend').onclick = () => setToggle('legend', !ui.legend);
$('#tStats').onclick = () => setToggle('stats', !ui.stats);
$('#tRank').onclick = () => setToggle('rank', !ui.rank);
$('#fit').onclick = fit;
$('#expandAll').onclick = () => {
  allExpanded = !allExpanded;
  expanded = allExpanded ? new Set(cur.nodes.map(n => n.id)) : new Set();
  $('#expandAll').textContent = allExpanded ? 'Collapse all' : 'Expand all';
  layout(cur); render(); fit();
};
$('#arrows').onclick = () => { showAll = !showAll; $('#arrows').textContent = showAll ? 'All arrows' : 'Selected arrows'; applyFocus(); };
$('#sclose').onclick = () => select(null);
const goTo = e => { const a = e.target.closest('[data-go]'); if(a) select(a.dataset.go, true); };
$('#srefs').addEventListener('click', goTo);
$('#stats').addEventListener('click', goTo);
addEventListener('resize', () => keepSelectionVisible());
$('#theme').onclick = () => {
  const r = document.documentElement;
  const dark = r.dataset.theme ? r.dataset.theme === 'dark' : matchMedia('(prefers-color-scheme: dark)').matches;
  r.dataset.theme = dark ? 'light' : 'dark';
};
document.body.classList.add('legend-open');
const hash = location.hash.slice(1);
showLib(LIBS.some(l => l.key === hash) ? hash : LIBS[0].key);
