// Criteria 3 and 4: a pan always lets go, only expanded prose selects, and the box header.

const shift = (p, dx, dy) => ({x: p.x + dx, y: p.y + dy});
const boxHas = (d, id, selector) => d.fn((id, s) => !!document.querySelector(`.n[data-id="${CSS.escape(id)}"] ${s}`), id, selector);

// Every pan claim starts on a freshly loaded page, so no claim inherits another's selection or pan.
// A pan must move the view, select nothing, and end where the person lets go: afterwards a plain
// move leaves the view alone.
export async function dragClaims({d, claim, assert, fresh}){
  async function pan(start, gesture){
    await fresh();
    const p = await start();
    assert(p, 'no point to start the pan from');
    const t0 = await d.transform();
    await gesture(p);
    const t1 = await d.transform();
    const selected = await d.selection();
    await d.hover(p.x - 120, p.y + 70);
    const t2 = await d.transform();
    assert(t2 === t1, 'the view kept following the pointer, no button held, after the pan should have ended');
    assert(!(await d.panning()), 'the canvas is still in its pan state');
    assert(selected === '', `the pan selected "${selected.slice(0, 50).replace(/\s+/g, ' ')}"`);
    assert(t1 !== t0, 'the drag did not pan the view');
  }
  const bare = () => d.emptyPoint();
  const title = async () => d.visible(await d.centreBox() + ' .hd .t');
  // A press and a held move that pans, then something that must end the pan: the moves after it,
  // button still held or not, must leave the view where the interruption left it.
  const interrupted = (interrupt, held = true) => async q => {
    await d.hover(q.x, q.y);
    await d.press(q.x, q.y);
    await d.moveHeld(q, shift(q, 90, 50));
    await interrupt(q);
    const ended = await d.transform();
    if(held) await d.moveHeld(shift(q, 90, 50), shift(q, 260, 160));
    else await d.hover(q.x + 260, q.y + 160);
    const after = await d.transform();
    await d.release(q.x + 260, q.y + 160);
    assert(after === ended, 'the view kept panning after the pan should have ended');
  };
  await claim('pan: release on the canvas ends the pan', () => pan(bare, q => d.drag(q, shift(q, 160, 90))));
  await claim('pan: release over the toolbar, off the canvas, ends the pan', () =>
    pan(bare, q => d.drag(q, shift(q, 120, 40), {x: 800, y: 20})));
  await claim('pan: release outside the window ends the pan', () =>
    pan(bare, q => d.drag(q, shift(q, 120, 40), {x: -60, y: -60})));
  await claim('pan: a move with no button held ends a pan whose release was lost', () =>
    pan(bare, interrupted(async () => {}, false)));
  // Chrome gives the mouse pointer id 1.
  await claim('pan: losing pointer capture ends the pan', () => pan(bare,
    interrupted(() => d.ev(`try { document.querySelector('#vp').releasePointerCapture(1) } catch(e) {}`))));
  await claim('pan: window blur ends the pan', () => pan(bare, interrupted(() => d.ev(`dispatchEvent(new Event('blur'))`))));
  await claim('pan: a drag that starts on a box title pans and ends on release', () =>
    pan(title, q => d.drag(q, shift(q, 180, 120))));
  // The reported "sometimes it does not let go": a double-click leaves a title's word selected, a
  // press on that selection starts the browser's own drag-and-drop, which cancels the pointer, and
  // no release ever reaches the pan.
  const doubleClickedTitle = async () => {
    const q = await title();
    if(q) await d.dblclick(q);
    return q;
  };
  await claim('pan: a drag from a double-clicked title pans and ends on release', () =>
    pan(doubleClickedTitle, q => d.drag(q, shift(q, 150, 100))));
}

export async function selectionClaims({d, claim, assert, shot, fresh}){
  const none = async () => {
    const s = await d.selection();
    assert(s === '', `selected "${s.slice(0, 60).replace(/\s+/g, ' ')}"`);
  };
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
  await claim('select: nothing but expanded prose is selectable', async () => {
    await fresh();
    const styles = await d.fn(() => ['body', 'header', '#vp', '.n .hd', '.n .t', '.n .d'].map(s =>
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
    const t0 = await d.transform();
    const a = {x: pre.left + 14, y: pre.top + 12};
    await d.drag(a, shift(a, Math.min(pre.w - 40, 300), Math.min(pre.h - 30, 160)));
    const text = await d.selection();
    const inside = await d.ev(`!!getSelection().anchorNode?.parentElement?.closest('pre.prose')`);
    await shot('expanded-prose-selection.png');
    assert(text.length > 20 && inside, `selection "${text.slice(0, 40)}" is not inside the prose`);
    assert(await d.transform() === t0, 'selecting prose panned the view');
    return `${text.length} characters selected`;
  });
  await claim('select: a pan on the canvas afterwards clears the prose selection', async () => {
    const p = await d.emptyPoint();
    assert(await d.selection() !== '', 'no prose selection to clear');
    await d.drag(p, shift(p, 60, 30));
    assert(await d.selection() === '', 'the prose selection survived a pan');
  });
}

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
      return {svg: !!n.querySelector('.cv svg path'), left: (cv.left - b.left) / k, top: (cv.top - b.top) / k,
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
      return {prose: !!n.querySelector('pre.prose'), aria: hd.getAttribute('aria-expanded'), a: m.a, b: m.b};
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
    assert(await boxHas(d, ex.id, 'pre.prose'), 'a click on the chevron did not expand the box');
    await d.click(cv);
  });
  await claim('header: a click on the description selects the box without expanding it', async () => {
    const t = await d.visible(await d.centreBox() + ' .d');
    assert(t, 'no description on screen');
    await d.click(t);
    const s = await d.fn(id => ({side: document.querySelector('#side').classList.contains('open'),
      sel: document.querySelector(`.n[data-id="${CSS.escape(id)}"]`).classList.contains('sel'),
      prose: !!document.querySelector(`.n[data-id="${CSS.escape(id)}"] pre`)}), t.id);
    await d.ev(`select(null)`);
    assert(s.side && s.sel && !s.prose, `side panel ${s.side}, selected ${s.sel}, expanded ${s.prose}`);
  });
}
