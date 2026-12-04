// Criteria 5 to 7: the three toggles, the statistics panel and PageRank sizing.

const STATS = ['chars', 'skills', 'resources', 'links', 'avg-in', 'avg-out', 'links-dist', 'in-hist', 'out-hist',
  'depth', 'unreachable', 'cycles', 'largest', 'top-pagerank'];

const centre = (d, selector) => d.fn(s => {
  const r = document.querySelector(s).getBoundingClientRect();
  return {x: r.left + r.width / 2, y: r.top + r.height / 2, left: r.left, top: r.top};
}, selector);
const shown = (d, selector) => d.fn(s => getComputedStyle(document.querySelector(s)).display !== 'none', selector);
const pressed = (d, selector) => d.fn(s => document.querySelector(s).getAttribute('aria-pressed'), selector);
const libKeys = d => d.ev(`LIBS.map(l => l.key)`);
const openTab = async (d, key) => d.click(await centre(d, `.tab[data-k="${key}"]`));

// Every box as drawn: rank, size, whether expanded, and the first pair of boxes that overlap.
const boxes = d => d.fn(() => {
  const bs = [...document.querySelectorAll('#world .n')].map(n => ({id: n.dataset.id, rank: +n.dataset.rank,
    x: n.offsetLeft, y: n.offsetTop, w: n.offsetWidth, h: n.offsetHeight, ex: n.classList.contains('ex')}));
  let overlap = null;
  for(let i = 0; i < bs.length && !overlap; i++) for(let j = i + 1; j < bs.length; j++){
    const a = bs[i], b = bs[j];
    if(a.x < b.x + b.w && b.x < a.x + a.w && a.y < b.y + b.h && b.y < a.y + a.h){ overlap = [a.id, b.id]; break; }
  }
  return {bs, overlap};
});

export async function toggleClaims({d, claim, assert, shot}){
  await claim('toggles: legend, statistics and PageRank sizing sit in the top left', async () => {
    const at = await Promise.all(['#tLegend', '#tStats', '#tRank'].map(s => centre(d, s)));
    assert(at.every(p => p.left < 420 && p.top < 110), `toggles at ${JSON.stringify(at.map(p => [p.left, p.top]))}`);
  });
  await claim('toggles: the legend collapses and comes back', async () => {
    const t = await centre(d, '#tLegend');
    assert(await shown(d, '#legend'), 'the legend starts hidden');
    await d.click(t);
    assert(!(await shown(d, '#legend')) && await pressed(d, '#tLegend') === 'false', 'the legend did not collapse');
    await shot('legend-collapsed.png');
    await d.click(t);
    assert(await shown(d, '#legend') && await pressed(d, '#tLegend') === 'true', 'the legend did not come back');
  });
  await claim('toggles: the statistics panel opens and closes', async () => {
    const t = await centre(d, '#tStats');
    assert(!(await shown(d, '#stats')), 'the panel starts open');
    await d.click(t);
    assert(await shown(d, '#stats') && await pressed(d, '#tStats') === 'true', 'the panel did not open');
  });
  for(const key of await libKeys(d)){
    await claim(`stats [${key}]: every measure is shown and the counts match the library`, async () => {
      await openTab(d, key);
      const s = await d.fn((key, keys) => {
        const L = JSON.parse(document.getElementById('data').textContent).find(l => l.key === key);
        const tile = k => document.querySelector(`#stats [data-stat="${k}"] b`)?.textContent;
        const bars = k => [...document.querySelectorAll(`#stats [data-stat="${k}"] svg title`)]
          .reduce((a, t) => a + parseInt(t.textContent, 10), 0);
        return {missing: keys.filter(k => !document.querySelector(`#stats [data-stat="${k}"]`)?.textContent.trim()),
          want: {chars: L.nodes.reduce((a, n) => a + [...n.text].length, 0).toLocaleString('en-US'),
            skills: String(L.nodes.filter(n => n.kind === 'skill').length),
            resources: String(L.nodes.filter(n => n.kind === 'resource').length),
            links: String(L.edges.length), avg: (L.edges.length / L.nodes.length).toFixed(2), files: L.nodes.length},
          got: {chars: tile('chars'), skills: tile('skills'), resources: tile('resources'), links: tile('links'),
            avgIn: tile('avg-in'), avgOut: tile('avg-out')},
          hist: ['links-dist', 'in-hist', 'out-hist'].map(bars)};
      }, key, STATS);
      assert(!s.missing.length, `missing or empty: ${s.missing.join(', ')}`);
      const {want: w, got: g} = s;
      assert(g.chars === w.chars && g.skills === w.skills && g.resources === w.resources && g.links === w.links &&
        g.avgIn === w.avg && g.avgOut === w.avg, `shown ${JSON.stringify(g)}, expected ${JSON.stringify(w)}`);
      assert(s.hist.every(h => h === w.files), `histograms count ${s.hist} files, the library has ${w.files}`);
      return `${w.chars} chars, ${w.skills} skills, ${w.resources} resources, ${w.links} links`;
    });
  }
  await openTab(d, 'dydo');
  await shot('stats-open.png');
  await claim('toggles: the statistics panel closes', async () => {
    await d.click(await centre(d, '#tStats'));
    assert(!(await shown(d, '#stats')), 'the panel did not close');
  });
}

