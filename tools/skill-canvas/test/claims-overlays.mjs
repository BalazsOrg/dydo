// No two open overlays overlap, and the legend's text is never covered or clipped: on every tab at
// 1024×768, 1200×800 and 1366×768, in every combination of the legend, the statistics panel, the file
// panel and PageRank sizing, each state set by real input. With statistics open at 1024 the file
// panel is the narrowed one. The invariant runs ask the same after every step.
import {settled} from './invariant.mjs';

// What sits over the canvas: the top bar, the toggles, the legend and the two panels.
export const OVERLAYS = ['body > header', '#toggles', '#legend', '#stats', '#side'];
const SIZES = [[1024, 768], [1200, 800], [1366, 768]];
const STATES = ['legend', 'stats', 'side', 'rank'];
const TOGGLE = {legend: '#tLegend', stats: '#tStats', rank: '#tRank'};
// The first file Most referenced links to, as in the reviewer's reproduction.
const MOST_REFERENCED = '#stats p.note a[data-go]:first-of-type';

// Page-side: what breaks the rule, or [] when it holds. Each pair of overlays a reader sees (__seen)
// must meet in no more than a hairline, each must lie in the window, and the legend must hold its
// text: no line wider than it, any taller text scrolling inside it, and at the centre of each
// character in its scrolled view a hit test must find the legend itself, as proseClear does for prose.
export const overlaysClear = d => d.ev(`(() => {
  const at = b => Math.round(b.left) + '–' + Math.round(b.right) + ' × ' + Math.round(b.top) + '–' + Math.round(b.bottom);
  const open = ${JSON.stringify(OVERLAYS)}.map(s => [s, document.querySelector(s)]).filter(([, el]) => __seen(el))
    .map(([s, el]) => [s, el.getBoundingClientRect()]);
  const bad = [];
  open.forEach(([s, p], i) => {
    if(p.left < -.5 || p.top < -.5 || p.right > innerWidth + .5 || p.bottom > innerHeight + .5) bad.push(s + ' at ' + at(p) + ' leaves the window');
    open.slice(i + 1).forEach(([t, q]) => {
      if(Math.min(p.right, q.right) - Math.max(p.left, q.left) > .5 && Math.min(p.bottom, q.bottom) - Math.max(p.top, q.top) > .5)
        bad.push(s + ' at ' + at(p) + ' overlaps ' + t + ' at ' + at(q));
    });
  });
  const lg = document.querySelector('#legend');
  if(!__seen(lg)) return bad;
  if(lg.scrollWidth > lg.clientWidth + 1) bad.push('the legend’s text runs ' + lg.scrollWidth + 'px wide in a legend ' + lg.clientWidth + 'px wide');
  if(lg.scrollHeight > lg.clientHeight + 1 && !/auto|scroll/.test(getComputedStyle(lg).overflowY)) bad.push('the legend’s text is taller than the legend and does not scroll');
  const r = lg.getBoundingClientRect(), top = r.top + lg.clientTop, bottom = top + lg.clientHeight;
  const walk = document.createTreeWalker(lg, NodeFilter.SHOW_TEXT), hidden = [];
  let seen = 0;
  for(let text = walk.nextNode(); text; text = walk.nextNode()){
    for(let i = 0; i < text.length; i++){
      if(/\\s/.test(text.data[i])) continue;
      const range = document.createRange();
      range.setStart(text, i); range.setEnd(text, i + 1);
      const q = range.getBoundingClientRect(), x = q.left + q.width / 2, y = q.top + q.height / 2;
      if(y < top || y > bottom) continue;
      seen++;
      const hit = document.elementFromPoint(x, y);
      if(!hit || !lg.contains(hit)) hidden.push('“' + text.data[i] + '” at ' + Math.round(x) + ',' + Math.round(y) + ' under ' + (hit ? hit.closest(${JSON.stringify(OVERLAYS.join(', '))})?.id || hit.closest('header')?.tagName || hit.id || hit.tagName : 'the window’s edge'));
    }
  }
  if(!seen) bad.push('no character of the legend is in its view');
  if(hidden.length) bad.push(hidden.length + ' of ' + seen + ' legend characters are hidden: ' + hidden.slice(0, 3).join(', '));
  return bad;
})()`);

// Page-side: where a click lands on the link, scrolled into the panel's view, aimed near its start
// since a link may wrap; null when a reader does not see it on top there.
const linkPoint = d => d.fn(s => {
  const el = document.querySelector(s);
  el.scrollIntoView({block: 'nearest'});
  const r = el.getBoundingClientRect(), x = Math.round(r.left + Math.min(r.width / 2, 20)), y = Math.round(r.top + r.height / 2);
  const hit = document.elementFromPoint(x, y);
  return __seen(el) && hit && el.contains(hit) ? {x, y} : null;
}, MOST_REFERENCED);

// Sets one combination by real input and returns which overlays a reader then sees. The file panel
// opens from the first Most referenced link, the statistics panel opened for it if need be, and
// closes from its ✕.
async function set({d, assert, press, setToggle}, want){
  await setToggle(TOGGLE.rank, want.rank);
  const sideOpen = () => d.ev(`__seen(document.querySelector('#side'))`);
  if(want.side && !(await sideOpen())){
    await setToggle(TOGGLE.stats, true);
    const p = await linkPoint(d);
    assert(p, 'the first Most referenced link is not seen on top');
    await d.click(p);
  }
  if(!want.side && await sideOpen()) await press('#sclose');
  await setToggle(TOGGLE.stats, want.stats);
  await setToggle(TOGGLE.legend, want.legend);
  await settled(d);
  return d.fn(() => ({legend: __seen(document.querySelector('#legend')), stats: __seen(document.querySelector('#stats')),
    side: __seen(document.querySelector('#side')), rank: document.querySelector('#tRank').getAttribute('aria-pressed') === 'true'}));
}

const named = want => STATES.filter(s => want[s]).join('+') || 'none';

export async function overlayClaims(ctx, sizes = SIZES){
  const {claim, assert, d, open, resize, shot} = ctx;
  const keys = await d.ev('LIBS.map(l => l.key)');
  for(const [w, h] of sizes){
    await resize(w, h);
    for(const key of keys){
      await claim(`overlays ${w}×${h} [${key}]: in each of the ${2 ** STATES.length} combinations of legend, statistics, file panel and PageRank sizing, no two open overlays overlap and no legend text is hidden`, async () => {
        await open(key);
        // A library with no file to link to, as the fixture's empty one, never opens the file panel.
        const files = await d.ev(`cur.nodes.length > 0`);
        const bad = [];
        let runs = 0;
        for(let bits = 0; bits < 2 ** STATES.length; bits++){
          const want = Object.fromEntries(STATES.map((s, i) => [s, !!(bits & (1 << i))]));
          if(want.side && !files) continue;
          runs++;
          const got = await set(ctx, want);
          assert(STATES.every(s => got[s] === want[s]), `asked for ${named(want)}, got ${named(got)}`);
          for(const b of await overlaysClear(d)) bad.push(`${named(want)}: ${b}`);
          if(shot && w === 1024 && key === keys[0] && bits === 7) await shot('legend-with-file-panel-1024.png');
        }
        assert(!bad.length, `${bad.length} wrong: ${bad.slice(0, 2).join(' | ')}`);
        return `${runs} combinations${files ? '' : ', no file to open the file panel on'}`;
      });
    }
  }
  await resize();
}
