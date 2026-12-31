import type { GraphDiff } from '../graph/graphDiff';
import { edgeId, type MapNode } from '../graph/mapModel';
import type { MapFlow } from '../layout/toFlow';

export const TIMING = {
  exit: 300,
  glide: 400,
  stagger: 150,
  crossFade: 400,
  pulse: 3000,
} as const;

export const REDUCED_MOTION = '(prefers-reduced-motion: reduce)';

export type NodeMark = { kind: 'changed'; delay: number; previous: MapNode | null } | { kind: 'added'; delay: number } | { kind: 'removed' };
export type EdgeMark = { kind: 'added'; delay: number } | { kind: 'removed' };

export interface Cascade {
  nodes: ReadonlyMap<string, NodeMark>;
  edges: ReadonlyMap<string, EdgeMark>;
  glide: boolean;
}

export function exitHold(diff: GraphDiff, reduced: boolean): number {
  return !reduced && (diff.removed.size > 0 || diff.removedBlocks.length > 0) ? TIMING.exit : 0;
}

export function exitCascade(diff: GraphDiff): Cascade {
  const removed = { kind: 'removed' } as const;
  return {
    nodes: new Map([...diff.removed].map((id) => [id, removed])),
    edges: new Map(diff.removedBlocks.map(({ from, to }) => [edgeId('blocks', from, to), removed])),
    glide: false,
  };
}

export function planCascade(diff: GraphDiff, before: MapFlow, after: MapFlow, reduced: boolean): Cascade {
  const oldPlaces = placesOf(before);
  const newPlaces = placesOf(after);
  const glide = !reduced && [...newPlaces].some(([id, place]) => {
    const was = oldPlaces.get(id);
    return was !== undefined && (was.x !== place.x || was.y !== place.y || was.width !== place.width || was.height !== place.height);
  });
  const start = glide ? TIMING.glide : 0;
  const oldLooks = new Map(before.nodes.map((node) => [node.id, node.data.node]));
  const marked = [...newPlaces.values()].filter(({ id }) => diff.changed.has(id) || diff.added.has(id));

  const nodes = new Map<string, Exclude<NodeMark, { kind: 'removed' }>>();
  readingOrder(marked).forEach((id, index) => {
    const delay = reduced ? 0 : start + index * TIMING.stagger;
    const previous = oldLooks.get(id);
    nodes.set(id, previous === undefined ? { kind: 'added', delay } : { kind: 'changed', delay, previous: reduced ? null : previous });
  });
  const edges = new Map<string, EdgeMark>();
  for (const { from, to } of diff.addedBlocks) {
    edges.set(edgeId('blocks', from, to), { kind: 'added', delay: nodes.get(to)?.delay ?? start });
  }
  return { nodes, edges, glide };
}

interface Place {
  id: string;
  x: number;
  y: number;
  width: number;
  height: number;
}

export function readingOrder(places: { id: string; x: number; y: number }[]): string[] {
  const rows: { top: number; items: { id: string; x: number }[] }[] = [];
  for (const place of [...places].sort((a, b) => a.y - b.y)) {
    const row = rows.at(-1);
    if (row !== undefined && place.y - row.top <= ROW_BAND) row.items.push(place);
    else rows.push({ top: place.y, items: [place] });
  }
  return rows.flatMap((row) => row.items.sort((a, b) => a.x - b.x).map((item) => item.id));
}

function placesOf(flow: MapFlow): Map<string, Place> {
  const places = new Map<string, Place>();
  for (const node of flow.nodes) {
    const parent = node.parentId === undefined ? undefined : places.get(node.parentId);
    places.set(node.id, {
      id: node.id,
      x: node.position.x + (parent?.x ?? 0),
      y: node.position.y + (parent?.y ?? 0),
      width: node.width ?? 0,
      height: node.height ?? 0,
    });
  }
  return places;
}

const ROW_BAND = 48;
