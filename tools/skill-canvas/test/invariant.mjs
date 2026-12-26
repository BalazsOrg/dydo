// The invariant every change of layout, view or panels keeps: the selected box lies in the free
// canvas, the canvas less every open panel, the toggles and the legend. Across, the whole box must lie
// there, both edges, whenever it fits the largest free rectangle less a 16px margin each side with its
// text drawn at LEGIBLE or larger; only a box too wide even then may show just its left part. Down,
// a box taller than the free rectangle less its margins shows its top part. Either way the part that
// must show runs from the box's corner, so it holds the header and the start of the prose whenever
// the free canvas is taller than they are.

export const PANELS = ['#stats', '#side', '#toggles', '#legend'];
const MARGIN = 16;
// The least scale a box's text may be zoomed out to so the box fits across the free canvas.
export const LEGIBLE = .4;

// Page-side: the largest free rectangles, and for the selected box what must show of it in each, as
// [box element, box rectangle, [{F, must}]], or null when nothing is selected. The free rectangles
// are found here on their own: the largest over every pair of canvas and panel edges across and down
// that meets no seen panel; when several tie, the invariant may hold in any one. With wholeAt, as after
// a link to a file, a box that would fit a free rectangle whole at that scale must show whole.
const MUST = `(panels, margin, legible, wholeAt) => {
  const id = selected;
  if(!id) return null;
  const box = document.querySelector('#world .n[data-id="' + CSS.escape(id) + '"]');
  if(!__seen(box)) return {id, box: null};
  const c = document.querySelector('#vp').getBoundingClientRect();
  const open = panels.map(s => [s, document.querySelector(s)]).filter(([, el]) => __seen(el)).map(([s, el]) => [s, el.getBoundingClientRect()]);
  const meets = (a, b) => Math.min(a.right, b.right) - Math.max(a.left, b.left) > .5 && Math.min(a.bottom, b.bottom) - Math.max(a.top, b.top) > .5;
  const cuts = (lo, hi, a, b) => [lo, hi, ...open.flatMap(([, p]) => [p[a], p[b]])].filter(v => v >= lo && v <= hi);
  let most = 0, largest = [];
  for(const left of cuts(c.left, c.right, 'left', 'right')) for(const right of cuts(c.left, c.right, 'left', 'right'))
    for(const top of cuts(c.top, c.bottom, 'top', 'bottom')) for(const bottom of cuts(c.top, c.bottom, 'top', 'bottom')){
      const r = {left, right, top, bottom, w: right - left, h: bottom - top};
      if(r.w <= 0 || r.h <= 0 || r.w * r.h < most - 1 || open.some(([, p]) => meets(p, r))) continue;
      if(r.w * r.h > most + 1) largest = [];
      most = Math.max(most, r.w * r.h);
      largest.push(r);
    }
  const r = box.getBoundingClientRect(), s = +box.style.getPropertyValue('--s') || 1;
  const musts = largest.map(F => {
    const whole = wholeAt && box.offsetWidth * wholeAt <= F.w - 2 * margin && box.offsetHeight * wholeAt <= F.h - 2 * margin;
    const across = whole || box.offsetWidth * legible / s <= F.w - 2 * margin + .5;
    return {F, must: {left: r.left, top: r.top, right: across ? r.right : r.left + Math.min(r.width, F.w - 2 * margin),
      bottom: whole ? r.bottom : r.top + Math.min(r.height, F.h - 2 * margin)}};
  });
  return {id, box, r, c, open, meets, musts};
}`;

