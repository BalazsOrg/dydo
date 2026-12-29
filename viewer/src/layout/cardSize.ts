import type { MapNode } from '../graph/mapModel';
import type { Size } from './arrange';

const CARD = { width: 280, height: 96 } as const;
const EXTERNAL = { width: 230, height: 70 } as const;
/** The "now" line and the row of chips each add this much. */
const ROW = 22;
/** What a plate shows of its inside: the bar, and its numbers beside the button that expands it. */
const INSIDE = 32;

/** A card, or an expanded plate's header, tall enough for its "now" line, its chips and its bar. */
export function cardSize(node: MapNode): Size {
  if (node.kind === 'external') return EXTERNAL;
  const rows = Number(isRunning(node)) + Number(hasChips(node));
  return { width: CARD.width, height: CARD.height + rows * ROW + (node.inside === null ? 0 : INSIDE) };
}

export function isRunning({ issue }: MapNode): boolean {
  return (issue.work?.now.length ?? 0) > 0;
}

export function hasChips({ issue, signals }: MapNode): boolean {
  return (issue.work?.verdict ?? null) !== null || signals.shoulds > 0 || signals.blockers.length > 0 || signals.quiet.length > 0;
}
