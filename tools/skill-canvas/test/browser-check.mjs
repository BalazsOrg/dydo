// The skill canvas's acceptance check: the built page in headless Chrome, driven by real mouse and
// keyboard input, asserting drag release, text selection, the box header, the root context file,
// the layout tree, the three toggles, the statistics panel against an independent count, PageRank sizing, and
// overlays that never overlap; then the fixture page's edge cases. Prints PASS/FAIL per claim, exits 1 on any failure.
//
//   node browser-check.mjs <page.html> <fixture.html> <screenshot dir>
import {mkdirSync} from 'node:fs';
import {join, resolve} from 'node:path';
import {pathToFileURL} from 'node:url';
import {launch} from './cdp.mjs';
import {driver} from './driver.mjs';
import {dragClaims} from './claims-drag.mjs';
import {selectionClaims} from './claims-select.mjs';
import {headerClaims} from './claims-header.mjs';
import {toggleClaims, rankClaims} from './claims-panels.mjs';
import {statsClaims} from './claims-stats.mjs';
import {fixtureClaims} from './claims-fixture.mjs';
import {rootClaims} from './claims-root.mjs';
import {navigationClaims} from './claims-navigate.mjs';
import {expandClaims} from './claims-expand.mjs';
import {invariantClaims} from './claims-invariant.mjs';
import {widthClaims} from './claims-width.mjs';
import {layoutClaim} from './claims-layout.mjs';
import {overlayClaims} from './claims-overlays.mjs';
import {installSeen} from './visible.mjs';

const [pagePath, fixturePath, shotDir] = process.argv.slice(2).map(p => resolve(p));
mkdirSync(shotDir, {recursive: true});
const W = 1600, H = 1000;
const results = [];

function assert(cond, msg){ if(!cond) throw new Error(msg); }

async function claim(name, f){
  try {
    const detail = await f();
    results.push(true);
    console.log(`PASS ${name}${detail ? ` (${detail})` : ''}`);
  } catch(e){
    results.push(false);
    console.log(`FAIL ${name}: ${String(e.message).split('\n')[0]}`);
  }
}

const {page, close} = await launch({chrome: process.env.CHROME || '/usr/bin/google-chrome', width: W, height: H});
try {
  const d = driver(page);
  await page.send('Page.enable');
  await page.send('Runtime.enable');
  await installSeen(page);
  // The window's size; every claim but the navigation claims runs at W × H.
  const resize = (width = W, height = H) => page.send('Emulation.setDeviceMetricsOverride', {width, height, deviceScaleFactor: 1, mobile: false});
  await resize();
  await page.send('Emulation.setEmulatedMedia', {features: [
    {name: 'prefers-reduced-motion', value: 'reduce'}, {name: 'prefers-color-scheme', value: 'light'}]});
  let loads = 0;
  async function load(path, hash = ''){
    const loaded = page.once('Page.loadEventFired');
    // A new query string makes each load a real navigation, never a same-document hash change.
    await page.send('Page.navigate', {url: `${pathToFileURL(path).href}?load=${++loads}${hash}`});
    await loaded;
  }
  // A newly loaded page on a tab.
  const open = key => load(pagePath, `#${key}`);
  // A newly loaded page on the dydo tab, read at 1:1 around its most referenced file.
  async function fresh(){
    await open('dydo');
    await d.show(await d.ev(`[...cur.nodes].sort((a, b) => b.inc.length - a.inc.length)[0].id`), 1);
  }
  const centre = selector => d.fn(s => {
    const el = document.querySelector(s), r = el.getBoundingClientRect();
    return {x: r.left + r.width / 2, y: r.top + r.height / 2, left: r.left, top: r.top, seen: __seen(el)};
  }, selector);
  // Clicks an element with real input at its centre, which must show it (__seen) on top.
  async function press(selector){
    const p = await d.fn(s => {
      const el = document.querySelector(s), r = el?.getBoundingClientRect();
      if(!__seen(el)) return null;
      const x = r.left + r.width / 2, y = r.top + r.height / 2, hit = document.elementFromPoint(x, y);
      return hit && el.contains(hit) ? {x, y} : null;
    }, selector);
    assert(p, `${selector} is not seen on top, so it cannot be pressed`);
    await d.click(p);
    return true;
  }
  const openTab = key => press(`.tab[data-k="${key}"]`);
  // Presses a toggle until it shows the wanted state.
  async function setToggle(selector, on){
    if(await d.fn(s => document.querySelector(s).getAttribute('aria-pressed'), selector) !== String(on)) await press(selector);
  }
  const shot = name => { const p = join(shotDir, name); console.log(`screenshot ${p}`); return d.screenshot(p); };
  const ctx = {d, claim, assert, shot, open, fresh, centre, press, openTab, setToggle, resize};
  // A group whose own setup fails, outside any claim, fails as a claim of its own; the rest still run.
  const group = (name, f) => f().catch(async e => { await resize(); await claim(`${name} could run`, () => { throw e; }); });
  await group('drag claims', () => dragClaims(ctx));
  await group('selection claims', () => selectionClaims(ctx));
  await group('header claims', () => headerClaims(ctx));
  await group('root claims', () => rootClaims(ctx));
  for(const key of await d.ev(`LIBS.map(l => l.key)`)) await group(`layout [${key}]`, () => layoutClaim(ctx, key));
  await group('toggle claims', async () => { await fresh(); await toggleClaims(ctx); });
  await group('stats claims', async () => { await fresh(); await statsClaims(ctx); });
  await group('PageRank claims', async () => { await fresh(); await rankClaims(ctx); });
  await group('navigation claims', () => navigationClaims(ctx));
  await group('expand claims', () => expandClaims(ctx));
  await group('panel width claims', () => widthClaims(ctx));
  await group('overlay claims', () => overlayClaims(ctx));
  await group('invariant claims', () => invariantClaims(ctx));
  await group('fixture claims', () => fixtureClaims({...ctx, load: () => load(fixturePath)}));
  // The fixture's libraries too, whose hostile names and empty library reach the legend.
  await group('fixture overlay claims', async () => {
    await load(fixturePath);
    await overlayClaims({...ctx, shot: null, open: key => load(fixturePath, `#${key}`)}, [[1024, 768]]);
  });
  await claim('the pages throw no error', async () => assert(!d.errors.length, d.errors.join(' | ')));
} finally {
  close();
}
const failed = results.filter(r => !r).length;
console.log(`${results.length - failed} passed, ${failed} failed`);
process.exitCode = failed ? 1 : 0;
