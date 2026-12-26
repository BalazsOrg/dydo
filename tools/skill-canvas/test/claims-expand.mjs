// A file reached from the statistics panel and then expanded shows whole across the free canvas, no
// line of its prose under a panel: on every tab at 1024×768 and 1366×768, statistics open, each file
// that Most referenced, Largest files and Top files by PageRank link to, expanded from its chevron and
// again by a click on its header's title, and collapsed after each.
import {proseClear, selectionClear, settled} from './invariant.mjs';

const SIZES = [[1024, 768], [1366, 768]];
const LISTS = {'Most referenced': '#stats p.note a[data-go]:first-of-type', 'Largest files': '#stats [data-stat="largest"] a[data-go]',
  'Top files by PageRank': '#stats [data-stat="top-pagerank"] a[data-go]'};
const HOW = {chevron: '.cv', 'header title': '.t'};

// Page-side: where a click lands on the i-th element matching selector, after scrolling it into its
// panel's view, when a reader sees it on top there; {missing} past the last one.
const point = (d, selector, i = 0) => d.fn((s, i) => {
  const el = document.querySelectorAll(s)[i];
  if(!el) return {missing: true};
  if(el.closest('#stats')) el.scrollIntoView({block: 'nearest'});
  const r = el.getBoundingClientRect(), x = Math.round(r.left + Math.min(r.width / 2, 20)), y = Math.round(r.top + r.height / 2);
  const hit = document.elementFromPoint(x, y);
  return __seen(el) && hit && el.contains(hit) ? {x, y, id: el.dataset.go} : null;
}, selector, i);

const expandedNow = d => d.ev(`document.querySelector('#world .n.sel')?.classList.contains('ex')`);

// Clicks a list's i-th link and returns what to call the file it selected; null, after noting why, when
// it did not reach one collapsed. Past the last link there is nothing to note.
async function reach(d, {list, selector, i}, bad){
  const link = await point(d, selector, i);
  if(link?.missing) return null;
  if(!link){ bad.push(`${list} #${i + 1} is not seen on top`); return null; }
  await d.click(link);
  await settled(d);
  const at = `${list} #${i + 1} ${link.id.split('/').slice(-2).join('/')}`, selected = await d.ev('selected');
  if(selected !== link.id){ bad.push(`${at}: the link selected ${selected}`); return null; }
  if(await expandedNow(d)){ bad.push(`${at}: reached already expanded`); return null; }
  return at;
}

// One link's file reached, expanded from one control and collapsed from it again; false when a step
// failed, so the link's next control is not tried.
async function roundTrip(d, link, [how, part], tally){
  const at = await reach(d, link, tally.bad);
  if(!at) return false;
  const fail = what => { tally.bad.push(`${at}: ${what}`); return false; };
  const note = (when, xs) => xs.forEach(x => tally.bad.push(`${at}, ${when} by its ${how}: ${x}`));
  const control = await point(d, `#world .n.sel .hd ${part}`);
  if(!control || control.missing) return fail(`its ${how} is not seen on top`);
  await d.click(control);
  await settled(d);
  if(!(await expandedNow(d))) return fail(`the ${how} did not expand it`);
  tally.runs++;
  note('expanded', [...await selectionClear(d), ...await proseClear(d)]);
  if(link.shot && how === 'chevron') await link.shot();
  // Collapsed again from the same control, so the next link reaches a collapsed box.
  const back = await point(d, `#world .n.sel .hd ${part}`);
  if(back && !back.missing) await d.click(back);
  await settled(d);
  note('collapsed', await selectionClear(d));
  return !(await expandedNow(d)) || fail(`the ${how} did not collapse it`);
}

// Every list's links on one tab: what breaks the invariant or hides prose, and how many expansions ran.
async function sequence({d, open, press}, key, shot){
  await open(key);
  await press('#tStats');
  const tally = {bad: [], runs: 0};
  for(const [list, selector] of Object.entries(LISTS)){
    for(let i = 0; ; i++){
      const link = {list, selector, i, shot: !i && list === 'Most referenced' && shot};
      for(const control of Object.entries(HOW)) if(!await roundTrip(d, link, control, tally)) break;
      if((await point(d, selector, i + 1))?.missing) break;
    }
  }
  return tally;
}

export async function expandClaims(ctx){
  const {claim, assert, d, resize, shot} = ctx;
  const keys = await d.ev('LIBS.map(l => l.key)');
  for(const [w, h] of SIZES){
    await resize(w, h);
    for(const key of keys){
      await claim(`expand ${w}×${h} [${key}]: with statistics open, each file a Most referenced, Largest files or PageRank link reaches, expanded from its chevron or its header, shows whole across the free canvas with no prose under a panel`, async () => {
        const {bad, runs} = await sequence(ctx, key, w === 1024 && key === keys[0] && (() => shot('expand-from-stats-1024.png')));
        assert(runs >= 6, `only ${runs} expansions ran`);
        assert(!bad.length, `${bad.length} wrong: ${bad.slice(0, 2).join(' | ')}`);
        return `${runs} expansions`;
      });
    }
  }
  await resize();
}
