// The invariant every change of layout, view or panels keeps: the selected box lies in the free
// canvas, the canvas less every open panel, the toggles and the legend. When the box is bigger than
// the largest free rectangle less a 16px margin each side, its top left part of that size must lie
// there instead: from the box's corner, so it holds the header and the start of the prose whenever
// the free canvas is taller than they are.

export const PANELS = ['#stats', '#side', '#toggles', '#legend'];
const MARGIN = 16;

// Page-side, by __seen and rectangle intersection: what breaks the invariant for the selected box, or
// [] when it holds or nothing is selected. The free rectangle is found here on its own: the largest
// one over every pair of canvas and panel edges across and down that meets no seen panel. With
// wholeAt, as after a link to a file, a box that would fit the free rectangle whole at that scale
// must show whole.
export const selectionClear = (d, wholeAt = 0) => d.fn((panels, margin, wholeAt) => {
  const id = selected;
  if(!id) return [];
  const box = document.querySelector(`#world .n[data-id="${CSS.escape(id)}"]`);
  if(!__seen(box)) return [`${id} is selected but not seen`];
  const c = document.querySelector('#vp').getBoundingClientRect();
  const open = panels.map(s => [s, document.querySelector(s)]).filter(([, el]) => __seen(el)).map(([s, el]) => [s, el.getBoundingClientRect()]);
  const meets = (a, b) => Math.min(a.right, b.right) - Math.max(a.left, b.left) > .5 && Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top) > .5;
  const cuts = (lo, hi, a, b) => [lo, hi, ...open.flatMap(([, p]) => [p[a], p[b]])].filter(v => v >= lo && v <= hi);
  // Every free rectangle of the largest area; when several tie, the invariant may hold in any one.
  let most = 0, largest = [];
  for(const left of cuts(c.left, c.right, 'left', 'right')) for(const right of cuts(c.left, c.right, 'left', 'right'))
    for(const top of cuts(c.top, c.bottom, 'top', 'bottom')) for(const bottom of cuts(c.top, c.bottom, 'top', 'bottom')){
      const r = {left, right, top, bottom, w: right - left, h: bottom - top};
      if(r.w <= 0 || r.h <= 0 || r.w * r.h < most - 1 || open.some(([, p]) => meets(p, r))) continue;
      if(r.w * r.h > most + 1) largest = [];
      most = Math.max(most, r.w * r.h);
      largest.push(r);
    }
  const r = box.getBoundingClientRect();
  const at = b => `${Math.round(b.left)}–${Math.round(b.right)} × ${Math.round(b.top)}–${Math.round(b.bottom)}`;
  const verdicts = largest.map(F => {
    const whole = wholeAt && box.offsetWidth * wholeAt <= F.w - 2 * margin && box.offsetHeight * wholeAt <= F.h - 2 * margin;
    const must = whole ? r : {left: r.left, top: r.top, right: r.left + Math.min(r.width, F.w - 2 * margin), bottom: r.top + Math.min(r.height, F.h - 2 * margin)};
    const bad = [];
    if(must.left < c.left - .5 || must.top < c.top - .5 || must.right > c.right + .5 || must.bottom > c.bottom + .5) bad.push(`it leaves the canvas ${at(c)}`);
    for(const [s, p] of open) if(meets(p, must)) bad.push(`${s} at ${at(p)} covers it`);
    return bad.length ? `${id.split('/').slice(-2).join('/')} at ${at(r)} (must show ${at(must)}): ${bad.join(', ')}` : '';
  });
  return verdicts.includes('') ? [] : verdicts.length ? verdicts.slice(0, 1) : [`no canvas is free to show ${id}`];
}, PANELS, MARGIN, wholeAt);

// Page-side: the scale the selected box is drawn at.
export const selectedScale = d => d.ev(`(() => { const b = document.querySelector('#world .n[data-id="' + CSS.escape(selected) + '"]');
  return b.getBoundingClientRect().width / b.offsetWidth; })()`);

// Waits for the page to handle what the last input caused, a window resize included.
export const settled = d => d.ev('new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)))');
