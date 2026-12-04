// Criterion 3, selection: only a file's prose is selectable, on an expanded box or in the side
// panel; a drag anywhere else selects nothing.
import {shift} from './claims-drag.mjs';

const boxHas = (d, id, selector) => d.fn((id, s) => !!document.querySelector(`.n[data-id="${CSS.escape(id)}"] ${s}`), id, selector);

export async function selectionClaims({d, claim, assert, shot, fresh}){
  const none = async () => {
    const s = await d.selection();
    assert(s === '', `selected "${s.slice(0, 60).replace(/\s+/g, ' ')}"`);
  };
  // A drag from inside a prose element's top left must select a run of its text and not pan.
  async function selectsProse(pre, within){
    const t0 = await d.transform();
    const a = {x: pre.left + 14, y: pre.top + 12};
    await d.drag(a, shift(a, Math.min(pre.w - 40, 300), Math.min(pre.h - 30, 160)));
    const text = await d.selection();
    const inside = await d.fn(s => !!getSelection().anchorNode?.parentElement?.closest(s), within);
    assert(text.length > 20 && inside, `selection "${text.slice(0, 40)}" is not inside ${within}`);
    assert(await d.transform() === t0, 'selecting prose panned the view');
    return `${text.length} characters selected`;
  }
  await claim('select: a drag across the canvas and its boxes selects no text', async () => {
    await fresh();
    const p = await d.emptyPoint();
    await d.drag(p, shift(p, -420, 260));
    await none();
  });
  await claim('select: a drag that starts on a box header selects no text and does not toggle the box', async () => {
    await fresh();
    const h = await d.visible(await d.centreBox() + ' .hd .t');
    assert(h, 'no box header on screen');
    await d.drag(h, shift(h, 180, 120));
    await none();
    assert(!(await boxHas(d, h.id, 'pre')), 'a pan from the header expanded the box');
  });
  await claim('select: a drag on a collapsed box description selects no text', async () => {
    await fresh();
    const t = await d.visible(await d.centreBox() + ' .d');
    assert(t, 'no description on screen');
    await d.drag(t, shift(t, 220, 60));
    await none();
  });
  await claim('select: a double-click on a box title selects no text', async () => {
    await fresh();
    const t = await d.visible(await d.centreBox() + ' .hd .t');
    assert(t, 'no box title on screen');
    await d.dblclick(t);
    await none();
  });
  await claim('select: a drag across the legend selects no text', async () => {
    await fresh();
    const r = await d.fn(() => { const b = document.querySelector('#legend').getBoundingClientRect(); return [b.left, b.top, b.right, b.bottom]; });
    await d.drag({x: r[0] + 30, y: r[1] + 10}, {x: r[2] - 20, y: r[3] - 10});
    await none();
  });
  await claim('select: nothing but file prose is selectable', async () => {
    await fresh();
    const styles = await d.fn(() => ['body', 'header', '#vp', '.n .hd', '.n .t', '.n .d', '#side .sh'].map(s =>
      [s, getComputedStyle(document.querySelector(s)).userSelect]));
    const loose = styles.filter(([, v]) => v !== 'none');
    assert(!loose.length, `user-select is not none on ${loose.map(x => x.join('=')).join(', ')}`);
  });
  await claim('select: a drag inside expanded prose selects that prose and does not pan', async () => {
    await fresh();
    const b = await d.centreBox(), h = await d.visible(b + ' .hd .t');
    assert(h, 'no collapsed header to expand');
    await d.click(h);
    const pre = await d.visible(b + ' pre.prose');
    assert(pre, 'no expanded prose on screen');
    const detail = await selectsProse(pre, 'pre.prose');
    await shot('expanded-prose-selection.png');
    return detail;
  });
  await claim('select: a pan on the canvas afterwards clears the prose selection', async () => {
    const p = await d.emptyPoint();
    assert(await d.selection() !== '', 'no prose selection to clear');
    await d.drag(p, shift(p, 60, 30));
    assert(await d.selection() === '', 'the prose selection survived a pan');
  });
  await claim('select: a drag inside the side panel\'s prose selects that prose', async () => {
    await fresh();
    const t = await d.visible(await d.centreBox() + ' .d');
    assert(t, 'no description to click');
    await d.click(t);
    const pre = await d.visible('#stext');
    assert(pre, 'the side panel shows no prose');
    return selectsProse(pre, '#stext');
  });
}
