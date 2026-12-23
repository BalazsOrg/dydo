// The selected box stays in the free canvas, and no two open overlays overlap, after every user
// action, on every tab, at 1024×768 and 1366×768: a scripted run of every action that moves the
// layout, the view or the panels, in an order shuffled by a fixed seed, with both invariants asserted
// after each step. Every action is real input.
import {proseClear, selectionClear, settled} from './invariant.mjs';
import {overlaysClear} from './claims-overlays.mjs';

const SIZES = [[1024, 768], [1366, 768]];
// The other window size a resize step switches to and back from.
const OTHER = {1024: [1366, 700], 1366: [1024, 700]};
// Selecting a box, toggling it or another box from its header, by Enter or Space, moving the keyboard
// focus on with Tab, Expand all or Collapse all, a tab and back, each toggle, closing the file panel,
// a statistics or file panel link, such a link and then a toggle of the box it reached from its
// chevron or its title, Fit by button or key, a window resize, and the two header buttons that change
// no geometry.
const ACTIONS = ['select', 'header', 'otherHeader', 'key', 'tabKey', 'expandAll', 'tab', 'rank', 'stats', 'legend', 'close',
  'statsLink', 'sideLink', 'reachedToggle', 'fit', 'resize', 'arrows', 'theme'];
const ROUNDS = 3;

// A small seeded generator (mulberry32), so a failing run replays exactly.
function random(seed){
  return () => {
    seed = (seed + 0x6D2B79F5) | 0;
    let t = Math.imul(seed ^ (seed >>> 15), 1 | seed);
    t = (t + Math.imul(t ^ (t >>> 7), 61 | t)) ^ t;
    return ((t ^ (t >>> 14)) >>> 0) / 4294967296;
  };
}

function shuffled(xs, rnd){
  const a = [...xs];
  for(let i = a.length - 1; i > 0; i--){ const j = Math.floor(rnd() * (i + 1)); [a[i], a[j]] = [a[j], a[i]]; }
  return a;
}

// Input lands on whole pixels, so every target is hit-tested at the whole pixel it is clicked at. One
// drawn under 4px either way is no place to aim a click; when it is all there is, the target says
// where it lies on the canvas, {near: {x, y}}, for a wheel turn to zoom toward it.

// Page-side: the centre of the f-th element matching selector that a reader sees on top there, after
// scrolling it into its panel's view; else where the first one too small to aim at lies on the
// canvas; else null.
const target = (d, selector, f) => d.fn((s, f) => {
  const onCanvas = (x, y) => y > 48 && document.elementFromPoint(x, y)?.closest('#world');
  let near = null;
  const on = el => {
    if(el.closest('#stats, #srefs')) el.scrollIntoView({block: 'nearest'});
    const r = el.getBoundingClientRect(), x = Math.round(r.left + Math.min(r.width / 2, 20)), y = Math.round(r.top + r.height / 2);
    if(!__seen(el)) return null;
    if(r.width < 4 || r.height < 4){ if(!near && onCanvas(x, y)) near = {x, y}; return null; }
    const hit = document.elementFromPoint(x, y);
    return y > 48 && hit && el.contains(hit) ? {x, y, go: el.dataset.go} : null;
  };
  const all = [...document.querySelectorAll(s)];
  for(let k = 0; k < all.length; k++){ const p = on(all[(Math.floor(f * all.length) + k) % all.length]); if(p) return p; }
  return near && {near};
}, selector, f);

