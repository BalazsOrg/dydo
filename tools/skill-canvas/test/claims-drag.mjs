// Criterion 3, the pan: it always lets go. Every claim starts on a freshly loaded page, so none
// inherits another's selection or pan. A pan must move the view, select nothing, and be over the
// moment it ends, before any further move: no grabbing cursor, no live gesture, no pointer capture.
// Afterwards a plain move leaves the view alone.

export const shift = (p, dx, dy) => ({x: p.x + dx, y: p.y + dy});

export async function dragClaims({d, claim, assert, fresh}){
  const over = async when => {
    const s = await d.dragState();
    assert(!s.drag && !s.gesture && !s.capture, `${when}, the pan is still on: ${JSON.stringify(s)}`);
  };
  async function pan(start, gesture){
    await fresh();
    const p = await start();
    assert(p, 'no point to start the pan from');
    const t0 = await d.transform();
    await gesture(p);
    await over('right after the release');
    const t1 = await d.transform();
    const selected = await d.selection();
    await d.hover(p.x - 120, p.y + 70);
    assert(await d.transform() === t1, 'the view kept following the pointer, no button held, after the pan ended');
    assert(selected === '', `the pan selected "${selected.slice(0, 50).replace(/\s+/g, ' ')}"`);
    assert(t1 !== t0, 'the drag did not pan the view');
  }
  const bare = () => d.emptyPoint();
  const title = async () => d.visible(await d.centreBox() + ' .hd .t');
  // A press and a held move that pans with the pointer captured, then something that must end the
  // pan: it is over at once, and later moves, button held or not, leave the view where it was. A
  // capture released from script is reported lost only at the next pointer event, so that one
  // interruption is judged after the moves.
  const interrupted = (interrupt, {held = true, atOnce = true} = {}) => async q => {
    await d.hover(q.x, q.y);
    await d.press(q.x, q.y);
    await d.moveHeld(q, shift(q, 90, 50));
    const during = await d.dragState();
    assert(during.drag && during.gesture && during.capture, `the pan never took hold: ${JSON.stringify(during)}`);
    await interrupt(q);
    if(atOnce) await over('right after the interruption');
    const ended = await d.transform();
    if(held) await d.moveHeld(shift(q, 90, 50), shift(q, 260, 160));
    else await d.hover(q.x + 260, q.y + 160);
    const after = await d.transform();
    await over('after the moves that followed the interruption');
    await d.release(q.x + 260, q.y + 160);
    assert(after === ended, 'the view kept panning after the pan should have ended');
  };
  await claim('pan: release on the canvas ends the pan', () => pan(bare, q => d.drag(q, shift(q, 160, 90))));
  await claim('pan: release over the toolbar, off the canvas, ends the pan', () =>
    pan(bare, q => d.drag(q, shift(q, 120, 40), {x: 800, y: 20})));
  // CDP delivers this release at negative page coordinates; it cannot model the operating
  // system's window edge, which pointer capture covers and the lost-capture claim proves.
  await claim('pan: a release reported past the viewport edge ends the pan', () =>
    pan(bare, q => d.drag(q, shift(q, 120, 40), {x: -60, y: -60})));
  // Chrome drops the capture itself when a move arrives with no button held.
  await claim('pan: a real move with no button held ends the pan', () =>
    pan(bare, interrupted(q => d.hover(q.x + 200, q.y + 120), {held: false})));
  // A browser that keeps the capture after losing a release delivers just this event, and only the
  // page's own "no button held" check can end the pan; the event is dispatched so capture stays.
  await claim('pan: a pointer move reporting no button held ends a pan whose release never arrived', () => pan(bare,
    interrupted(q => d.ev(`document.querySelector('#vp').dispatchEvent(new PointerEvent('pointermove', {bubbles: true,
      pointerId: 1, pointerType: 'mouse', isPrimary: true, buttons: 0, clientX: ${q.x + 200}, clientY: ${q.y + 120}}))`))));
  // Chrome gives the mouse pointer id 1.
  await claim('pan: losing pointer capture ends the pan', () => pan(bare,
    interrupted(() => d.ev(`document.querySelector('#vp').releasePointerCapture(1)`), {atOnce: false})));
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
