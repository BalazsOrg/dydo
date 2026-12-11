// Criterion 4, the box header: an SVG chevron with a real margin, padding above the description,
// and the whole header a toggle, by click, by a click with a hand's jitter, and by keyboard.
import {shift} from './claims-drag.mjs';

// Whether the box holds an element matching selector at all, and whether a reader sees it (__seen):
// absence is claimed by the first, presence by the second.
const boxHas = (d, id, selector) => d.fn((id, s) => !!document.querySelector(`.n[data-id="${CSS.escape(id)}"] ${s}`), id, selector);
const boxShows = (d, id, selector) => d.fn((id, s) => __seen(document.querySelector(`.n[data-id="${CSS.escape(id)}"] ${s}`)), id, selector);

export async function headerClaims({d, claim, assert, fresh}){
  await fresh();
  let current = null;
  const box = async () => {
    current = await d.centreBox();
    const t = await d.visible(current + ' .hd .t');
    assert(t, 'no collapsed box header on screen');
    return t;
  };
  await claim('header: the chevron is an SVG with a real margin, and the description sits below with padding', async () => {
    const t = await box();
    const m = await d.fn(id => {
      const n = document.querySelector(`.n[data-id="${CSS.escape(id)}"]`), k = n.getBoundingClientRect().width / n.offsetWidth;
      const r = s => n.querySelector(s).getBoundingClientRect();
      const b = n.getBoundingClientRect(), cv = r('.cv'), title = r('.t'), tags = r('.tg'), desc = n.querySelector('.d');
      const descTop = desc ? desc.getBoundingClientRect().top + parseFloat(getComputedStyle(desc).paddingTop) * k : null;
      return {svg: __seen(n.querySelector('.cv svg path')), left: (cv.left - b.left) / k, top: (cv.top - b.top) / k,
        gap: (title.left - cv.right) / k, below: desc ? (descTop - tags.bottom) / k : null};
    }, t.id);
    assert(m.svg, 'the chevron is not an SVG path');
    assert(m.left >= 6 && m.top >= 6 && m.gap >= 6, `chevron margins left ${m.left} top ${m.top} gap ${m.gap} are under 6px`);
    assert(m.below === null || m.below >= 8, `only ${m.below}px between header and description`);
    return `chevron margins ${m.left.toFixed(1)}/${m.top.toFixed(1)}/${m.gap.toFixed(1)}px, header to description ${m.below?.toFixed(1)}px`;
  });
  await claim('header: a click on the title expands the box and turns the chevron', async () => {
    const t = await box();
    await d.click(t);
    const s = await d.fn(id => {
      const n = document.querySelector(`.n[data-id="${CSS.escape(id)}"]`), hd = n.querySelector('.hd');
      const m = new DOMMatrix(getComputedStyle(n.querySelector('.cv')).transform);
      return {prose: __seen(n.querySelector('pre.prose')), aria:hd.getAttribute('aria-expanded'), a: m.a, b: m.b};
    }, t.id);
    assert(s.prose && s.aria === 'true', 'the box did not expand');
    assert(Math.abs(s.a) < 1e-6 && Math.abs(s.b - 1) < 1e-6, `chevron not turned 90deg (matrix a=${s.a} b=${s.b})`);
  });
  await claim('header: a click on the header tags collapses it again, and the chevron re-expands it', async () => {
    const ex = await d.visible(current + '.ex .hd .tg');
    assert(ex, 'no expanded header on screen');
    await d.click(ex);
    assert(!(await boxHas(d, ex.id, 'pre')), 'a click on the tags did not collapse the box');
    const cv = await d.fn(id => {
      const r = document.querySelector(`.n[data-id="${CSS.escape(id)}"] .cv`).getBoundingClientRect();
      return {x: r.left + r.width / 2, y: r.top + r.height / 2};
    }, ex.id);
    await d.click(cv);
    assert(await boxShows(d, ex.id, 'pre.prose'), 'a click on the chevron did not expand the box');
    await d.click(cv);
  });
  await claim('header: a click whose pointer jitters a few pixels still toggles the box', async () => {
    const t = await box();
    await d.hover(t.x, t.y);
    await d.press(t.x, t.y);
    await d.moveHeld(t, shift(t, 2, 1), 2);
    await d.release(t.x + 2, t.y + 1);
    assert(await boxShows(d, t.id, 'pre.prose'), 'a click with 2px of jitter did not expand the box');
    await d.click(await d.visible(current + '.ex .hd .t'));
  });
  await claim('header: Enter and Space on a focused header toggle it, and the header keeps focus', async () => {
    const t = await box();
    await d.fn(id => document.querySelector(`.n[data-id="${CSS.escape(id)}"] .hd`).focus(), t.id);
    // Expanded means prose a reader sees; prose that is there but hidden reads as neither.
    const state = () => d.fn(id => ({ex: (p => p ? __seen(p) || 'hidden' : false)(document.querySelector(`.n[data-id="${CSS.escape(id)}"] pre.prose`)),
      focus: document.activeElement === document.querySelector(`.n[data-id="${CSS.escape(id)}"] .hd`)}), t.id);
    const seen = [];
    for(const k of ['Enter', 'Enter', ' ', ' ']){ await d.key(k); seen.push(await state()); }
    const want = [true, false, true, false];
    assert(seen.every((s, i) => s.ex === want[i] && s.focus), `expanded/focused after each key: ${JSON.stringify(seen)}`);
  });
  await claim('header: a click on the description selects the box without expanding it', async () => {
    const t = await d.visible(await d.centreBox() + ' .d');
    assert(t, 'no description on screen');
    await d.click(t);
    const s = await d.fn(id => ({side: __seen(document.querySelector('#side')),
      sel: document.querySelector(`.n[data-id="${CSS.escape(id)}"]`).classList.contains('sel'),
      prose: !!document.querySelector(`.n[data-id="${CSS.escape(id)}"] pre`)}), t.id);
    await d.ev(`select(null)`);
    assert(s.side && s.sel && !s.prose, `side panel ${s.side}, selected ${s.sel}, expanded ${s.prose}`);
  });
}
