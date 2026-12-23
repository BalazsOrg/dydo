import type { XYPosition } from '@xyflow/react';
import type { ElkExtendedEdge, ElkPort } from 'elkjs/lib/elk-api';
import type { EdgeEnd, MapModel } from '../graph/mapModel';
import { LANE, type Box, type Size, type Slot } from './arrange';

/** Part of an edge's route, measured from the corner of the plate it runs in. */
interface Leg {
  plate: string | null;
  points: XYPosition[];
}

/**
 * The routes of all edges. ELK routes each edge on the level that has both its ends; an end that is deeper is
 * reached through its plates here, along the lanes `arrange` keeps free between groups.
 */
export class Crossings {
  private readonly boxes: ReadonlyMap<string, Box>;
  /** Where an edge of an expanded plate itself meets it: at the middle of its header, clear of the edges to its children. */
  private readonly headerMiddle: ReadonlyMap<string, number>;
  /** The plate each node is in, and the one whose level each edge is routed on. */
  private readonly plateOf = new Map<string, string | null>();
  /** Every end that sits in a plate below the level where its edge is routed. */
  private readonly deep: EdgeEnd[];
  private readonly inside: ReadonlySet<EdgeEnd>;
  /** Each edge's middle, as ELK routed it, and the legs of its ends, the outermost last. */
  private readonly middles = new Map<string, Leg>();
  private readonly legs = new Map<string, Leg[]>();

  /** @param boxes Each node's box as it stands; at this point, every plate's is its header. */
  constructor({ nodes, levels, inside }: MapModel, boxes: ReadonlyMap<string, Box>) {
    this.boxes = boxes;
    this.headerMiddle = new Map([...boxes].map(([id, { height }]) => [id, height / 2]));
    this.inside = new Set(inside);
    nodes.forEach((node) => this.plateOf.set(node.id, node.parentId));
    levels.forEach(({ plate, links }) => links.forEach((link) => this.plateOf.set(link.edge.id, plate)));
    const ends = levels.flatMap(({ links }) => links.flatMap((link) => [link.source, link.target]));
    this.deep = [...ends.filter(({ path }) => path.length > 1), ...inside];
  }

  /**
   * Brings every edge with an end inside this laid-out plate to the plate's side: out on the right, in on the left.
   * An edge between the plate and an issue inside it stays inside, and meets the plate's side from there.
   */
  leave(plate: string, size: Size, slotOf: ReadonlyMap<string, Slot>): void {
    for (const end of this.deep) {
      const child = end.path[end.path.indexOf(plate) + 1];
      const slot = slotOf.get(child ?? '');
      const box = this.boxes.get(child ?? '');
      if (!end.path.includes(plate) || child === undefined || slot === undefined || box === undefined) continue;
      const leaving = end.side === 'source';
      const start = { x: leaving ? box.x + box.width : box.x, y: box.y + this.heightAt(end, child) };
      const beside = leaving ? start.x + LANE : start.x - LANE;
      const lane = leaving ? slot.right : slot.left;
      const staysInside = this.inside.has(end) && end.path[0] === plate;
      const points = [
        start,
        { x: beside, y: start.y },
        { x: beside, y: slot.above },
        { x: lane, y: slot.above },
        { x: lane, y: slot.strip },
        { x: leaving === staysInside ? 0 : size.width, y: slot.strip },
      ];
      this.legs.set(legsKey(end), [...this.legsOf(end), { plate, points }]);
    }
  }

  /** What ELK joins this end to on its level: the card, or a port where the edge leaves the plate. */
  port(end: EdgeEnd, ports: Map<string, ElkPort[]>): string {
    const id = end.path[0] ?? '';
    const own = ports.get(id);
    const box = this.boxes.get(id);
    if (own === undefined || box === undefined || !this.deep.some(({ path }) => path[0] === id)) return id;
    const y = end.path.length > 1 ? this.heightAt(end, id) : (this.headerMiddle.get(id) ?? 0);
    const port = `${id}:${end.side}:${String(y)}`;
    if (!own.some((known) => known.id === port)) {
      const [x, side] = end.side === 'source' ? [box.width, 'EAST'] : [0, 'WEST'];
      own.push({ id: port, x, y, width: 0, height: 0, layoutOptions: { 'elk.port.side': side } });
    }
    return port;
  }

  addMiddle(edge: ElkExtendedEdge, slot: Slot): void {
    const points = (edge.sections ?? [])
      .flatMap((section) => [section.startPoint, ...(section.bendPoints ?? []), section.endPoint])
      .map((point) => ({ x: point.x + slot.x, y: point.y + slot.y }));
    if (points.length > 0) this.middles.set(edge.id, { plate: this.plateOf.get(edge.id) ?? null, points });
  }

  /** Every routed edge's bend points on the map, once every level is laid out. */
  routes(): Map<string, XYPosition[]> {
    return new Map(
      [...this.middles.keys(), ...[...this.inside].map((end) => end.edge)].map((edge) => {
        const middle = this.middles.get(edge);
        const out = this.legsOf({ edge, side: 'source' }).flatMap((leg) => this.onMap(leg));
        const into = this.legsOf({ edge, side: 'target' }).flatMap((leg) => this.onMap(leg)).reverse();
        return [edge, straightened([...out, ...(middle === undefined ? [] : this.onMap(middle)), ...into])];
      }),
    );
  }

  private legsOf(end: Pick<EdgeEnd, 'edge' | 'side'>): Leg[] {
    return this.legs.get(legsKey(end)) ?? [];
  }

  /** How far down a card or plate this end meets it: at its middle, or where the edge left the plate. */
  private heightAt(end: EdgeEnd, id: string): number {
    const leg = this.legsOf(end).find(({ plate }) => plate === id);
    return leg?.points.at(-1)?.y ?? (this.boxes.get(id)?.height ?? 0) / 2;
  }

  private onMap({ plate, points }: Leg): XYPosition[] {
    let x = 0;
    let y = 0;
    for (let up = plate; up !== null; up = this.plateOf.get(up) ?? null) {
      x += this.boxes.get(up)?.x ?? 0;
      y += this.boxes.get(up)?.y ?? 0;
    }
    return points.map((point) => ({ x: point.x + x, y: point.y + y }));
  }
}

function legsKey({ edge, side }: Pick<EdgeEnd, 'edge' | 'side'>): string {
  return `${side}:${edge}`;
}

/** The same route without points that repeat or lie on a straight run. */
function straightened(points: XYPosition[]): XYPosition[] {
  const kept: XYPosition[] = [];
  for (const point of points) {
    const last = kept.at(-1);
    const before = kept.at(-2);
    if (last?.x === point.x && last.y === point.y) continue;
    if (last !== undefined && before !== undefined && onOneLine(before, last, point)) kept.pop();
    kept.push(point);
  }
  return kept;
}

function onOneLine(a: XYPosition, b: XYPosition, c: XYPosition): boolean {
  return (a.x === b.x && b.x === c.x) || (a.y === b.y && b.y === c.y);
}
