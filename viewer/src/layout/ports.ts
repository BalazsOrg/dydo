import type { ElkPort } from 'elkjs/lib/elk-api';
import { portAt } from './chainRow';
import type { Crossings, Line } from './crossings';

/** Between the lines that meet one side of a card. */
const PORT_STEP = 8;

/** Where a line meets a card of the group. */
export interface Joint {
  key: string;
  card: string;
  side: Line['side'];
  /** It is a link of the group's longest chain. */
  chain: boolean;
  /** The place in the group of the card at its other end. */
  far: number;
}

/**
 * The ports of one card by the line that uses each; none where ELK may choose. An expanded plate needs them, as its
 * lines come out where they do, and so does a card of the chain, whose links meet it at the `middle` of the chain's row.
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
 * into the other. The line to the nearest row is the uppermost on either side, so lines of one card do not cross.
 */
function spread(joints: Joint[], side: Line['side'], middle: number, chained: boolean): number[] {
  const others = joints.filter(({ chain }) => !chain).sort((a, b) => (side === 'source' ? a.far - b.far : b.far - a.far));
  const first = chained ? PORT_STEP : 0;
  const step = Math.min(PORT_STEP, (middle - PORT_STEP - first) / Math.max(1, others.length - 1));
  return joints.map((joint) => (joint.chain ? middle : middle + (side === 'source' ? 1 : -1) * (first + others.indexOf(joint) * step)));
}