// Page-side: a point in the body of a box other than the selected one, below its header and off any
// prose, where a click lands on it: the f-th such box on screen; else where the f-th box too small to
// aim at lies on the canvas; else null.
const boxBody = (d, f) => d.fn(f => {
  const points = [], small = [];
  for(const box of document.querySelectorAll('#world .n:not(.sel)')){
    if(!__seen(box)) continue;
    const r = box.getBoundingClientRect(), hd = box.querySelector('.hd').getBoundingClientRect(), desc = box.querySelector('.d');
    const dr = desc && __seen(desc) ? desc.getBoundingClientRect() : null, span = dr ? dr.height : r.bottom - hd.bottom;
    const x = Math.round(dr ? dr.left + dr.width / 2 : r.left + r.width / 2), y = Math.round(dr ? dr.top + dr.height / 2 : (hd.bottom + r.bottom) / 2);
    const hit = y > 48 && y < innerHeight && x > 0 && x < innerWidth && document.elementFromPoint(x, y);
    if(!hit || !box.contains(hit)) continue;
    if(span < 4) small.push({x, y});
    else if(!hit.closest('.hd, pre.prose')) points.push({x, y});
  }
  if(points.length) return points[Math.floor(f * points.length)];
  return small.length ? {near: small[Math.floor(f * small.length)]} : null;
}, f);

