// The skill canvas's acceptance check: the built page in headless Chrome, driven by real mouse and
// keyboard input, asserting drag release, text selection, the box header, the root context file,
// the layout tree, the three toggles, the statistics panel against an independent count, and PageRank sizing; then
// the fixture page's edge cases. Prints PASS/FAIL per claim, exits 1 on any failure.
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
import {layoutClaim} from './claims-layout.mjs';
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
  // A newly loaded page on the dydo tab, read at 1:1 around its most referenced file.
  async function fresh(){
    await load(pagePath, '#dydo');
    await d.ev(`(() => { const n = [...cur.nodes].sort((a, b) => b.inc.length - a.inc.length)[0]; view.k = 1; centerOn(n.id); })()`);
  }
  const centre = selector => d.fn(s => {
    const el = document.querySelector(s), r = el.getBoundingClientRect();
    return {x: r.left + r.width / 2, y: r.top + r.height / 2, left: r.left, top: r.top, seen: __seen(el)};
  }, selector);
  const openTab = async key => d.click(await centre(`.tab[data-k="${key}"]`));
  // Presses a toggle until it shows the wanted state.
  async function setToggle(selector, on){
    if(await d.fn(s => document.querySelector(s).getAttribute('aria-pressed'), selector) !== String(on)) await d.click(await centre(selector));
  }
  const shot = name => { const p = join(shotDir, name); console.log(`screenshot ${p}`); return d.screenshot(p); };
  const ctx = {d, claim, assert, shot, fresh, centre, openTab, setToggle, resize};
  await dragClaims(ctx);
  await selectionClaims(ctx);
  await headerClaims(ctx);
  await rootClaims(ctx);
  for(const key of await d.ev(`LIBS.map(l => l.key)`)) await layoutClaim(ctx, key);
  await fresh();
  await toggleClaims(ctx);
  await statsClaims(ctx);
  await rankClaims(ctx);
  await navigationClaims(ctx);
  await fixtureClaims({...ctx, load: () => load(fixturePath)});
  await claim('the pages throw no error', async () => assert(!d.errors.length, d.errors.join(' | ')));
} finally {
  close();
}
const failed = results.filter(r => !r).length;
console.log(`${results.length - failed} passed, ${failed} failed`);
process.exitCode = failed ? 1 : 0;
