import type { ElkExtendedEdge, ElkNode, ElkPort } from 'elkjs/lib/elk-api';
import type { MapGroup } from '../graph/mapOrder';

/** From one column's place to the next, as handed to ELK; wider than any card, as ELK tells columns apart by it. */
export const COLUMN = 10_000;

/** A link of the chain that runs level between two of its cards, and the port it uses at either. */
export interface LevelRun {
  edge: string;
  source: string;
  target: string;
}

/** The top row of a group: its longest chain, with a card or a filler in every column, all held level. */
export interface ChainRow {
  /** Stand in the row where a column has no card of the chain, so no other card of that column rises above it. */
  fillers: ElkNode[];
  /** From each place in the row to the next: a stretch of the link that runs there, or a line that is never drawn. */
  stretches: ElkExtendedEdge[];
  /** Where the undrawn ones meet the cards. */
  ports: Map<string, ElkPort[]>;
}

/**
 * The row of a group's chain.
 * @param middle How far down each card of the chain its links meet it.
 * @param runs The level links of the chain, by the card each comes from.
 */
export function chainRow({ chain, columns }: MapGroup, middle: number, widthOf: (card: string) => number, runs: ReadonlyMap<string, LevelRun>): ChainRow {
  const cards = new Map(chain.map((id) => [columns.get(id) ?? 0, id]));
  const [first, last] = [Math.min(...cards.keys()), Math.max(...cards.keys())];
  const places = Array.from({ length: Math.max(...columns.values()) + 1 }, (_, column) => cards.get(column) ?? `${chain[0] ?? ''}:filler:${String(column)}`);
  const ports = new Map<string, ElkPort[]>(places.map((id) => [id, []]));
  // Beside the chain a filler takes a card's room. Between two cards of the chain it is but a point of their link.
  const heightOf = (column: number) => (column > first && column < last ? 0 : 2 * middle);
  const portOf = (column: number, side: 'EAST' | 'WEST'): string => {
    const id = places[column] ?? '';
    const [x, y] = cards.has(column) ? [side === 'EAST' ? widthOf(id) : 0, middle] : [0, heightOf(column) / 2];
    ports.get(id)?.push(portAt(`${id}:row:${side}`, side, x, y));
    return `${id}:row:${side}`;
  };
  const stretches = places.slice(1).map((_, from): ElkExtendedEdge => {
    const run = runs.get(chain.findLast((id) => (columns.get(id) ?? 0) <= from) ?? '');
    return {
      id: run === undefined ? `${places[from] ?? ''}:row` : stretchOf(run.edge, from),
      sources: [run !== undefined && cards.has(from) ? run.source : portOf(from, 'EAST')],
      targets: [run !== undefined && cards.has(from + 1) ? run.target : portOf(from + 1, 'WEST')],
      // However many others pull at its cards.
      layoutOptions: { 'elk.layered.priority.straightness': '1000' },
    };
  });
  const fillers = places.flatMap((id, column): ElkNode[] =>
    cards.has(column)
      ? []
      : [{ id, x: column * COLUMN, width: 0, height: heightOf(column), ports: ports.get(id) ?? [], layoutOptions: { 'elk.position': '(0,-1)', 'elk.portConstraints': 'FIXED_POS' } }],
  );
  return { fillers, stretches, ports };
}

export function portAt(id: string, side: 'EAST' | 'WEST', x: number, y: number): ElkPort {
  return { id, x, y, width: 0, height: 0, layoutOptions: { 'elk.port.side': side } };
}

/** The edge that a line of ELK's answer is, or is a stretch of. */
export const edgeOf = (id: string) => id.replace(/#\d+$/, '');

const stretchOf = (edge: string, column: number) => `${edge}#${String(column)}`;
