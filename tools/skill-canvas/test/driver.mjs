// What the check does to the page: real mouse input through Input.dispatchMouseEvent, reads of
// page state through Runtime.evaluate, and screenshots.
import {writeFileSync} from 'node:fs';

export function driver(page){
  const errors = [];
  page.on('Runtime.exceptionThrown', p => errors.push(p.exceptionDetails.exception?.description || p.exceptionDetails.text));

  async function ev(expression){
    const r = await page.send('Runtime.evaluate', {expression, returnByValue: true, awaitPromise: true});
    if(r.exceptionDetails) throw new Error(r.exceptionDetails.exception?.description || r.exceptionDetails.text);
    return r.result.value;
  }
  const fn = (f, ...args) => ev(`(${f})(...${JSON.stringify(args)})`);

  const mouse = (type, x, y, extra) => page.send('Input.dispatchMouseEvent', {type, x, y, button: 'none', buttons: 0, ...extra});
  const LEFT = {button: 'left', clickCount: 1};
  const press = (x, y) => mouse('mousePressed', x, y, {...LEFT, buttons: 1});
  const release = (x, y) => mouse('mouseReleased', x, y, {...LEFT, buttons: 0});
  const hover = (x, y) => mouse('mouseMoved', x, y);
  async function moveHeld(from, to, steps = 8){
    for(let i = 1; i <= steps; i++){
      await mouse('mouseMoved', from.x + (to.x - from.x) * i / steps, from.y + (to.y - from.y) * i / steps, {button: 'left', buttons: 1});
    }
  }
  async function drag(from, to, releaseAt = to){
    await hover(from.x, from.y);
    await press(from.x, from.y);
    await moveHeld(from, to);
    if(releaseAt !== to) await moveHeld(to, releaseAt);
    await release(releaseAt.x, releaseAt.y);
  }
  async function click(p){ await hover(p.x, p.y); await press(p.x, p.y); await release(p.x, p.y); }
  // A wheel turn at x, y with Ctrl held (modifier 2), which zooms the canvas even over scrolling prose.
  const zoomWheel = (x, y, deltaY) => page.send('Input.dispatchMouseEvent', {type: 'mouseWheel', x, y, deltaX: 0, deltaY, modifiers: 2});
  async function dblclick(p){
    await hover(p.x, p.y);
    for(const clickCount of [1, 2]){
      await mouse('mousePressed', p.x, p.y, {button: 'left', buttons: 1, clickCount});
      await mouse('mouseReleased', p.x, p.y, {button: 'left', buttons: 0, clickCount});
    }
  }

  const KEYS = {Enter: {code: 'Enter', windowsVirtualKeyCode: 13, text: '\r'}, ' ': {code: 'Space', windowsVirtualKeyCode: 32, text: ' '},
    Tab: {code: 'Tab', windowsVirtualKeyCode: 9}, f: {code: 'KeyF', windowsVirtualKeyCode: 70, text: 'f'}};
  // modifiers as CDP counts them: 8 holds Shift.
  async function key(k, modifiers = 0){
    await page.send('Input.dispatchKeyEvent', {type: 'keyDown', key: k, modifiers, ...KEYS[k]});
    await page.send('Input.dispatchKeyEvent', {type: 'keyUp', key: k, modifiers, code: KEYS[k].code, windowsVirtualKeyCode: KEYS[k].windowsVirtualKeyCode});
  }

  // Page-side probes. They run in the page, so they may only use what a page defines.
  const transform = () => ev(`document.querySelector('#world').style.transform`);
  const selection = () => ev(`getSelection().toString()`);
  // The pan's state as the page holds it: the grabbing cursor, a live gesture, the pointer capture.
  const dragState = () => ev(`(() => { const vp = document.querySelector('#vp');
    return {drag: vp.classList.contains('drag'), gesture: gesture !== null, capture: vp.hasPointerCapture(1)}; })()`);
  // The library data exactly as embedded in the page, before any of the page's code touched it.
  const data = () => ev(`JSON.parse(document.getElementById('data').textContent)`);

  // A point of bare canvas: the topmost element there is the canvas itself, not a box or a panel.
  const emptyPoint = () => fn(() => {
    const vp = document.querySelector('#vp');
    for(let y = 200; y < 900; y += 13) for(let x = 520; x < 1000; x += 17){
      const el = document.elementFromPoint(x, y);
      if(el && (el === vp || el.id === 'world' || el.closest('svg#edges'))) return {x, y};
    }
    return null;
  });

  // Centre of the first element matching selector that a reader can see (__seen) and that is
  // actually on top where it is drawn.
  const visible = (selector, within) => fn((selector, within) => {
    for(const el of document.querySelectorAll(selector)){
      const r = el.getBoundingClientRect(), x = r.left + Math.min(r.width / 2, 40), y = r.top + Math.min(r.height / 2, 12);
      if((within && !el.closest(within)) || !__seen(el)) continue;
      if(x < 0 || x > innerWidth || y < 50 || y > innerHeight) continue;
      const hit = document.elementFromPoint(x, y);
      if(hit && el.contains(hit)) return {x, y, id: el.closest('.n')?.dataset.id, left: r.left, top: r.top, w: r.width, h: r.height};
    }
    return null;
  }, selector, within || null);

  // Draws box id with its middle at the canvas's, at scale k (default: as it is), by setting the
  // view directly: where a claim needs a box to start, not something the page does.
  const show = (id, k = null) => fn((id, k) => {
    const n = cur.byId[id], c = document.querySelector('#vp').getBoundingClientRect();
    if(k) view.k = k;
    view.x = c.width / 2 - (n.x + n.w / 2) * view.k;
    view.y = c.height / 2 - (n.y + n.h / 2) * view.k;
    applyView();
  }, id, k);

  // Brings the most referenced collapsed box with a description to the middle of the screen at 1:1
  // and returns a selector for it.
  async function centreBox(){
    const id = await fn(() => [...document.querySelectorAll('#world .n:not(.ex)')].filter(n => n.querySelector('.d'))
      .map(n => cur.byId[n.dataset.id]).sort((a, b) => b.inc.length - a.inc.length)[0].id);
    await show(id, 1);
    return `.n[data-id="${id.replace(/["\\]/g, '\\$&')}"]`;
  }

  async function screenshot(path){
    const {data} = await page.send('Page.captureScreenshot', {format: 'png'});
    writeFileSync(path, Buffer.from(data, 'base64'));
  }

  return {ev, fn, press, release, hover, moveHeld, drag, click, zoomWheel, dblclick, key, transform, selection, dragState, data,
    emptyPoint, visible, show, centreBox, screenshot, errors};
}
