import type { ElkPort } from 'elkjs/lib/elk-api';
import type { PlateLine } from './arrange';
import { portAt } from './chainRow';
import type { Crossings } from './crossings';

const PORT_STEP = 8;

export interface Joint {
  key: string;
  card: string;
  side: PlateLine['side'];
  chain: boolean;
  far: number;
}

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

function spread(joints: Joint[], side: PlateLine['side'], middle: number, chained: boolean): number[] {
  const others = joints.filter(({ chain }) => !chain).sort((a, b) => (side === 'source' ? a.far - b.far : b.far - a.far));
  const first = chained ? PORT_STEP : 0;
  const step = Math.min(PORT_STEP, (middle - PORT_STEP - first) / Math.max(1, others.length - 1));
  return joints.map((joint) => (joint.chain ? middle : middle + (side === 'source' ? 1 : -1) * (first + others.indexOf(joint) * step)));
}