// Page-side, by __seen and rectangle intersection: what breaks the invariant for the selected box, or
// [] when it holds or nothing is selected.
export const selectionClear = (d, wholeAt = 0) => d.ev(`(() => {
  const m = (${MUST})(${JSON.stringify(PANELS)}, ${MARGIN}, ${LEGIBLE}, ${wholeAt});
  if(!m) return [];
  const {id, box, r, c, open, meets, musts} = m;
  if(!box) return [id + ' is selected but not seen'];
  const at = b => Math.round(b.left) + '–' + Math.round(b.right) + ' × ' + Math.round(b.top) + '–' + Math.round(b.bottom);
  const verdicts = musts.map(({must}) => {
    const bad = [];
    if(must.left < c.left - .5 || must.top < c.top - .5 || must.right > c.right + .5 || must.bottom > c.bottom + .5) bad.push('it leaves the canvas ' + at(c));
    for(const [s, p] of open) if(meets(p, must)) bad.push(s + ' at ' + at(p) + ' covers it');
    return bad.length ? id.split('/').slice(-2).join('/') + ' at ' + at(r) + ' (must show ' + at(must) + '): ' + bad.join(', ') : '';
  });
  return verdicts.includes('') ? [] : verdicts.length ? verdicts.slice(0, 1) : ['no canvas is free to show ' + id];
})()`);

// Page-side, by hit-testing: each character of the selected box's expanded prose, in its first LINES
// lines that lie in what must show of the box, at whose centre a reader sees a panel or the top bar,
// or that lies off the window; [] when none is, or the selected box is not expanded. Lines past the
// prose's own scrolled view are not drawn, so they are not asked about. What the canvas itself puts
// there is not asked about either: at a Fit view's scale a glyph is a fraction of a pixel, and the
// hit falls on the box's own edge.
const LINES = 12;
export const proseClear = (d, wholeAt = 0) => d.ev(`(() => {
  const m = (${MUST})(${JSON.stringify(PANELS)}, ${MARGIN}, ${LEGIBLE}, ${wholeAt});
  const pre = m && m.box && m.box.querySelector('pre.prose');
  if(!pre || !pre.firstChild) return [];
  const text = pre.firstChild, view = pre.getBoundingClientRect();
  const per = m.musts.map(({must}) => {
    const bad = [], tops = [];
    let seen = 0;
    for(let i = 0; i < text.length; i++){
      if(/\\s/.test(text.data[i])) continue;
      const range = document.createRange();
      range.setStart(text, i); range.setEnd(text, i + 1);
      const q = range.getBoundingClientRect(), x = q.left + q.width / 2, y = q.top + q.height / 2;
      if(y > view.bottom || y > must.bottom) break;
      if(y < view.top || y < must.top || x > must.right) continue;
      if(!tops.includes(Math.round(q.top))){ if(tops.length === ${LINES}) break; tops.push(Math.round(q.top)); }
      seen++;
      const hit = document.elementFromPoint(x, y), over = hit ? hit.closest(${JSON.stringify([...PANELS, 'body > header'].join(', '))}) : 'the window’s edge';
      if(over) bad.push('“' + text.data[i] + '” at ' + Math.round(x) + ',' + Math.round(y) + ' under ' + (over.id || over.tagName || over));
    }
    return bad.length ? bad.length + ' of ' + seen + ' characters in the first ' + tops.length + ' lines of ' +
      m.id.split('/').slice(-2).join('/') + '’s prose are hidden: ' + bad.slice(0, 3).join(', ') : '';
  });
  return per.includes('') || !per.length ? [] : per.slice(0, 1);
})()`);

// Page-side, for the selected box: the scale it is drawn at, the scale its text is drawn at, box
// sizing included, and whether it is drawn exactly as wide as a largest free rectangle less its
// margins, as when zoomed out to fit across.
export const selectedScale = d => d.ev(`(() => {
  const m = (${MUST})(${JSON.stringify(PANELS)}, ${MARGIN}, ${LEGIBLE}, 0), b = m.box;
  const k = b.getBoundingClientRect().width / b.offsetWidth;
  return {k, text: k * (+b.style.getPropertyValue('--s') || 1), across: m.musts.some(({F}) => Math.abs(m.r.width - (F.w - 2 * ${MARGIN})) < 1)};
})()`);

// Waits for the page to handle what the last input caused, a window resize included.
export const settled = d => d.ev('new Promise(r => requestAnimationFrame(() => requestAnimationFrame(r)))');
