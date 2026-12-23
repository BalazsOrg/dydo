import ELK from 'elkjs/lib/elk-api';
import elkWorkerUrl from 'elkjs/lib/elk-worker.min.js?url';
import type { ELK as Elk, ElkExtendedEdge, ElkNode, ElkPort } from 'elkjs/lib/elk-api';
import type { XYPosition } from '@xyflow/react';
import type { LevelLink, MapLevel, MapModel, MapNode } from '../graph/mapModel';
import type { MapGroup } from '../graph/mapOrder';
import { arrange, type Box, type Size } from './arrange';
import { Crossings, type Line } from './crossings';
import { toFlow, type MapFlow } from './toFlow';

const CARD = { width: 280, height: 96 } as const;
const EXTERNAL = { width: 230, height: 70 } as const;
const PLATE_HEADER = 96;
/** The header plus room for the collapse pill sits above the sub-issues. */
const PLATE_PADDING = { top: PLATE_HEADER + 34, side: 18 } as const;

/** ELK runs in a Web Worker so a large layout never blocks the page. */
export function createElk(): Elk {
  return new ELK({ workerFactory: () => new Worker(elkWorkerUrl) });
}

/**
 * Lays out every level by the same steps, the innermost first, as a plate is as big as what it holds: ELK puts each
 * group's blockers left of what they block, and `arrange` places the groups.
 */
export async function layoutMap(elk: Elk, model: MapModel): Promise<MapFlow> {
  const boxes = new Map<string, Box>(model.nodes.map((node) => [node.id, { x: 0, y: 0, ...cardSize(node) }]));
  const crossings = new Crossings(model, boxes);
  for (const level of model.levels) await layoutLevel(elk, level, boxes, crossings);
  return toFlow(model, boxes, crossings.routes());
}

function cardSize({ kind }: MapNode): Size {
  return kind === 'external' ? EXTERNAL : CARD;
}

const LAYERED: Record<string, string> = {
  'elk.algorithm': 'layered',
  'elk.direction': 'RIGHT',
  'elk.padding': '[top=0,left=0,bottom=0,right=0]',
  'elk.edgeRouting': 'ORTHOGONAL',
  'elk.layered.mergeEdges': 'true',
  // Cards of one column keep the order of `elk.position`, so the group's longest chain, listed first, is its top row.
  'elk.layered.crossingMinimization.semiInteractive': 'true',
  'elk.layered.nodePlacement.strategy': 'NETWORK_SIMPLEX',
  'elk.layered.spacing.nodeNodeBetweenLayers': '56',
  'elk.layered.spacing.edgeNodeBetweenLayers': '14',
  'elk.layered.spacing.edgeEdgeBetweenLayers': '6',
  'elk.spacing.nodeNode': '18',
  'elk.spacing.edgeNode': '16',
  'elk.spacing.edgeEdge': '8',
};

async function layoutLevel(elk: Elk, level: MapLevel, boxes: Map<string, Box>, crossings: Crossings): Promise<void> {
  const { plate, order } = level;
  const groups = [...(order.mainline === null ? [] : [order.mainline]), ...order.rest];
  const linked = groups.filter((group) => group.ids.length > 1);
  const lines = plate === null ? [] : crossings.linesIn(plate);
  const laidOut = linked.length === 0 ? [] : ((await elk.layout(elkLevel(linked, level.links, lines, boxes, crossings))).children ?? []);
  const shapes = new Map(linked.map((group, index) => [group, laidOut[index]]));

  const blocks = groups.map((group) => ({
    ...sizeOf(shapes.get(group) ?? boxes.get(group.ids[0] ?? '')),
    lines: lines.filter((line) => group.ids.includes(line.child)),
  }));
  const { places, detours, size } = arrange(order.mainline === null ? null : (blocks[0] ?? null), order.mainline === null ? blocks : blocks.slice(1));
  const origin = plate === null ? { x: 0, y: 0 } : { x: PLATE_PADDING.side, y: PLATE_PADDING.top };
  const width = size.width + 2 * PLATE_PADDING.side;
  groups.forEach((group, index) => {
    const corner = moved(places[index] ?? { x: 0, y: 0 }, origin);
    const placed = new Map(shapes.get(group)?.children?.map((child) => [child.id, child]));
    const routes = new Map(shapes.get(group)?.edges?.map((edge) => [edge.id, pointsOf(edge).map((point) => moved(point, corner))]));
    for (const id of group.ids) {
      const at = placed.get(id);
      boxes.set(id, { ...sizeOf(boxes.get(id)), ...moved({ x: at?.x ?? 0, y: at?.y ?? 0 }, corner) });
    }
    for (const link of level.links) {
      const points = routes.get(link.edge.id) ?? [];
      if (points.length > 0) crossings.addMiddle(link.edge.id, points);
    }
    for (const line of blocks[index]?.lines ?? []) {
      const out = line.side === 'source';
      const box = boxes.get(line.child) ?? { ...corner, width: 0, height: 0 };
      const card = { x: out ? box.x + box.width : box.x, y: box.y + crossings.heightAt(line) };
      const way = routes.get(line.key) ?? [card];
      const start = out ? way : [...way].reverse();
      const beside = { x: corner.x + (out ? (blocks[index]?.width ?? 0) : 0), y: start.at(-1)?.y ?? card.y };
      const turn = detours.get(line.key);
      const lane = turn === undefined ? null : moved(turn, origin);
      const side = { x: out === line.inside ? 0 : width, y: lane?.y ?? beside.y };
      crossings.addLeg(plate ?? '', line, [...start, beside, ...(lane === null ? [] : [{ x: lane.x, y: beside.y }, lane]), side]);
    }
  });
  if (plate !== null) boxes.set(plate, { x: 0, y: 0, width, height: size.height + PLATE_PADDING.top + PLATE_PADDING.side });
}

