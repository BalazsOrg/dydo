import type { XYPosition } from '@xyflow/react';
import type { ElkPort } from 'elkjs/lib/elk-api';
import type { EdgeEnd, MapModel } from '../graph/mapModel';
import type { Box, PlateLine } from './arrange';

/** One end of an edge on its way through a plate. No two share one, so a reader can tell which ticket blocks which. */
export interface Line extends PlateLine {
  /** The card of the plate's level that the line comes from or goes to: the edge's own node, or the plate that holds it. */
  child: string;
}

/** Part of an edge's route, measured from the corner of the plate it runs in. */
interface Leg {
  plate: string | null;
  points: XYPosition[];
}

/**
 * The routes of all edges. ELK routes each edge on the level that has both its ends; an end that is deeper is
 * reached by one leg through each plate around it.
 */
export class Crossings {
  private readonly boxes: ReadonlyMap<string, Box>;
  /** The middle of each card, or of an expanded plate's header, clear of the edges to its children. */
  private readonly middleOf: ReadonlyMap<string, number>;
  private readonly expanded: ReadonlySet<string | null>;
  /** The plate each node is in, and the one whose level each edge is routed on. */
  private readonly plateOf = new Map<string, string | null>();
  /** Every end that sits in a plate below the level where its edge is routed. */
  private readonly deep: EdgeEnd[];
  private readonly inside: ReadonlySet<EdgeEnd>;
  /** Each edge's middle, as ELK routed it, and each line's leg, from its card to the plate's side. */
  private readonly middles = new Map<string, Leg>();
  private readonly legs = new Map<string, Leg>();

  /** @param boxes Each node's box as it stands; at this point, every plate's is its header. */
  constructor({ nodes, levels, inside }: MapModel, boxes: ReadonlyMap<string, Box>) {
    this.boxes = boxes;
    this.middleOf = new Map([...boxes].map(([id, { height }]) => [id, height / 2]));
    this.expanded = new Set(levels.map(({ plate }) => plate));
    this.inside = new Set(inside);
    nodes.forEach((node) => this.plateOf.set(node.id, node.parentId));
    levels.forEach(({ plate, links }) => links.forEach((link) => this.plateOf.set(link.edge.id, plate)));
    const ends = levels.flatMap(({ links }) => links.flatMap((link) => [link.source, link.target]));
    this.deep = [...ends.filter(({ path }) => path.length > 1), ...inside];
  }

  /** The lines between the cards in this plate and its sides. */
  linesIn(plate: string): Line[] {
    return this.deep
      .filter((end) => around(end).includes(plate))
      .map((end) => ({
        key: keyOf(end),
        side: end.side,
        inside: this.inside.has(end) && end.path[0] === plate,
        child: end.path[end.path.indexOf(plate) + 1] ?? '',
      }));
  }

  /** How far down its card a line meets it: where it comes out of an expanded plate, beside that plate's header, or at a card's middle. */
  heightAt({ child, key }: Pick<Line, 'child' | 'key'>): number {
    return this.legs.get(`${child} ${key}`)?.points.at(-1)?.y ?? this.middleOf.get(child) ?? 0;
  }

  /** What ELK joins an end of an edge or a line to: the card, or a port of an expanded plate, one for each line out of it. */
  port(end: EdgeEnd | Line, ports: Map<string, ElkPort[]>): string {
    const { child, key, side } = 'path' in end ? { child: end.path[0] ?? '', key: keyOf(end), side: end.side } : end;
    const own = ports.get(child);
    const box = this.boxes.get(child);
    if (own === undefined || box === undefined || !this.expanded.has(child)) return child;
    const y = this.heightAt({ child, key });
    const port = `${child}:${side}:${String(y)}`;
    if (!own.some((known) => known.id === port)) {
      const [x, elkSide] = side === 'source' ? [box.width, 'EAST'] : [0, 'WEST'];
      own.push({ id: port, x, y, width: 0, height: 0, layoutOptions: { 'elk.port.side': elkSide } });
    }
    return port;
  }

  addMiddle(edge: string, points: XYPosition[]): void {
    this.middles.set(edge, { plate: this.plateOf.get(edge) ?? null, points });
  }

  addLeg(plate: string, line: Line, points: XYPosition[]): void {
    this.legs.set(`${plate} ${line.key}`, { plate, points });
  }

  /** Every routed edge's bend points on the map, once every level is laid out. */
  routes(): Map<string, XYPosition[]> {
    const legs = new Map(this.deep.map((end) => [keyOf(end), this.legsOf(end)]));
    return new Map(
      [...this.middles.keys(), ...[...this.inside].map((end) => end.edge)].map((edge) => {
        const middle = this.middles.get(edge);
        const out = legs.get(keyOf({ side: 'source', edge })) ?? [];
        const into = legs.get(keyOf({ side: 'target', edge })) ?? [];
        return [edge, straightened([...out, ...(middle === undefined ? [] : this.onMap(middle)), ...into.toReversed()])];
      }),
    );
  }

  /** The way from an end's own node out through every plate around it, on the map. */
  private legsOf(end: EdgeEnd): XYPosition[] {
    return around(end).toReversed().flatMap((plate) => {
      const leg = this.legs.get(`${plate} ${keyOf(end)}`);
      return leg === undefined ? [] : this.onMap(leg);
    });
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

/** The plates an end is reached through, outermost first. */
function around({ path }: EdgeEnd): string[] {
  return path.slice(0, -1);
}

function keyOf({ side, edge }: Pick<EdgeEnd, 'side' | 'edge'>): string {
  return `${side} ${edge}`;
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
