import { MarkerType, type Edge, type Node, type XYPosition } from '@xyflow/react';
import type { MapEdge, MapModel, MapNode, MapNodeKind } from '../graph/mapModel';
import type { Box } from './arrange';
import type { Dated } from './layout';

// Each theme sets these in styles.css, so the edges, their arrowheads and the legend follow it.
export const EDGE_COLORS = { blocks: 'var(--edge-blocks)', muted: 'var(--edge-muted)', related: 'var(--edge-related)' } as const;

export type MapFlowNode = Node<{ node: MapNode }, MapNodeKind>;
export type MapFlowEdge = Edge<{ edge: MapEdge; points: XYPosition[] | null }, 'routed'>;

export interface MapFlow {
  nodes: MapFlowNode[];
  edges: MapFlowEdge[];
  /** The day of each group's first ticket, to stand above the group. */
  days: Day[];
}

export interface Day extends XYPosition {
  key: string;
  /** ISO timestamp. */
  opened: string;
  linked: boolean;
}

/** The model as React Flow draws it, each node in its box and each routed edge through its points. */
export function toFlow(model: MapModel, boxes: ReadonlyMap<string, Box>, routes: ReadonlyMap<string, XYPosition[]>, dated: Dated[]): MapFlow {
  const nodes = model.nodes.map((node): MapFlowNode => {
    const { x, y, ...size } = boxes.get(node.id) ?? { x: 0, y: 0, width: 0, height: 0 };
    return {
      id: node.id,
      type: node.kind,
      position: { x, y },
      ...size,
      // The layout already sized every node, so React Flow need not wait for a measurement to fit the view.
      measured: size,
      data: { node },
      draggable: false,
      connectable: false,
      ...(node.parentId === null ? {} : { parentId: node.parentId }),
    };
  });
  const edges = model.edges.map(
    (edge): MapFlowEdge => ({
      id: edge.id,
      type: 'routed',
      source: edge.source,
      target: edge.target,
      data: { edge, points: routes.get(edge.id) ?? null },
      focusable: false,
      ...(edge.type === 'blocks'
        ? { markerEnd: { type: MarkerType.ArrowClosed, width: 16, height: 16, color: edge.muted ? EDGE_COLORS.muted : EDGE_COLORS.blocks } }
        : {}),
      zIndex: 1,
    }),
  );
  const openedOn = new Map(model.nodes.map(({ id, issue }) => [id, issue.createdAt]));
  const days = dated.flatMap(({ first, linked, plate, x, y }): Day[] => {
    const around = boxes.get(plate ?? '') ?? { x: 0, y: 0 };
    const opened = openedOn.get(first) ?? '';
    return Number.isNaN(Date.parse(opened)) ? [] : [{ key: first, opened, linked, x: x + around.x, y: y + around.y }];
  });
  return { nodes, edges, days };
}
