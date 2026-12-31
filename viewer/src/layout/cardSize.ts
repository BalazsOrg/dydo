import type { MapNode } from '../graph/mapModel';
import type { Size } from './arrange';

const CARD = { width: 280, height: 96 } as const;
const EXTERNAL = { width: 230, height: 70 } as const;
const CLOSED = { width: CARD.width, height: 58 } as const;
const ROW = 22;
const INSIDE = 32;

export function cardSize(node: MapNode): Size {
  if (node.kind === 'external') return EXTERNAL;
  if (isBrief(node)) return CLOSED;
  const rows = Number(isRunning(node)) + Number(hasChips(node));
  return { width: CARD.width, height: CARD.height + rows * ROW + (node.inside === null ? 0 : INSIDE) };
}

export function isBrief({ kind, closed }: MapNode): boolean {
  return kind === 'issue' && closed;
}

export function isRunning({ issue }: MapNode): boolean {
  return (issue.now?.length ?? 0) > 0;
}

export function hasChips({ signals }: MapNode): boolean {
  return signals.shoulds > 0 || signals.blockers.length > 0 || signals.blocks.length > 0 || signals.passed.length > 0;
}
