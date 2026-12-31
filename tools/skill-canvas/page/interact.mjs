// Pointer gestures on the canvas. A press outside expanded prose captures the pointer, so every
// later move and the release reach the canvas wherever the pointer goes, even outside the window.
// The gesture ends on release, cancel, lost capture, window blur, or a move with no button held
// (a release the page never saw). Under the drag threshold the press is a click: a header toggles
// its box, a box body selects it, and empty canvas clears the selection. Over it the press pans.

import {layout} from './layout.mjs';
import {applyView, fit, keepSelectionVisible, render, select, vp, world} from './render.mjs';

const DRAG_THRESHOLD = 4;
let gesture = null;

const isProse = el => !!el.closest('.n.ex pre.prose');

vp.addEventListener('pointerdown', e => {
  if(e.button !== 0 || gesture || isProse(e.target)) return;
  e.preventDefault();
  getSelection().removeAllRanges();
  vp.setPointerCapture(e.pointerId);
  gesture = {id: e.pointerId, x: e.clientX, y: e.clientY, vx: view.x, vy: view.y, target: e.target, panning: false};
});

vp.addEventListener('pointermove', e => {
  if(!gesture || e.pointerId !== gesture.id) return;
  if(!(e.buttons & 1)) return endGesture();
  const dx = e.clientX - gesture.x, dy = e.clientY - gesture.y;
  if(!gesture.panning && Math.hypot(dx, dy) < DRAG_THRESHOLD) return;
  gesture.panning = true;
  vp.classList.add('drag');
  view.x = gesture.vx + dx; view.y = gesture.vy + dy;
  applyView();
});

vp.addEventListener('pointerup', e => {
  if(!gesture || e.pointerId !== gesture.id) return;
  const {target, panning} = gesture;
  endGesture();
  if(!panning) click(target);
});

vp.addEventListener('pointercancel', () => endGesture());
vp.addEventListener('lostpointercapture', () => endGesture());
addEventListener('blur', () => endGesture());
vp.addEventListener('dragstart', e => e.preventDefault());
// A click never focuses a header (the press is prevented), so a header takes focus from the keyboard,
// or from the page's own refocus after a toggle. Its box becomes the selected one, kept in sight.
vp.addEventListener('focusin', e => { const box = e.target.closest('.n'); if(box && box.dataset.id !== selected) select(box.dataset.id); });

function endGesture(){
  if(!gesture) return;
  const id = gesture.id;
  gesture = null;
  vp.classList.remove('drag');
  if(vp.hasPointerCapture(id)) vp.releasePointerCapture(id);
}

function click(target){
  const box = target.closest('.n');
  if(box && target.closest('.hd')) toggleBox(box.dataset.id);
  else if(box) select(box.dataset.id);
  else if(target === vp || target === world || target.closest('svg')) select(null);
}

// Lays the library out again after a box changed size, keeping the toggled box where it was on screen.
function relayout(anchorId){
  const n = anchorId && cur.byId[anchorId], before = n && {x: n.x, y: n.y};
  layout(cur); render();
  if(n){ view.x += (before.x - n.x) * view.k; view.y += (before.y - n.y) * view.k; applyView(); }
  keepSelectionVisible();
}

function toggleBox(id){
  expanded.has(id) ? expanded.delete(id) : expanded.add(id);
  relayout(id);
}

vp.addEventListener('wheel', e => {
  const pre = e.target.closest('pre');
  if(pre && !e.ctrlKey && pre.scrollHeight > pre.clientHeight) return;
  e.preventDefault();
  const r = vp.getBoundingClientRect(), mx = e.clientX - r.left, my = e.clientY - r.top;
  const k = Math.min(3, Math.max(.05, view.k * Math.exp(-e.deltaY * (e.deltaMode ? 0.05 : 0.0015))));
  view.x = mx - (mx - view.x) * k / view.k; view.y = my - (my - view.y) * k / view.k; view.k = k;
  applyView();
}, {passive: false});

addEventListener('keydown', e => {
  if(e.key === 'Escape') select(null);
  if(e.key === 'f' && !e.target.closest('input')) fit();
  const hd = e.target.closest && e.target.closest('.hd');
  if(hd && (e.key === 'Enter' || e.key === ' ')){
    e.preventDefault();
    const id = hd.closest('.n').dataset.id;
    toggleBox(id);
    // The box was drawn anew; keep the keyboard on its header so the next key toggles it back.
    world.querySelector(`.n[data-id="${CSS.escape(id)}"] .hd`).focus({preventScroll: true});
  }
});
