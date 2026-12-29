import { MarkerType } from '@xyflow/react';
import { describe, expect, it } from 'vitest';
import { buildMapModel } from '../graph/mapModel';
import { blocks, makeGraph, makeIssue, related } from '../graph/testIssues';
import { EDGE_COLORS, toFlow } from './toFlow';

const graph = makeGraph(
  [makeIssue('P'), makeIssue('A', { parentId: 'P' }), makeIssue('X', { type: 'completed' })],
  [blocks('X', 'A'), related('X', 'P')],
);
const model = buildMapModel(graph, { at: null, expanded: new Set(['P']), showRelated: true });
const boxes = new Map([
  ['P', { x: 100, y: 50, width: 300, height: 260 }],
  ['A', { x: 10, y: 140, width: 280, height: 96 }],
  ['X', { x: 500, y: 50, width: 280, height: 96 }],
]);
const routes = new Map([['blocks:X->A', [{ x: 1, y: 2 }, { x: 3, y: 2 }, { x: 3, y: 4 }]]]);

describe('toFlow', () => {
  const flow = toFlow(model, boxes, routes, [{ first: 'A', linked: true, plate: 'P', x: 10, y: 114 }]);

  it('places each node in its box, a child from the corner of its plate', () => {
    const place = Object.fromEntries(flow.nodes.map((node) => [node.id, [node.position.x, node.position.y, node.parentId ?? null]]));
    expect(place).toEqual({ P: [100, 50, null], A: [10, 140, 'P'], X: [500, 50, null] });
  });

  it('places a day on the map, though its group is placed from the corner of its plate', () => {
    expect(flow.days).toEqual([{ key: 'A', opened: '2026-12-01T09:00:00.000Z', linked: true, x: 110, y: 164 }]);
  });

  it('gives each node its size as already measured, not draggable', () => {
    const plate = flow.nodes.find((node) => node.id === 'P');
    expect(plate).toMatchObject({ type: 'plate', width: 300, height: 260, measured: { width: 300, height: 260 }, draggable: false });
  });

  it('hands React Flow a fixed, unconnectable card', () => {
    expect(flow.nodes.find((node) => node.id === 'X')).toEqual({
      id: 'X',
      type: 'issue',
      position: { x: 500, y: 50 },
      width: 280,
      height: 96,
      measured: { width: 280, height: 96 },
      data: { node: model.nodes.find((node) => node.id === 'X') },
      draggable: false,
      connectable: false,
    });
  });

  it('hands React Flow a routed, unfocusable edge above the plates, arrowed from blocker to blocked', () => {
    expect(flow.edges[0]).toEqual({
      id: 'blocks:X->A',
      type: 'routed',
      source: 'X',
      target: 'A',
      data: { edge: model.edges[0], points: [{ x: 1, y: 2 }, { x: 3, y: 2 }, { x: 3, y: 4 }] },
      focusable: false,
      markerEnd: { type: MarkerType.ArrowClosed, width: 16, height: 16, color: 'var(--edge-muted)' },
      zIndex: 1,
    });
  });

  it('puts a muted arrowhead on a resolved blocks edge and none on related', () => {
    const [blocking, relatedEdge] = flow.edges;
    expect(blocking?.markerEnd).toMatchObject({ color: EDGE_COLORS.muted });
    expect(relatedEdge?.markerEnd).toBeUndefined();
    expect(relatedEdge?.data?.points).toBeNull();
  });

  it('draws an open blocker with the strong arrowhead', () => {
    const open = buildMapModel(makeGraph([makeIssue('a'), makeIssue('b')], [blocks('a', 'b')]), { at: null, expanded: new Set(), showRelated: false });
    expect(toFlow(open, new Map(), new Map(), []).edges[0]?.markerEnd).toMatchObject({ color: 'var(--edge-blocks)' });
  });
});