export async function rankClaims({d, claim, assert, shot}){
  await claim('PageRank: ranks sum to 1 in every library', async () => {
    const sums = await d.ev(`LIBS.map(L => L.nodes.reduce((a, n) => a + n.rank, 0))`);
    assert(sums.every(s => Math.abs(s - 1) < 1e-9), `sums ${sums}`);
  });
  await claim('PageRank: matches a hand-checked graph', async () => {
    // A→B, A→C, B→C, C dangling, d = 0.85. Spreading C's rank evenly gives
    //   rA = .05 + .85·rC/3,  rB = .05 + .85·(rA/2 + rC/3),  rC = .05 + .85·(rA/2 + rB + rC/3),
    // whose solution is 800/4049, 1140/4049, 2109/4049. A 3-cycle and an edgeless graph are uniform.
    const [abc, cycle, none] = await d.ev(`[pagerank(3, [[0,1],[0,2],[1,2]]), pagerank(3, [[0,1],[1,2],[2,0]]), pagerank(4, [])]`);
    const near = (xs, ys) => xs.length === ys.length && xs.every((x, i) => Math.abs(x - ys[i]) < 1e-9);
    assert(near(abc, [800 / 4049, 1140 / 4049, 2109 / 4049]), `A→B,A→C,B→C gave ${abc}`);
    assert(near(cycle, [1 / 3, 1 / 3, 1 / 3]) && near(none, [.25, .25, .25, .25]), `cycle ${cycle}, edgeless ${none}`);
  });
  for(const key of await libKeys(d)){
    await claim(`PageRank sizing [${key}]: boxes grow with rank and never overlap`, async () => {
      await openTab(d, key);
      const before = await boxes(d);
      assert(!before.overlap, `boxes overlap before sizing: ${before.overlap}`);
      if(await pressed(d, '#tRank') !== 'true') await d.click(await centre(d, '#tRank'));
      const {bs, overlap} = await boxes(d);
      assert(!overlap, `boxes overlap with sizing on: ${overlap}`);
      const c = bs.filter(b => !b.ex).sort((a, b) => a.rank - b.rank);
      const drop = c.findIndex((b, i) => i && b.w < c[i - 1].w);
      assert(drop < 0, `${c[drop]?.id} ranks above ${c[drop - 1]?.id} but is narrower`);
      assert(c[c.length - 1].w > c[0].w, 'every box has the same size');
      if(key === 'dydo'){
        await d.ev(`(() => { view.k = .5; centerOn([...cur.nodes].sort((a, b) => b.rank - a.rank)[0].id); })()`);
        await shot('pagerank-on.png');
      }
      await d.click(await centre(d, '#tRank'));
      const off = await boxes(d);
      assert(!off.overlap && new Set(off.bs.filter(b => !b.ex).map(b => `${b.w}x${b.h}`)).size === 1,
        'turning sizing off did not restore uniform boxes');
      return `widths ${c[0].w}–${c[c.length - 1].w}px`;
    });
  }
}
