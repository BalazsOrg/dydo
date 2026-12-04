// The skill canvas's acceptance check: the built page in headless Chrome, driven by real mouse
// input, asserting drag release, text selection, the box header, the three toggles, the
// statistics panel and PageRank sizing. Prints PASS/FAIL per claim, exits 1 on any failure.
//
//   node browser-check.mjs <page.html> <screenshot dir>
import {mkdirSync} from 'node:fs';
import {join, resolve} from 'node:path';
import {pathToFileURL} from 'node:url';
import {launch} from './cdp.mjs';
import {driver} from './driver.mjs';
import {dragClaims, selectionClaims, headerClaims} from './claims-input.mjs';
import {toggleClaims, rankClaims} from './claims-panels.mjs';

const [pagePath, shotDir] = process.argv.slice(2).map(p => resolve(p));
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
  await page.send('Emulation.setDeviceMetricsOverride', {width: W, height: H, deviceScaleFactor: 1, mobile: false});
  await page.send('Emulation.setEmulatedMedia', {features: [
    {name: 'prefers-reduced-motion', value: 'reduce'}, {name: 'prefers-color-scheme', value: 'light'}]});
  // A newly loaded page on the dydo tab, read at 1:1 around its most referenced file.
  let loads = 0;
  async function fresh(){
    const loaded = page.once('Page.loadEventFired');
    // A new query string makes each load a real navigation, never a same-document hash change.
    await page.send('Page.navigate', {url: `${pathToFileURL(pagePath).href}?load=${++loads}#dydo`});
    await loaded;
    await d.ev(`(() => { const L = LIBS.find(l => l.key === 'dydo'); const n = [...L.nodes].sort((a, b) => b.inc.length - a.inc.length)[0];
      view.k = 1; centerOn(n.id); })()`);
  }
  const shot = name => { const p = join(shotDir, name); console.log(`screenshot ${p}`); return d.screenshot(p); };
  const ctx = {d, claim, assert, shot, fresh};
  await dragClaims(ctx);
  await selectionClaims(ctx);
  await headerClaims(ctx);
  await fresh();
  await toggleClaims(ctx);
  await rankClaims(ctx);
  await claim('the page throws no error', async () => assert(!d.errors.length, d.errors.join(' | ')));
} finally {
  close();
}
const failed = results.filter(r => !r).length;
console.log(`${results.length - failed} passed, ${failed} failed`);
process.exitCode = failed ? 1 : 0;
