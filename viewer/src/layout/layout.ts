import ELK from 'elkjs/lib/elk-api';
import elkWorkerUrl from 'elkjs/lib/elk-worker.min.js?url';
import type { ELK as Elk, ElkExtendedEdge } from 'elkjs/lib/elk-api';
import type { XYPosition } from '@xyflow/react';
import type { MapLevel, MapModel } from '../graph/mapModel';
import { arrange, type Box, type Size } from './arrange';
import { cardSize } from './cardSize';
import { edgeOf } from './chainRow';
import { Crossings } from './crossings';
import { elkLevel } from './elkLevel';
import { toFlow, type MapFlow } from './toFlow';

/** Above the sub-issues of a plate, below its header, is room for the collapse pill. */
const PLATE_PADDING = { pill: 34, side: 18 } as const;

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

async function layoutLevel(elk: Elk, level: MapLevel, boxes: Map<string, Box>, crossings: Crossings): Promise<void> {
  const { plate, order } = level;
  const groups = [...(order.mainline === null ? [] : [order.mainline]), ...order.rest];
  const linked = groups.filter((group) => group.ids.length > 1);
  const lines = plate === null ? [] : crossings.linesIn(plate);
  const laidOut = linked.length === 0 ? [] : ((await elk.layout(elkLevel({ ...level, lines, boxes, crossings }, linked))).children ?? []);
  const shapes = new Map(linked.map((group, index) => [group, laidOut[index]]));

  const blocks = groups.map((group) => ({
    ...sizeOf(shapes.get(group) ?? boxes.get(group.ids[0] ?? '')),
    lines: lines.filter((line) => group.ids.includes(line.child)),
  }));
  const { places, detours, size } = arrange(order.mainline === null ? null : (blocks[0] ?? null), order.mainline === null ? blocks : blocks.slice(1));
  // Until its own level is laid out, a plate's box is its header.
  const top = sizeOf(boxes.get(plate ?? '')).height + PLATE_PADDING.pill;
  const origin = plate === null ? { x: 0, y: 0 } : { x: PLATE_PADDING.side, y: top };
  const width = size.width + 2 * PLATE_PADDING.side;
  groups.forEach((group, index) => {
    const corner = moved(places[index] ?? { x: 0, y: 0 }, origin);
    const placed = new Map(shapes.get(group)?.children?.map((child) => [child.id, child]));
    const routes = new Map<string, XYPosition[]>();
    for (const edge of shapes.get(group)?.edges ?? []) routes.set(edgeOf(edge.id), [...(routes.get(edgeOf(edge.id)) ?? []), ...pointsOf(edge).map((point) => moved(point, corner))]);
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
  if (plate !== null) boxes.set(plate, { x: 0, y: 0, width, height: size.height + top + PLATE_PADDING.side });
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
