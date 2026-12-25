import type { ElkExtendedEdge, ElkNode, ElkPort } from 'elkjs/lib/elk-api';
import type { LevelLink, MapLevel } from '../graph/mapModel';
import type { MapGroup } from '../graph/mapOrder';
import type { Box } from './arrange';
import type { Crossings, Line } from './crossings';

const LAYERED: Record<string, string> = {
  'elk.algorithm': 'layered',
  'elk.direction': 'RIGHT',
  'elk.padding': '[top=0,left=0,bottom=0,right=0]',
  'elk.edgeRouting': 'ORTHOGONAL',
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
/** Between the lines that meet one side of a card. */
const PORT_STEP = 8;

/** Where a line meets a card of the group. */
interface Joint {
  key: string;
  card: string;
  side: Line['side'];
  /** It is a link of the group's longest chain. */
  chain: boolean;
  /** The place in the group of the card at its other end. */
  far: number;
}

/**
 * The linked groups of one level, each laid out for itself; `arrange` places them, so where ELK puts them is ignored.
 * A line to the plate's side ends at a point beside its group, so ELK routes it clear of the cards and the other lines.
 *
 * On the top level the lines of one card run together, so a ticket with many blockers has one trunk. Inside an expanded
 * card each runs alone: joined, they would draw blockers that do not exist beside the lines that only pass through.
 */
export function elkLevel({ plate, links }: MapLevel, groups: MapGroup[], lines: Line[], boxes: ReadonlyMap<string, Box>, crossings: Crossings): ElkNode {
  const layoutOptions = { ...LAYERED, 'elk.layered.mergeEdges': String(plate === null) };
  return {
    id: 'level',
    layoutOptions: { 'elk.algorithm': 'box' },
    children: groups.map(({ ids, chain }, index): ElkNode => {
      const ownLinks = links.filter((link) => ids.includes(link.from));
      const ownLines = lines.filter((line) => ids.includes(line.child));
      const chainLinks = new Set(chain.slice(1).map((to, place) => linkBetween(ownLinks, chain[place], to)));
      const joints = [
        ...ownLinks.flatMap((link): Joint[] => [
          { key: `source ${link.edge.id}`, card: link.from, side: 'source', chain: chainLinks.has(link), far: ids.indexOf(link.to) },
          { key: `target ${link.edge.id}`, card: link.to, side: 'target', chain: chainLinks.has(link), far: ids.indexOf(link.from) },
        ]),
        ...ownLines.map((line): Joint => ({ key: line.key, card: line.child, side: line.side, chain: false, far: ids.length })),
      ];
      const ports = new Map(ids.map((id) => [id, portsOf(joints.filter(({ card }) => card === id), boxes.get(id), crossings, plate === null)]));
      const joint = (key: string, card: string) => ports.get(card)?.get(key)?.id ?? card;

      const edges = ownLinks.map((link): ElkExtendedEdge => ({
        id: link.edge.id,
        sources: [joint(`source ${link.edge.id}`, link.from)],
        targets: [joint(`target ${link.edge.id}`, link.to)],
        layoutOptions: {
          // A related link never turns a blocking one around.
          'elk.layered.priority.direction': link.blocks ? '10' : '0',
          // The chain stays one straight row, however many others pull at its cards.
          'elk.layered.priority.straightness': chainLinks.has(link) ? '1000' : '0',
        },
      }));
      const ways = ownLines.map((line): ElkExtendedEdge => {
        const [card, beside] = [joint(line.key, line.child), `beside:${line.key}`];
        return { id: line.key, sources: [line.side === 'source' ? card : beside], targets: [line.side === 'source' ? beside : card] };
      });
      const besides = ownLines.map((line, place): ElkNode => ({
        id: `beside:${line.key}`,
        width: 0,
        height: 0,
        layoutOptions: {
          'elk.position': `(0,${String(ids.length + place)})`,
          'elk.layered.layering.layerConstraint': line.side === 'source' ? 'LAST_SEPARATE' : 'FIRST_SEPARATE',
        },
      }));
      const cards = ids.map((id, place): ElkNode => {
        const own = [...new Map([...(ports.get(id)?.values() ?? [])].map((port) => [port.id, port])).values()];
        return {
          id,
          width: boxes.get(id)?.width ?? 0,
          height: boxes.get(id)?.height ?? 0,
          ports: own,
          layoutOptions: { 'elk.position': `(0,${String(place)})`, ...(own.length > 0 ? { 'elk.portConstraints': 'FIXED_POS' } : {}) },
        };
      });
      return { id: `group:${String(index)}`, layoutOptions, children: [...cards, ...besides], edges: [...edges, ...ways] };
    }),
  };
}

/** The link that holds two cards of the chain level: the one between the cards themselves, if there is one. */
function linkBetween(links: LevelLink[], from: string | undefined, to: string): LevelLink | undefined {
  const depth = (link: LevelLink) => link.source.path.length + link.target.path.length;
  return links
    .filter((link) => link.blocks && link.from === from && link.to === to)
    .sort((a, b) => depth(a) - depth(b) || (a.edge.id < b.edge.id ? -1 : 1))[0];
}

/**
 * The ports of one card by the line that uses each; none where ELK may choose. An expanded plate needs them, as its
 * lines come out where they do. So does a card of the chain where lines run alone, to meet the chain at one height.
 */
function portsOf(joints: Joint[], box: Box | undefined, crossings: Crossings, together: boolean): Map<string, ElkPort> {
  const card = joints[0]?.card;
  const ports = new Map<string, ElkPort>();
  if (card === undefined || box === undefined || !(crossings.isExpanded(card) || (!together && joints.some(({ chain }) => chain)))) return ports;
  const middle = crossings.middleOf(card);
  for (const side of ['source', 'target'] as const) {
    const [x, elkSide] = side === 'source' ? [box.width, 'EAST'] : [0, 'WEST'];
    const add = (key: string, id: string, y: number) => ports.set(key, { id, x, y, width: 0, height: 0, layoutOptions: { 'elk.port.side': elkSide } });
    const own = joints.filter((joint) => joint.side === side);
    const free = own.filter(({ key }) => crossings.comesOut(card, key) === undefined);
    const heights = together ? free.map(() => middle) : spread(free, side, middle, own.some(({ chain }) => chain));
    free.forEach(({ key }, place) => add(key, together ? `${card}:${side}` : `${card}:${key}`, heights[place] ?? middle));
    for (const { key } of joints.filter((joint) => joint.side === side)) {
      const y = crossings.comesOut(card, key);
      if (y !== undefined) add(key, `${card}:${key}`, y);
    }
  }
  return ports;
}

/**
 * How far down the card each line meets it. The chain's link has the middle. The others leave below it and arrive above
 * it, a full step clear of it, so of two cards of the chain, which face each other, no line out of one runs beside a line
 * into the other. The line to the nearest row is the uppermost on either side, so lines of one card do not cross.
 */
function spread(joints: Joint[], side: Line['side'], middle: number, chained: boolean): number[] {
  const others = joints.filter(({ chain }) => !chain).sort((a, b) => (side === 'source' ? a.far - b.far : b.far - a.far));
  const first = chained ? PORT_STEP : 0;
  const step = Math.min(PORT_STEP, (middle - PORT_STEP - first) / Math.max(1, others.length - 1));
  return joints.map((joint) => (joint.chain ? middle : middle + (side === 'source' ? 1 : -1) * (first + others.indexOf(joint) * step)));
}