/**
 * The linked groups of one level, each laid out for itself; `arrange` places them, so where ELK puts them is ignored.
 * A line to the plate's side ends at a point beside its group, so ELK routes it clear of the cards and the other lines.
 */
function elkLevel(groups: MapGroup[], links: LevelLink[], lines: Line[], boxes: Map<string, Box>, crossings: Crossings): ElkNode {
  return {
    id: 'level',
    layoutOptions: { 'elk.algorithm': 'box' },
    children: groups.map(({ ids, chain }, index): ElkNode => {
      const ports = new Map<string, ElkPort[]>(ids.map((id) => [id, []]));
      const edges = links
        .filter((link) => ids.includes(link.from))
        .map((link) => ({
          id: link.edge.id,
          sources: [crossings.port(link.source, ports)],
          targets: [crossings.port(link.target, ports)],
          layoutOptions: {
            // A related link never turns a blocking one around.
            'elk.layered.priority.direction': link.blocks ? '10' : '0',
            // The chain stays one straight row, however many others pull at its cards.
            'elk.layered.priority.straightness': chain[chain.indexOf(link.from) + 1] === link.to ? '1000' : '0',
          },
        }));
      const own = lines.filter((line) => ids.includes(line.child));
      const besides = own.map((line, place): ElkNode => ({
        id: `beside:${line.key}`,
        width: 0,
        height: 0,
        layoutOptions: {
          'elk.position': `(0,${String(ids.length + place)})`,
          'elk.layered.layering.layerConstraint': line.side === 'source' ? 'LAST_SEPARATE' : 'FIRST_SEPARATE',
        },
      }));
      const ways = own.map((line) => {
        const [card, beside] = [crossings.port(line, ports), `beside:${line.key}`];
        return { id: line.key, sources: [line.side === 'source' ? card : beside], targets: [line.side === 'source' ? beside : card] };
      });
      return {
        id: `group:${String(index)}`,
        layoutOptions: LAYERED,
        children: [...ids.map((id, place): ElkNode => {
          const cardPorts = ports.get(id) ?? [];
          return {
            id,
            ...sizeOf(boxes.get(id)),
            ports: cardPorts,
            layoutOptions: { 'elk.position': `(0,${String(place)})`, ...(cardPorts.length > 0 ? { 'elk.portConstraints': 'FIXED_POS' } : {}) },
          };
        }), ...besides],
        edges: [...edges, ...ways],
      };
    }),
  };
}

function sizeOf(box: Partial<Size> | undefined): Size {
  return { width: box?.width ?? 0, height: box?.height ?? 0 };
}

function moved(point: XYPosition, by: XYPosition): XYPosition {
  return { x: point.x + by.x, y: point.y + by.y };
}

function pointsOf(edge: ElkExtendedEdge): XYPosition[] {
  return (edge.sections ?? [])
    .flatMap((section) => [section.startPoint, ...(section.bendPoints ?? []), section.endPoint])
    .map(({ x, y }) => ({ x: whole(x), y: whole(y) }));
}

/** ELK's sums drift by a hair, which would leave straight lines aslant. */
const whole = (value: number) => Math.round(value * 100) / 100;
