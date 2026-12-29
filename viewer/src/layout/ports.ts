import type { ElkPort } from 'elkjs/lib/elk-api';
import type { PlateLine } from './arrange';
import { portAt } from './chainRow';
import type { Crossings } from './crossings';

/** Between the lines that meet one side of a card. */
const PORT_STEP = 8;

/** Where a line meets a card of the group. */
export interface Joint {
  key: string;
  card: string;
  side: PlateLine['side'];
  /** It is a link of the group's longest chain. */
  chain: boolean;
  /** The place in the group of the card at its other end. */
  far: number;
}

/**
 * The ports of one card by the line that uses each. A line of a card inside an expanded plate always has a port of its
 * own there, where it comes out. The card's own lines share one port a side where they run together, on the top level.
 * Where they run alone, an expanded plate has a port for each, and so has a card of the chain, whose links meet it at the
 * `middle` of the chain's row; ELK chooses for the others.
 */
export function portsOf(card: string, joints: Joint[], width: number, crossings: Crossings, together: boolean, middle: number | null): Map<string, ElkPort> {
  const ports = new Map<string, ElkPort>();
  if (!together && middle === null && !crossings.isExpanded(card)) return ports;
  const at = middle ?? crossings.middleOf(card);
  for (const side of ['source', 'target'] as const) {
    const [x, elkSide] = side === 'source' ? ([width, 'EAST'] as const) : ([0, 'WEST'] as const);
    const own = joints.filter((joint) => joint.side === side);
    const free = own.filter(({ key }) => crossings.comesOut(card, key) === undefined);
    const heights = together ? free.map(() => at) : spread(free, side, at, own.some(({ chain }) => chain));
    free.forEach(({ key }, place) => ports.set(key, portAt(together ? `${card}:${side}` : `${card}:${key}`, elkSide, x, heights[place] ?? at)));
    for (const { key } of own) {
      const y = crossings.comesOut(card, key);
      if (y !== undefined) ports.set(key, portAt(`${card}:${key}`, elkSide, x, y));
    }
  }
  return ports;
}

/**
 * How far down the card each line meets it. The chain's link has the middle. The others leave below it and arrive above
 * it, a full step clear of it, so of two cards of the chain, which face each other, no line out of one runs beside a line
 * into the other. Of those below the middle, and of those above it, the uppermost is the line whose other end comes first
 * in the group. Cards of one column stand in that order, which spares most lines from one column below the chain from
 * crossing; it does not order the lines of two tickets in one open card, or of cards in different columns.
 */
function spread(joints: Joint[], side: PlateLine['side'], middle: number, chained: boolean): number[] {
  const others = joints.filter(({ chain }) => !chain).sort((a, b) => (side === 'source' ? a.far - b.far : b.far - a.far));
  const first = chained ? PORT_STEP : 0;
  const step = Math.min(PORT_STEP, (middle - PORT_STEP - first) / Math.max(1, others.length - 1));
  return joints.map((joint) => (joint.chain ? middle : middle + (side === 'source' ? 1 : -1) * (first + others.indexOf(joint) * step)));
}
