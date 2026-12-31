import type { ElkExtendedEdge, ElkNode, ElkPort } from 'elkjs/lib/elk-api';
import type { MapGroup } from '../graph/mapOrder';

export interface LevelRun {
  edge: string;
  source: string;
  target: string;
}

export interface ChainRow {
  fillers: ElkNode[];
  stretches: ElkExtendedEdge[];
  ports: Map<string, ElkPort[]>;
}

export function chainRow({ chain, columns }: MapGroup, startOf: (column: number) => number, middle: number, widthOf: (card: string) => number, runs: ReadonlyMap<string, LevelRun>): ChainRow {
  const cards = new Map(chain.map((id) => [columns.get(id) ?? 0, id]));
  const [first, last] = [Math.min(...cards.keys()), Math.max(...cards.keys())];
  const places = Array.from({ length: Math.max(...columns.values()) + 1 }, (_, column) => cards.get(column) ?? `${chain[0] ?? ''}:filler:${String(column)}`);
  const ports = new Map<string, ElkPort[]>(places.map((id) => [id, []]));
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
      layoutOptions: { 'elk.layered.priority.straightness': '1000' },
    };
  });
  const fillers = places.flatMap((id, column): ElkNode[] =>
    cards.has(column)
      ? []
      : [{ id, x: startOf(column), width: 0, height: heightOf(column), ports: ports.get(id) ?? [], layoutOptions: { 'elk.position': '(0,-1)', 'elk.portConstraints': 'FIXED_POS' } }],
  );
  return { fillers, stretches, ports };
}

export function portAt(id: string, side: 'EAST' | 'WEST', x: number, y: number): ElkPort {
  return { id, x, y, width: 0, height: 0, layoutOptions: { 'elk.port.side': side } };
}

export const edgeOf = (id: string) => id.replace(/#\d+$/, '');

const stretchOf = (edge: string, column: number) => `${edge}#${String(column)}`;