// One run: a fresh page on the tab at the size, a box selected, then the shuffled actions.
async function run(ctx, key, [w, h], seed){
  const {d, open, resize, press} = ctx;
  const rnd = random(seed), keys = await d.ev('LIBS.map(l => l.key)');
  await resize(w, h);
  await open(key);
  let size = [w, h];
  const done = [], bad = [], covered = new Set();
  const check = async label => { await settled(d); for(const b of [...await selectionClear(d), ...await proseClear(d), ...await overlaysClear(d)]) bad.push({at: `#${done.length} ${label}`, b}); };
  const pressed = s => d.fn(s => document.querySelector(s).getAttribute('aria-pressed') === 'true', s);
  // Clicks what pick() finds. While it is too small to aim at, as after Expand all and Fit, it first
  // zooms in toward it as a reader would, with wheel turns. A zoom that still finds nothing to click
  // is undone by Fit, so the step after it starts from a view an action left.
  async function aimed(pick){
    for(let turn = 0; turn < 10; turn++){
      const p = await pick();
      if(p && !p.near){ await d.click(p); return p; }
      if(!p){
        if(turn) await press('#fit');
        return null;
      }
      const q = p.near;
      // The page handles the turn after the input returns; the next aim waits until the scale has
      // changed and held for three frames.
      let k = await d.ev('view.k'), moved = false;
      await d.zoomWheel(q.x, q.y, -600);
      for(let still = 0, wait = 0; (still < 3 || (!moved && wait < 10)) && wait < 60; wait++){
        await settled(d);
        const now = await d.ev('view.k');
        moved ||= now !== k;
        still = now === k ? still + 1 : 0;
        k = now;
      }
    }
    await press('#fit');
    return null;
  }
  // A panel's target is never too small, so it is there to click or not.
  const clickAt = (selector, f = rnd()) => aimed(() => target(d, selector, f));
  // A click on another box's body.
  const selectBox = () => { const f = rnd(); return aimed(() => boxBody(d, f)); };
  const someSelected = async () => (await d.ev('selected')) || selectBox();
  const focusSelected = () => d.ev(`document.querySelector('#world .n[data-id="' + CSS.escape(selected) + '"] .hd').focus()`);
  const steps = {
    select: selectBox,
    header: async () => (await someSelected()) && clickAt('#world .n.sel .hd .cv', 0),
    otherHeader: () => clickAt('#world .n:not(.sel) .hd .t'),
    key: async () => {
      if(!(await someSelected())) return null;
      await focusSelected();
      await d.key(rnd() < .5 ? 'Enter' : ' ');
      return true;
    },
    // The keyboard focus moves on from the selected box's header to the next box's, or back to the
    // one before from the last box; an expanded box's scrolling prose takes a Tab of its own first.
    tabKey: async () => {
      if(!(await someSelected())) return null;
      const from = await d.ev('selected'), last = await d.ev(`[...document.querySelectorAll('#world .n')].at(-1).classList.contains('sel')`);
      await focusSelected();
      for(let k = 0; k < 3 && (await d.ev('selected')) === from; k++) await d.key('Tab', last ? 8 : 0);
      return (await d.ev('selected')) !== from && (last ? 'Shift+Tab to the header before' : 'Tab to the next header');
    },
    arrows: () => press('#arrows'),
    theme: () => press('#theme'),
    expandAll: () => press('#expandAll'),
    rank: () => press('#tRank'),
    stats: () => press('#tStats'),
    legend: () => press('#tLegend'),
    close: async () => (await someSelected()) && clickAt('#sclose', 0),
    statsLink: async () => { if(!(await pressed('#tStats'))) await press('#tStats'); return clickAt('#stats a[data-go]'); },
    // A link in the file panel, from the selected file or, if it has none, the next one that has.
    sideLink: async () => {
      for(let tries = 0; tries < 8; tries++){
        if(await d.ev(`!!selected && !!document.querySelector('#srefs a[data-go]')`)) return clickAt('#srefs a[data-go]');
        await selectBox();
      }
      return null;
    },
    // A file reached from a statistics or file panel link, then expanded or collapsed from its chevron
    // or by a click on its header's title.
    reachedToggle: async () => {
      const how = rnd() < .5 ? 'statsLink' : 'sideLink', from = rnd() < .5 ? 'cv' : 't';
      if(!(await steps[how]())) return null;
      await check(`${how} before a toggle`);
      return (await clickAt(`#world .n.sel .hd .${from}`, 0)) && `${how}, then the box reached toggled by its ${from === 'cv' ? 'chevron' : 'title'}`;
    },
    fit: async () => rnd() < .5 ? press('#fit') : (await d.key('f'), 'f key'),
    resize: async () => { size = size[0] === w ? OTHER[w] : [w, h]; await resize(...size); return `resize to ${size.join('×')}`; },
    // Away to another tab, perhaps changing something there, and back.
    tab: async () => {
      const other = keys.filter(k => k !== key)[Math.floor(rnd() * (keys.length - 1))];
      await press(`.tab[data-k="${other}"]`);
      const there = ['rank', 'stats', 'legend', 'expandAll', 'resize', 'select'][Math.floor(rnd() * 6)];
      await steps[there]();
      await check(`tab to ${other}, ${there} there`);
      await press(`.tab[data-k="${key}"]`);
      return `tab to ${other} (${there} there) and back`;
    },
  };
  await selectBox();
  await check('select');
  for(let r = 0; r < ROUNDS; r++){
    for(const a of shuffled(ACTIONS, rnd)){
      const did = await steps[a]().catch(async e => {
        bad.push({at: `#${done.length + 1} ${a} after ${done.at(-1)}`, b: `threw ${e.message} on ${await d.ev('cur.key')}, ${await d.ev('selected')} selected`});
        return null;
      });
      if(did) covered.add(a);
      done.push(typeof did === 'string' ? did : a);
      await check(`${done.at(-1)}${done.length > 1 ? ` after ${done.at(-2)}` : ''}`);
    }
  }
  await resize(w, h);
  return {bad, steps: done.length, missed: ACTIONS.filter(a => !covered.has(a))};
}

export async function invariantClaims(ctx){
  const {claim, assert, d, resize} = ctx;
  const keys = await d.ev('LIBS.map(l => l.key)');
  for(const [w, h] of SIZES){
    for(const [i, key] of keys.entries()){
      await claim(`invariant ${w}×${h} [${key}]: after each of ${ROUNDS * ACTIONS.length} shuffled actions the selected box stays in the free canvas and no two open overlays overlap`, async () => {
        const {bad, steps, missed} = await run(ctx, key, [w, h], 1850 + 10 * i + w);
        assert(!bad.length, `${new Set(bad.map(x => x.at)).size} of ${steps} steps wrong:${bad.slice(0, 2).map(x => `${x.at}: ${x.b}`).join(' | ')}` +
          (bad.length > 2 ? ` | also ${bad.slice(2).map(x => x.at).join(', ')}` : ''));
        assert(!missed.length, `never performed: ${missed.join(', ')}`);
        return `${steps} steps, seed ${1850 + 10 * i + w}`;
      });
    }
  }
  await resize();
}
