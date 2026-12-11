// Criteria 5 and 7: the three toggles, and PageRank sizing of collapsed and expanded boxes alike.

const shown = (d, selector) => d.fn(s => __seen(document.querySelector(s)), selector);
const pressed = (d, selector) => d.fn(s => document.querySelector(s).getAttribute('aria-pressed'), selector);

// Every box as drawn: rank, size, whether expanded, the first pair of boxes that overlap, and the
// boxes no reader sees (__seen) wherever the view puts them.
export const boxes = d => d.fn(() => {
  const all = [...document.querySelectorAll('#world .n')], unseen = all.filter(n => !__seen(n)).map(n => n.dataset.id);
  const bs = all.map(n => ({id: n.dataset.id, rank: +n.dataset.rank,
    x: n.offsetLeft, y: n.offsetTop, w: n.offsetWidth, h: n.offsetHeight, ex: n.classList.contains('ex')}));
  let overlap = null;
  for(let i = 0; i < bs.length && !overlap; i++) for(let j = i + 1; j < bs.length; j++){
    const a = bs[i], b = bs[j];
    if(a.x < b.x + b.w && b.x < a.x + a.w && a.y < b.y + b.h && b.y < a.y + a.h){ overlap = [a.id, b.id]; break; }
  }
  return {bs, overlap, unseen};
});

// Every box is seen and none overlaps another.
export function drawn({overlap, unseen}, assert, when){
  assert(!unseen.length, `${when}: ${unseen.length} boxes are not seen, e.g. ${unseen[0]}`);
  assert(!overlap, `${when}: boxes overlap: ${overlap}`);
}

// Within each kind of box, collapsed or expanded, a higher rank never draws narrower or shorter,
// and the sizes are not all one; every box is seen and none overlaps.
function rankSized(b, assert, when){
  drawn(b, assert, when);
  const {bs} = b;
  const spans = [];
  for(const ex of [false, true]){
    const c = bs.filter(b => b.ex === ex).sort((a, b) => a.rank - b.rank);
    if(c.length < 2) continue;
    const drop = c.findIndex((b, i) => i && (b.w < c[i - 1].w || b.h < c[i - 1].h));
    assert(drop < 0, `${when}: ${c[drop]?.id} ranks above ${c[drop - 1]?.id} but is drawn smaller`);
    assert(c[c.length - 1].w > c[0].w, `${when}: every ${ex ? 'expanded' : 'collapsed'} box has the same width`);
    spans.push(`${ex ? 'expanded' : 'collapsed'} ${c[0].w}–${c[c.length - 1].w}px`);
  }
  return spans.join(', ');
}

export async function toggleClaims({d, claim, assert, shot, centre}){
  await claim('toggles: legend, statistics and PageRank sizing sit in the top left', async () => {
    const at = await Promise.all(['#tLegend', '#tStats', '#tRank'].map(s => centre(s)));
    assert(at.every(p => p.seen && p.left < 420 && p.top < 110), `toggles at ${JSON.stringify(at.map(p => [p.left, p.top, p.seen]))}`);
  });
  await claim('toggles: the legend collapses and comes back', async () => {
    const t = await centre('#tLegend');
    assert(await shown(d, '#legend'), 'the legend starts hidden');
    await d.click(t);
    assert(!(await shown(d, '#legend')) && await pressed(d, '#tLegend') === 'false', 'the legend did not collapse');
    await shot('legend-collapsed.png');
    await d.click(t);
    assert(await shown(d, '#legend') && await pressed(d, '#tLegend') === 'true', 'the legend did not come back');
  });
  await claim('toggles: the statistics panel opens and closes', async () => {
    const t = await centre('#tStats');
    assert(!(await shown(d, '#stats')), 'the panel starts open');
    await d.click(t);
    assert(await shown(d, '#stats') && await pressed(d, '#tStats') === 'true', 'the panel did not open');
    await shot('stats-open.png');
    await d.click(t);
    assert(!(await shown(d, '#stats')) && await pressed(d, '#tStats') === 'false', 'the panel did not close');
  });
}

export async function rankClaims({d, claim, assert, shot, press, openTab, setToggle}){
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
  for(const key of await d.ev(`LIBS.map(l => l.key)`)){
    await claim(`PageRank sizing [${key}]: boxes grow with rank, collapsed, some expanded and all expanded, and never overlap`, async () => {
      await openTab(key);
      drawn(await boxes(d), assert, 'before sizing');
      await setToggle('#tRank', true);
      const collapsed = rankSized(await boxes(d), assert, 'sizing on');
      if(key === 'dydo'){
        await d.show(await d.ev(`[...cur.nodes].sort((a, b) => b.rank - a.rank)[0].id`), .5);
        await shot('pagerank-on.png');
      }
      // The three highest and three lowest ranked files, expanded from their headers.
      const ids = await d.ev(`(() => { const r = [...cur.nodes].sort((a, b) => b.rank - a.rank); return [...r.slice(0, 3), ...r.slice(-3)].map(n => n.id); })()`);
      for(const id of ids){
        await d.show(id, .5);
        const t = await d.visible(`.n[data-id="${id}"] .hd .t`);
        assert(t, `${id}'s header is not seen on top`);
        await d.click(t);
      }
      const some = await boxes(d);
      assert(some.bs.filter(b => b.ex).length === ids.length, `expanded ${some.bs.filter(b => b.ex).length} of ${ids.length} boxes`);
      rankSized(some, assert, 'six boxes expanded');
      await press('#expandAll');
      const all = await boxes(d);
      assert(all.bs.every(b => b.ex), 'Expand all left boxes collapsed');
      const expanded = rankSized(all, assert, 'all expanded');
      await press('#expandAll');
      await setToggle('#tRank', false);
      const off = await boxes(d);
      drawn(off, assert, 'sizing off');
      assert(new Set(off.bs.map(b => `${b.w}x${b.h}`)).size === 1, 'turning sizing off did not restore uniform boxes');
      return `${collapsed}; ${expanded}`;
    });
  }
}
