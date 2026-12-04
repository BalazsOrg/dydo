// Navigation keeps its file in sight: at ordinary window sizes, a file reached from the statistics
// panel or the file panel is selected, drawn at a readable scale and kept in the free canvas, as is a
// file selected or focused on the canvas, or selected when a panel opens over it; Fit draws every box
// clear of the panels.
import {LEGIBLE, PANELS, proseClear, selectionClear, selectedScale} from './invariant.mjs';

const SIZES = [[1024, 768], [1366, 768]];
const READABLE = .6;

// Clicks each link the selector finds, one at a time, with real input, and gathers what breaks the
// invariant for the file each one selects, or draws it under the readable scale. before(i) runs ahead
// of the i-th click, for links that a click replaces.
async function follow(d, selector, before = async () => {}){
  const bad = [];
  let i = 0;
  for(;; i++){
    await before(i);
    const at = await d.fn((s, i) => {
      const a = document.querySelectorAll(s)[i];
      if(!a) return null;
      a.scrollIntoView({block: 'center'});
      const r = a.getBoundingClientRect(), x = r.left + Math.min(r.width / 2, 20), y = r.top + r.height / 2, hit = document.elementFromPoint(x, y);
      return {x, y, id: a.dataset.go, seen: __seen(a) && !!hit && a.contains(hit)};
    }, selector, i);
    if(!at) break;
    if(!at.seen){ bad.push(`the link to ${at.id} is not seen on top`); continue; }
    await d.click(at);
    const sel = await d.ev('selected');
    if(sel !== at.id){ bad.push(`the click on ${at.id} selected ${sel}`); continue; }
    bad.push(...await selectionClear(d, READABLE), ...await proseClear(d, READABLE));
    // Readable; or zoomed out just to fit across, its text no smaller than LEGIBLE; or, too wide even
    // then, its text at LEGIBLE.
    const {k, text, across} = await selectedScale(d), legible = text >= LEGIBLE - 1e-6 && (across || text <= LEGIBLE + 1e-6);
    if(k < READABLE - 1e-6 && !legible) bad.push(`${at.id} is drawn at scale ${k.toFixed(2)}, its text at ${text.toFixed(2)}`);
  }
  return {bad, n: i};
}

// Puts the most referenced box, collapsed, with its middle at fx, fy of the window, at 1:1; its id.
const placeHub = (d, fx, fy) => d.fn((fx, fy) => {
  const n = [...cur.nodes].filter(m => m.desc).sort((a, b) => b.inc.length - a.inc.length)[0];
  view = {k: 1, x: innerWidth * fx - (n.x + n.w / 2), y: innerHeight * fy - 48 - (n.y + n.h / 2)};
  applyView();
  return n.id;
}, fx, fy);

// The box id's description, where a click selects it.
const description = (d, id) => d.fn(id => {
  const r = document.querySelector(`#world .n[data-id="${CSS.escape(id)}"] .d`).getBoundingClientRect();
  return {x: r.left + r.width / 2, y: r.top + r.height / 2};
}, id);

// Each whole box that a seen panel covers, or that leaves the canvas.
const covered = d => d.fn(panels => {
  const c = document.querySelector('#vp').getBoundingClientRect(), bad = [];
  const open = panels.map(s => [s, document.querySelector(s)]).filter(([, el]) => __seen(el)).map(([s, el]) => [s, el.getBoundingClientRect()]);
  for(const box of document.querySelectorAll('#world .n')){
    const r = box.getBoundingClientRect();
    if(!__seen(box)) bad.push(`${box.dataset.id} is not seen`);
    else if(r.left < c.left || r.right > c.right || r.top < c.top || r.bottom > c.bottom) bad.push(`${box.dataset.id} leaves the canvas`);
    else for(const [s, p] of open) if(r.left < p.right && p.left < r.right && r.top < p.bottom && p.top < r.bottom) bad.push(`${s} covers ${box.dataset.id}`);
  }
  return bad;
}, PANELS);

// Selecting, focusing, opening a panel and Fit, on the canvas itself.
async function canvasClaims({d, claim, assert, fresh, setToggle, press}, w, h){
  await claim(`navigate ${w}×${h}: a box clicked where the file panel opens stays in the free canvas`, async () => {
    await fresh();
    const id = await placeHub(d, .8, .5);
    await d.click(await description(d, id));
    assert(await d.ev('selected') === id, 'the click selected nothing');
    const bad = await selectionClear(d);
    assert(!bad.length, bad[0]);
  });
  await claim(`navigate ${w}×${h}: a selected box the statistics panel opens over stays in the free canvas`, async () => {
    await fresh();
    const id = await placeHub(d, .2, .5);
    await d.click(await description(d, id));
    await setToggle('#tStats', true);
    const bad = await selectionClear(d);
    await setToggle('#tStats', false);
    assert(await d.ev('selected') === id && !bad.length, bad[0] || 'the click selected nothing');
  });
  await claim(`navigate ${w}×${h}: a box whose header takes the keyboard focus off the canvas is selected and brought into sight`, async () => {
    await fresh();
    const id = await placeHub(d, 1.6, .5);
    await d.fn(id => document.querySelector(`#world .n[data-id="${CSS.escape(id)}"] .hd`).focus(), id);
    const bad = await selectionClear(d);
    assert(await d.ev('selected') === id && !bad.length, bad[0] || 'the focus selected nothing');
  });
  await claim(`navigate ${w}×${h}: Fit draws every box clear of the open panels`, async () => {
    await fresh();
    await setToggle('#tStats', true);
    await d.click(await description(d, await placeHub(d, .5, .5)));
    await press('#fit');
    const bad = await covered(d);
    await setToggle('#tStats', false);
    assert(!bad.length, `${bad.length} boxes hidden: ${bad.slice(0, 2).join('; ')}`);
  });
}

export async function navigationClaims(ctx){
  const {d, claim, assert, shot, fresh, setToggle, resize} = ctx;
  for(const [w, h] of SIZES){
    await resize(w, h);
    await canvasClaims(ctx, w, h);
    await fresh();
    await setToggle('#tStats', true);
    await claim(`navigate ${w}×${h}: each file a statistics link selects is drawn readable in the free canvas`, async () => {
      const {bad, n} = await follow(d, '#stats a[data-go]');
      if(w === 1024) await shot('navigate-stats-1024.png');
      assert(n && !bad.length, `${bad.length} of ${n}: ${bad.slice(0, 3).join('; ')}`);
      return `${n} links`;
    });
    await claim(`navigate ${w}×${h}: each file a file panel link selects is drawn readable in the free canvas`, async () => {
      const hub = await d.ev(`[...cur.nodes].sort((a, b) => (b.inc.length + b.out.length) - (a.inc.length + a.out.length))[0].id`);
      const {bad, n} = await follow(d, '#srefs a[data-go]', () => d.fn(id => select(id, true), hub));
      assert(n && !bad.length, `${bad.length} of ${n}: ${bad.slice(0, 3).join('; ')}`);
      return `${n} links from ${hub}`;
    });
    await claim(`navigate ${w}×${h}: with PageRank sizing and every box expanded, the largest boxes reached stay in the free canvas`, async () => {
      await setToggle('#tRank', true);
      await ctx.press('#expandAll');
      const {bad, n} = await follow(d, '#stats [data-stat="top-pagerank"] a[data-go], #stats [data-stat="largest"] a[data-go]');
      await ctx.press('#expandAll');
      await setToggle('#tRank', false);
      assert(n && !bad.length, `${bad.length} of ${n}: ${bad.slice(0, 3).join('; ')}`);
      return `${n} links`;
    });
  }
  await resize();
}
