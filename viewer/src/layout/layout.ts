import ELK from 'elkjs/lib/elk-api';
import elkWorkerUrl from 'elkjs/lib/elk-worker.min.js?url';
import type { ELK as Elk, ElkExtendedEdge } from 'elkjs/lib/elk-api';
import type { XYPosition } from '@xyflow/react';
import type { MapLevel, MapModel } from '../graph/mapModel';
import type { MapGroup } from '../graph/mapOrder';
import { arrange, block, type Block, type Box, type Size } from './arrange';
import { cardSize } from './cardSize';
import { edgeOf } from './chainRow';
import { Crossings } from './crossings';
import { elkLevel } from './elkLevel';
import { toFlow, type MapFlow } from './toFlow';

/** Around the sub-issues of an expanded plate, whose header is above them. */
const PLATE_PADDING = { top: 14, side: 18 } as const;
/** Above each group is the day of its first ticket. */
const DAY = 26;

/** ELK runs in a Web Worker so a large layout never blocks the page. */
export function createElk(): Elk {
  return new ELK({ workerFactory: () => new Worker(elkWorkerUrl) });
}

/** Where a group has been put, by the ticket that dates it, from its plate's corner. */
export interface Dated extends XYPosition {
  first: string;
  /** Its tickets are linked, so they need not all be from that day. */
  linked: boolean;
  plate: string | null;
}

/** A group with its cards and lines placed from its own corner. */
interface Shape extends Block {
  cards: ReadonlyMap<string, XYPosition>;
  routes: ReadonlyMap<string, XYPosition[]>;
}

/**
 * Lays out the expanded plates and then the level they stand on by the same steps, as a plate is as big as what it
 * holds: ELK puts each group's blockers left of what they block, and `arrange` places the groups.
 */
export async function layoutMap(elk: Elk, model: MapModel): Promise<MapFlow> {
  const boxes = new Map<string, Box>(model.nodes.map((node) => [node.id, { x: 0, y: 0, ...cardSize(node) }]));
  const ages = new Map(model.nodes.map((node) => [node.id, Date.parse(node.issue.createdAt)]));
  const crossings = new Crossings(model, boxes);
  const days: Dated[] = [];
  for (const level of model.levels) days.push(...(await layoutLevel(elk, level, boxes, crossings, ages)));
  return toFlow(model, boxes, crossings.routes(), days);
}

async function layoutLevel(elk: Elk, level: MapLevel, boxes: Map<string, Box>, crossings: Crossings, ages: ReadonlyMap<string, number>): Promise<Dated[]> {
  const { plate, order } = level;
  const groups = [...(order.mainline === null ? [] : [order.mainline]), ...order.rest];
  const linked = groups.filter((group) => group.ids.length > 1 && !group.loose);
  const lines = plate === null ? [] : crossings.linesIn(plate);
  const laidOut = linked.length === 0 ? [] : ((await elk.layout(elkLevel({ ...level, lines, boxes, crossings }, linked))).children ?? []);
  const linkedShapes = new Map(linked.map((group, index) => [group, laidOut[index]]));

  const shapeOf = (group: MapGroup): Shape => {
    const own = lines.filter((line) => group.ids.includes(line.child));
    if (group.loose) {
      const { places, ...size } = block(group.ids.map((id) => sizeOf(boxes.get(id))));
      return { width: size.width, height: size.height + DAY, lines: own, cards: new Map(group.ids.map((id, place) => [id, below(places[place])])), routes: new Map() };
    }
    const shape = linkedShapes.get(group);
    const size = sizeOf(shape ?? boxes.get(group.ids[0] ?? ''));
    const routes = new Map<string, XYPosition[]>();
    for (const edge of shape?.edges ?? []) routes.set(edgeOf(edge.id), [...(routes.get(edgeOf(edge.id)) ?? []), ...pointsOf(edge).map(below)]);
    const placed = new Map(shape?.children?.map((child) => [child.id, child]));
    return { width: size.width, height: size.height + DAY, lines: own, cards: new Map(group.ids.map((id) => [id, below(placed.get(id))])), routes };
  };
  const shapes = groups.map(shapeOf);
  const { places, detours, size } = arrange(order.mainline === null ? null : (shapes[0] ?? null), order.mainline === null ? shapes : shapes.slice(1));
  // Until its own level is laid out, a plate's box is its header.
  const top = sizeOf(boxes.get(plate ?? '')).height + PLATE_PADDING.top;
  const origin = plate === null ? { x: 0, y: 0 } : { x: PLATE_PADDING.side, y: top };
  const width = size.width + 2 * PLATE_PADDING.side;

  const days = groups.map((group, index): Dated => {
    const corner = moved(places[index] ?? { x: 0, y: 0 }, origin);
    const shape = shapes[index];
    for (const [id, at] of shape?.cards ?? []) boxes.set(id, { ...sizeOf(boxes.get(id)), ...moved(at, corner) });
    const routes = new Map([...(shape?.routes ?? [])].map(([edge, points]) => [edge, points.map((point) => moved(point, corner))]));
    for (const link of level.links) {
      const points = routes.get(link.edge.id) ?? [];
      if (points.length > 0) crossings.addMiddle(link.edge.id, points);
    }
    for (const line of shape?.lines ?? []) {
      const out = line.side === 'source';
      const box = boxes.get(line.child) ?? { ...corner, width: 0, height: 0 };
      const card = { x: out ? box.x + box.width : box.x, y: box.y + crossings.heightAt(line) };
      const way = routes.get(line.key) ?? [card];
      const start = out ? way : [...way].reverse();
      const beside = { x: corner.x + (out ? (shape?.width ?? 0) : 0), y: start.at(-1)?.y ?? card.y };
      const turn = detours.get(line.key);
      const lane = turn === undefined ? null : moved(turn, origin);
      const side = { x: out ? width : 0, y: lane?.y ?? beside.y };
      crossings.addLeg(plate ?? '', line, [...start, beside, ...(lane === null ? [] : [{ x: lane.x, y: beside.y }, lane]), side]);
    }
    const first = [...group.ids].sort((a, b) => (ages.get(a) ?? 0) - (ages.get(b) ?? 0))[0] ?? '';
    return { first, linked: !group.loose, plate, ...corner };
  });
  if (plate !== null) boxes.set(plate, { x: 0, y: 0, width, height: size.height + top + PLATE_PADDING.side });
  return days;
}

function sizeOf(box: Partial<Size> | undefined): Size {
  return { width: box?.width ?? 0, height: box?.height ?? 0 };
}

/** A place in a group, which starts below its day. */
function below(at: Partial<XYPosition> | undefined): XYPosition {
  return { x: at?.x ?? 0, y: (at?.y ?? 0) + DAY };
}

function pointsOf(edge: ElkExtendedEdge): XYPosition[] {
  return (edge.sections ?? [])
    .flatMap((section) => [section.startPoint, ...(section.bendPoints ?? []), section.endPoint])
    .map(({ x, y }) => ({ x: whole(x), y: whole(y) }));
}

/** ELK's sums drift by a hair, which would leave straight lines aslant. */
const whole = (value: number) => Math.round(value * 100) / 100;

function moved(point: XYPosition, by: XYPosition): XYPosition {
  return { x: point.x + by.x, y: point.y + by.y };
}
