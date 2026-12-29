import type { ElkExtendedEdge, ElkNode } from 'elkjs/lib/elk-api';
import type { LevelLink, MapLevel } from '../graph/mapModel';
import type { MapGroup } from '../graph/mapOrder';
import type { Box, PlateLine } from './arrange';
import { chainRow } from './chainRow';
import type { Crossings } from './crossings';
import { portsOf, type Joint } from './ports';

const LAYERED: Record<string, string> = {
  'elk.algorithm': 'layered',
  'elk.direction': 'RIGHT',
  'elk.padding': '[top=0,left=0,bottom=0,right=0]',
  'elk.edgeRouting': 'ORTHOGONAL',
  // The cards stand in the columns of the map order, so ELK turns no link around but those that go left there.
  'elk.layered.cycleBreaking.strategy': 'INTERACTIVE',
  'elk.layered.layering.strategy': 'INTERACTIVE',
  // Cards of one column keep the order of `elk.position`, so the group's longest chain, listed first, is its top row.
  'elk.layered.crossingMinimization.semiInteractive': 'true',
  'elk.layered.nodePlacement.strategy': 'NETWORK_SIMPLEX',
  'elk.layered.spacing.nodeNodeBetweenLayers': '56',
  'elk.layered.spacing.edgeNodeBetweenLayers': '14',
  'elk.layered.spacing.edgeEdgeBetweenLayers': '6',
  'elk.spacing.nodeNode': '18',
  'elk.spacing.edgeNode': '16',
  'elk.spacing.edgeEdge': '8',
};

/** One level as it is laid out: its lines to the plate's sides, the boxes known by now, and where lines come out of the plates in it. */
interface Level extends MapLevel {
  lines: PlateLine[];
  boxes: ReadonlyMap<string, Box>;
  crossings: Crossings;
}

/** The linked groups of one level, each laid out for itself; `arrange` places them, so where ELK puts them is ignored. */
export function elkLevel(level: Level, groups: MapGroup[]): ElkNode {
  return { id: 'level', layoutOptions: { 'elk.algorithm': 'box' }, children: groups.map((group, index) => ({ id: `group:${String(index)}`, layoutOptions: LAYERED, ...elkGroup(level, group) })) };
}

/**
 * On the top level the lines of one card run together, so a ticket with many blockers has one trunk. Inside an expanded
 * card each runs alone: joined, they would draw blockers that do not exist beside the lines that only pass through.
 */
function elkGroup({ plate, links, lines, boxes, crossings }: Level, group: MapGroup): Required<Pick<ElkNode, 'children' | 'edges'>> {
  const { ids, chain, columns } = group;
  // ELK tells the columns apart by where their cards lie, so no card may reach into the next one, however wide it is.
  const widest = Math.max(...ids.map((id) => boxes.get(id)?.width ?? 0));
  const startOf = (column: number) => column * 2 * widest;
  const ownLinks = links.filter((link) => ids.includes(link.from));
  const ownLines = lines.filter((line) => ids.includes(line.child));
  const chainLinks = new Set(chain.slice(1).flatMap((to, place) => linkBetween(ownLinks, chain[place], to) ?? []));
  // One height for cards of every height, so that they share one top edge and the links between them are level.
  const rowMiddle = chain.length > 1 ? Math.min(...chain.map((id) => crossings.middleOf(id))) : null;
  const joints = [
    ...ownLinks.flatMap((link): Joint[] => [
      { key: `source ${link.edge.id}`, card: link.from, side: 'source', chain: chainLinks.has(link), far: ids.indexOf(link.to) },
      { key: `target ${link.edge.id}`, card: link.to, side: 'target', chain: chainLinks.has(link), far: ids.indexOf(link.from) },
    ]),
    ...ownLines.map((line): Joint => ({ key: line.key, card: line.child, side: line.side, chain: false, far: ids.length })),
  ];
  const cards = ids.map((id, place) => {
    const { width, height } = boxes.get(id) ?? { width: 0, height: 0 };
    const own = joints.filter(({ card }) => card === id);
    return { id, place, width, height, joined: portsOf(id, own, width, crossings, plate === null, chain.includes(id) ? rowMiddle : null) };
  });
  const joinedBy = new Map(cards.flatMap(({ joined }) => [...joined].map(([key, { id }]) => [key, id])));
  const sourceOf = ({ edge, from }: LevelLink) => joinedBy.get(`source ${edge.id}`) ?? from;
  const targetOf = ({ edge, to }: LevelLink) => joinedBy.get(`target ${edge.id}`) ?? to;

  const isLevel = ({ from, to, edge: { id } }: LevelLink) => crossings.comesOut(from, `source ${id}`) === undefined && crossings.comesOut(to, `target ${id}`) === undefined;
  const levelLinks = new Set([...chainLinks].filter(isLevel));
  const runs = new Map([...levelLinks].map((link) => [link.from, { edge: link.edge.id, source: sourceOf(link), target: targetOf(link) }]));
  const row = rowMiddle === null ? null : chainRow(group, startOf, rowMiddle, (id) => boxes.get(id)?.width ?? 0, runs);

  // A line to the plate's side ends at a point beside the group, so ELK routes it clear of the cards and the other lines.
  const besides = ownLines.map((line, place): ElkNode => ({
    id: `beside:${line.key}`,
    x: startOf(line.side === 'source' ? ids.length : -1),
    width: 0,
    height: 0,
    layoutOptions: {
      'elk.position': `(0,${String(ids.length + place)})`,
      'elk.layered.layering.layerConstraint': line.side === 'source' ? 'LAST_SEPARATE' : 'FIRST_SEPARATE',
    },
  }));
  const ways = ownLines.map((line): ElkExtendedEdge => {
    const [card, beside] = [joinedBy.get(line.key) ?? line.child, `beside:${line.key}`];
    return { id: line.key, sources: [line.side === 'source' ? card : beside], targets: [line.side === 'source' ? beside : card] };
  });
  const edges = ownLinks.filter((link) => !levelLinks.has(link)).map((link): ElkExtendedEdge => ({ id: link.edge.id, sources: [sourceOf(link)], targets: [targetOf(link)] }));
  const placed = cards.map(({ id, place, width, height, joined }): ElkNode => {
    const ports = [...new Map([...joined.values(), ...(row?.ports.get(id) ?? [])].map((port) => [port.id, port])).values()];
    const layoutOptions = { 'elk.position': `(0,${String(place)})`, ...(ports.length > 0 ? { 'elk.portConstraints': 'FIXED_POS' } : {}) };
    return { id, x: startOf(columns.get(id) ?? 0), width, height, ports, layoutOptions };
  });
  return { children: [...placed, ...(row?.fillers ?? []), ...besides], edges: [...edges, ...ways, ...(row?.stretches ?? [])] };
}

/** The link that holds two cards of the chain level: the one between the cards themselves, if there is one. */
function linkBetween(links: LevelLink[], from: string | undefined, to: string): LevelLink | undefined {
  const depth = (link: LevelLink) => link.source.path.length + link.target.path.length;
  return links
    .filter((link) => link.blocks && link.from === from && link.to === to)
    .sort((a, b) => depth(a) - depth(b) || (a.edge.id < b.edge.id ? -1 : 1))[0];
}
