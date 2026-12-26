// Criterion 11: with statistics open, the file panel keeps its normal width, narrowing only so the
// canvas between the two panels stays CANVAS_MIN wide, and never under SIDE_MIN; so it narrows at
// 1024px and not at 1200px or 1366px.
import {settled} from './invariant.mjs';

const CANVAS_MIN = 240, SIDE_MIN = 300;

// At one window width: the file panel's width with statistics closed and open, and the canvas left
// between the panels. A file panel no reader sees has no width.
async function widths({d, fresh, setToggle, resize}, w){
  await resize(w, 768);
  await fresh();
  const at = await d.visible('#world .n .d');
  if(at) await d.click(at);
  const read = () => d.fn(() => {
    const el = document.querySelector('#side'), side = el.getBoundingClientRect(), stats = document.querySelector('#stats');
    return {side: __seen(el) ? side.width : 0, gap: side.left - (__seen(stats) ? stats.getBoundingClientRect().right : 0)};
  });
  const closed = await read();
  await setToggle('#tStats', true);
  await settled(d);
  const opened = await read();
  await setToggle('#tStats', false);
  return {normal: closed.side, side: opened.side, gap: opened.gap};
}

export async function widthClaims(ctx){
  const {claim, assert, resize} = ctx;
  await claim(`panels: with statistics open the file panel keeps its width unless the canvas between would fall under ${CANVAS_MIN}px; it narrows at 1024, not at 1200 or 1366`, async () => {
    const got = {};
    for(const w of [1024, 1200, 1366]) got[w] = await widths(ctx, w);
    await resize();
    const say = ([w, g]) => `${w}: ${Math.round(g.side)} of ${Math.round(g.normal)}px, ${Math.round(g.gap)}px between`;
    // Right of the statistics panel lie the canvas between and the file panel; the panel takes its
    // normal width, or what leaves CANVAS_MIN, but never under SIDE_MIN.
    const want = g => Math.min(g.normal, Math.max(SIDE_MIN, g.gap + g.side - CANVAS_MIN));
    const wrong = Object.entries(got).filter(([, g]) => g.normal < SIDE_MIN || Math.abs(g.side - want(g)) > .5);
    assert(!wrong.length, wrong.map(say).join('; '));
    assert(got[1024].side < got[1024].normal - .5, `at 1024 it does not narrow: ${say([1024, got[1024]])}`);
    assert(Math.abs(got[1200].side - got[1200].normal) < .5 && Math.abs(got[1366].side - got[1366].normal) < .5,
      `it narrows at 1200 or 1366: ${say([1200, got[1200]])}; ${say([1366, got[1366]])}`);
    return Object.entries(got).map(say).join('; ');
  });
}
