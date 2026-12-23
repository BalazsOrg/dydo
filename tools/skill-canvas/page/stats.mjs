// The statistics panel: what the current library's reference graph says about it.

import {analyze} from './graph.mjs';
import {ui} from './layout.mjs';
import {$, esc, shortSha} from './render.mjs';

const fmt = x => Math.round(x).toLocaleString('en-US');

function histSvg(bins, what){
  const W = 352, H = 104, pad = 18, top = 14, n = bins.length, gap = 2;
  const max = Math.max(1, ...bins.map(b => b.count)), bw = (W - gap * (n - 1)) / n;
  const bars = bins.map((b, i) => {
    const h = b.count ? Math.max(2, (H - pad - top) * b.count / max) : 0, x = i * (bw + gap), y = H - pad - h;
    const tip = `${b.count} file${b.count === 1 ? '' : 's'} with ${b.label} ${what}`;
    return `<g><title>${esc(tip)}</title><rect class="hit" x="${x}" y="0" width="${bw}" height="${H}"/>` +
      (h ? `<path class="bar" d="${barPath(x, y, bw, h)}"/>` : '') +
      `<text x="${x + bw / 2}" y="${y - 3}" text-anchor="middle">${b.count || ''}</text>` +
      `<text x="${x + bw / 2}" y="${H - 4}" text-anchor="middle">${esc(b.label)}</text></g>`;
  }).join('');
  return `<svg class="hist" viewBox="0 0 ${W} ${H}" role="img" aria-label="Histogram of ${esc(what)}">` +
    `<line x1="0" x2="${W}" y1="${H - pad}" y2="${H - pad}"/>${bars}</svg>`;
}

// A bar with 4px rounded data end, square on the baseline.
function barPath(x, y, w, h){
  const r = Math.min(4, w / 2, h);
  return `M${x},${y + h}V${y + r}Q${x},${y} ${x + r},${y}H${x + w - r}Q${x + w},${y} ${x + w},${y + r}V${y + h}Z`;
}

const go = n => `<a data-go="${esc(n.id)}">${esc(n.title)}</a>`;
const list = (xs, val, tag = 'ol') => `<${tag}>${xs.map(x => `<li><span class="num">${val(x)}</span>${go(x.n || x)}</li>`).join('')}</${tag}>`;
const tile = (key, value, label) => `<div class="tile" data-stat="${key}"><b>${value}</b><span>${label}</span></div>`;
const section = (key, title, body) => `<section data-stat="${key}"><h3>${title}</h3>${body}</section>`;
const pct = x => (100 * x).toFixed(1) + '%';

// Files of a kind other than skill or resource get their own tiles, never folded into the total.
const otherKinds = s => (s.agents ? tile('agents', s.agents, 'agent definitions') +
  tile('agent-chars', fmt(s.charsByKind.agent), 'characters in agent definitions') : '') +
  (s.roots ? tile('roots', s.roots, 'root context files') +
    tile('root-chars', fmt(s.charsByKind.root), 'characters in root context') : '');

function statsHtml(L){
  const s = analyze(L);
  const most = s.files ? ` Most referenced: ${go(s.maxIn)} (${s.maxIn.inc.length} in). ` +
    `Most referencing: ${go(s.maxOut)} (${s.maxOut.out.length} out).` : '';
  return [
    `<p class="title"><b>${esc(L.label)}</b> <span class="note">${esc(L.repo)} @ ${esc(shortSha(L.sha, 12))}</span></p>`,
    `<div class="tiles">${tile('chars', fmt(s.chars), 'characters in skills and resources')}${tile('skills', s.skills, 'skills')}` +
      `${tile('resources', s.resources, 'resources')}${tile('links', s.links, 'links')}` +
      `${tile('avg-in', s.meanLinks.toFixed(2), 'avg links in / file')}${tile('avg-out', s.meanLinks.toFixed(2), 'avg links out / file')}` +
      `${otherKinds(s)}</div>`,
    `<p class="note">${fmt(s.charsByKind.skill)} characters in skills · ${fmt(s.charsByKind.resource)} in resources. ` +
      `Every link has one end in and one end out, so the two averages always match; the spread is what differs. ` +
      `Median in ${s.medianIn}, out ${s.medianOut}.${most}</p>`,
    section('links-dist', 'Links per file (in + out)', histSvg(s.degreeHist, 'links in or out')),
    section('in-hist', 'In-degree: how often a file is referenced', histSvg(s.inHist, 'incoming links')),
    section('out-hist', 'Out-degree: how many files a file references', histSvg(s.outHist, 'outgoing links')),
    section('depth', 'Depth from entry points', `<p class="lead">${s.entries.length} entries (root context files, and skills or agents nothing references).` +
      (s.deepest.length ? ` The deepest file is ${s.maxDepth} hop${s.maxDepth === 1 ? '' : 's'} from the nearest entry: ` +
        `${s.deepest.slice(0, 4).map(go).join(', ')}${s.deepest.length > 4 ? ` and ${s.deepest.length - 4} more` : ''}.` : '') +
      `</p>${histSvg(s.depthHist, 'hops from the nearest entry')}`),
    section('unreachable', `Unreachable from any entry (${s.unreachable.length})`,
      s.unreachable.length ? `<p class="lead">No path of references leads here from an entry point: ` +
        `nothing reachable from an entry points to them, though other unreachable files may. ` +
        `${s.unreferencedResources.length} of them are resources nothing references at all.</p>${list(s.unreachable, n => n.kind, 'ul')}`
        : '<p class="lead">Every file is reachable from an entry.</p>'),
    section('cycles', `Cycles (${s.cycles.length})`, s.cycles.length
      ? `<p class="lead">Each group is a strongly connected component: every file in it reaches every other through ` +
        `references, though not necessarily directly. ${s.backEdges} back-edges close them on the canvas, ` +
        `and ${s.reciprocal} pairs reference each other directly.</p><ol>${s.cycles.map(c =>
          `<li data-cycle><span class="num">${c.length} files</span>${c.map(go).join(', ')}</li>`).join('')}</ol>`
      : '<p class="lead">The reference graph is acyclic.</p>'),
    section('largest', 'Largest files', list(s.largest, n => fmt(n.chars) + ' chars')),
    section('top-pagerank', 'Top files by PageRank', `<p class="lead">Where attention flows: a file ranks high when highly ranked ` +
      `files reference it. The top tenth of files holds ${pct(s.rankShareTopTenth)} of all rank.</p>${list(s.topRank, n => n.rank.toFixed(4))}`),
    section('attention', 'Attention × size', `<p class="lead">PageRank times characters: the text a reader following ` +
      `references at random spends the most time in. Polishing these pays off most.</p>${list(s.attention, n => fmt(n.rank * n.chars))}`),
    section('reach', 'Context behind each entry', `<p class="lead">Characters an agent would read following every reference ` +
      `from an entry, transitively.</p>${list(s.reach, r => `${fmt(r.chars)} · ${r.files} files`)}`),
    section('shape', 'Shape', `<p class="lead">${s.leaves} files reference nothing (leaves). Density ${(100 * s.density).toFixed(2)}%: ` +
      `the share of possible file-to-file links that exist.</p>`),
  ].join('');
}

export function renderStats(){
  if(ui.stats) $('#stats').innerHTML = statsHtml(cur);
}
