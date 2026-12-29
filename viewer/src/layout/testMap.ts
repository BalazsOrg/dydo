import ELK from 'elkjs/lib/elk.bundled.js';
import type { Graph } from '../api/types';
import { buildMapModel, platesOn } from '../graph/mapModel';
import { makeIssue } from '../graph/testIssues';
import { layoutMap } from './layout';

export type Point = { x: number; y: number };
export type Corner = { x: number; y: number; right: number; bottom: number };

/** Lays one level of the graph out for tests, with every card on it expanded, and answers where each card ends up on the map. */
export async function drawn(graph: Graph, showRelated = false, at: string | null = null) {
  const flow = await layoutMap(new ELK(), buildMapModel(graph, { at, expanded: new Set(platesOn(graph, at)), showRelated }));
  const corners = new Map<string, Corner>();
  // Parents precede their children in a flow.
  for (const { id, parentId, position, width = 0, height = 0 } of flow.nodes) {
    const plate = corners.get(parentId ?? '') ?? { x: 0, y: 0 };
    const [x, y] = [plate.x + position.x, plate.y + position.y];
    corners.set(id, { x, y, right: x + width, bottom: y + height });
  }
  const cornerOf = (id: string): Corner => {
    const corner = corners.get(id);
    if (corner === undefined) throw new Error(`${id} is not on the map`);
    return corner;
  };
  return { flow, at: cornerOf };
}

/** An issue opened on this day of December. */
export const opened = (id: string, day: number, parentId: string | null = null) =>
  makeIssue(id, { parentId, createdAt: `2026-12-${String(day).padStart(2, '0')}T09:00:00.000Z` });
