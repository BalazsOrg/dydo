// Navigation from a panel keeps its file in sight: at ordinary window sizes, a file reached from the
// statistics panel or the side panel is drawn whole on the canvas, clear of every open panel. So is a
// file selected or focused on the canvas, or selected when a panel opens over it, and Fit draws
// every box clear of the panels.

const SIZES = [[1024, 768], [1366, 768]];
const PANELS = ['#toggles', '#legend', '#stats', '#side'];

// What hides the box id: the canvas's edge, or any panel a reader can see; with legible, also a box
// drawn too small to read. Empty when it is in sight.
const hidden = (d, id, legible = true) => d.fn((id, panels, legible) => {
  const box = document.querySelector(`#world .n[data-id="${CSS.escape(id)}"]`);
  if(!__seen(box)) return [`${id} is not seen`];
  const r = box.getBoundingClientRect(), c = document.querySelector('#vp').getBoundingClientRect(), bad = [];
  const at = b => `${Math.round(b.left)}–${Math.round(b.right)} × ${Math.round(b.top)}–${Math.round(b.bottom)}`;
  if(r.left < c.left || r.right > c.right || r.top < c.top || r.bottom > c.bottom) bad.push(`it leaves the canvas ${at(c)}`);
  if(legible && r.width < 120) bad.push(`it is drawn ${Math.round(r.width)}px wide`);
  for(const s of panels){
    const p = document.querySelector(s);
    if(!__seen(p)) continue;
    const b = p.getBoundingClientRect();
    if(r.left < b.right && b.left < r.right && r.top < b.bottom && b.top < r.bottom) bad.push(`${s} at ${at(b)} covers it`);
  }
  return bad.length ? [`${id} at ${at(r)}: ${bad.join(', ')}`] : [];
}, id, PANELS, legible);

// Clicks each link the selector finds, one at a time, with real input, and gathers what hides the
// file each one selects. before(i) runs ahead of the i-th click, for links that a click replaces.
async function follow(d, selector, before = async () => {}){
  const bad = [];
  let i = 0;
  for(;; i++){
    await before(i);
    const at = await d.fn((s, i) => {
      const a = document.querySelectorAll(s)[i];
      if(!a) return null;
      a.scrollIntoView({block: 'center'});
      const r = a.getBoundingClientRect();
      return {x: r.left + Math.min(r.width / 2, 20), y: r.top + r.height / 2, id: a.dataset.go};
    }, selector, i);
    if(!at) break;
    await d.click(at);
    const sel = await d.ev('selected');
    if(sel !== at.id){ bad.push(`the click on ${at.id} selected ${sel}`); continue; }
    bad.push(...await hidden(d, at.id));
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

// Selecting, focusing, opening a panel and Fit, on the canvas itself.
async function canvasClaims({d, claim, assert, fresh, setToggle, centre}, w, h){
  await claim(`navigate ${w}×${h}: a box clicked where the file panel opens is drawn whole beside it`, async () => {
    await fresh();
    const id = await placeHub(d, .8, .5);
    await d.click(await description(d, id));
    assert(await d.ev('selected') === id, 'the click selected nothing');
    const bad = await hidden(d, id);
    assert(!bad.length, bad[0]);
  });
  await claim(`navigate ${w}×${h}: a selected box the statistics panel opens over is drawn whole beside it`, async () => {
    await fresh();
    const id = await placeHub(d, .2, .5);
    await d.fn(id => select(id), id);
    await setToggle('#tStats', true);
    const bad = await hidden(d, id);
    await setToggle('#tStats', false);
    assert(!bad.length, bad[0]);
  });
  await claim(`navigate ${w}×${h}: a box whose header takes the keyboard focus off the canvas is brought into sight`, async () => {
    await fresh();
    const id = await placeHub(d, 1.6, .5);
    await d.fn(id => document.querySelector(`#world .n[data-id="${CSS.escape(id)}"] .hd`).focus(), id);
    const bad = await hidden(d, id);
    assert(!bad.length, bad[0]);
  });
  await claim(`navigate ${w}×${h}: Fit draws every box clear of the open panels`, async () => {
    await fresh();
    await setToggle('#tStats', true);
    await d.fn(() => select([...cur.nodes].sort((a, b) => b.inc.length - a.inc.length)[0].id));
    await d.click(await centre('#fit'));
    const bad = [];
    for(const id of await d.ev('cur.nodes.map(n => n.id)')) bad.push(...await hidden(d, id, false));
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
    await claim(`navigate ${w}×${h}: each file a statistics link selects is drawn whole, clear of every panel`, async () => {
      const {bad, n} = await follow(d, '#stats a[data-go]');
      if(w === 1024) await shot('navigate-stats-1024.png');
      assert(n && !bad.length, `${bad.length} of ${n}: ${bad.slice(0, 3).join('; ')}`);
      return `${n} links`;
    });
    await claim(`navigate ${w}×${h}: each file a side panel link selects is drawn whole, clear of every panel`, async () => {
      const hub = await d.ev(`[...cur.nodes].sort((a, b) => (b.inc.length + b.out.length) - (a.inc.length + a.out.length))[0].id`);
      const {bad, n} = await follow(d, '#srefs a[data-go]', () => d.fn(id => { select(id); centerOn(id); }, hub));
      assert(n && !bad.length, `${bad.length} of ${n}: ${bad.slice(0, 3).join('; ')}`);
      return `${n} links from ${hub}`;
    });
    await claim(`navigate ${w}×${h}: with PageRank sizing and every box expanded, the largest boxes are still drawn whole when reached`, async () => {
      await setToggle('#tRank', true);
      await d.ev(`document.querySelector('#expandAll').click()`);
      const {bad, n} = await follow(d, '#stats [data-stat="top-pagerank"] a[data-go], #stats [data-stat="largest"] a[data-go]');
      await d.ev(`document.querySelector('#expandAll').click()`);
      await setToggle('#tRank', false);
      assert(n && !bad.length, `${bad.length} of ${n}: ${bad.slice(0, 3).join('; ')}`);
      return `${n} links`;
    });
  }
  await resize();
}
