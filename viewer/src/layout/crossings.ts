import type { XYPosition } from '@xyflow/react';
import type { EdgeEnd, LevelLink, MapModel } from '../graph/mapModel';
import type { Box, PlateLine } from './arrange';

/** Part of an edge's route, measured from the corner of the plate it runs in, or from the map's. */
interface Leg {
  plate: string | null;
  points: XYPosition[];
}

/**
 * The routes of all edges. ELK routes each edge on the level that has both its ends; an end in an expanded plate is
 * reached by one leg through that plate.
 */
export class Crossings {
  private readonly boxes: ReadonlyMap<string, Box>;
  private readonly middleHeights: ReadonlyMap<string, number>;
  private readonly expanded: ReadonlySet<string | null>;
  /** The plate whose level each edge is routed on. */
  private readonly plateOf: ReadonlyMap<string, string | null>;
  private readonly links: LevelLink[];
  /** Each edge's middle, as ELK routed it, and each line's leg, from its card to the plate's side. */
  private readonly middles = new Map<string, Leg>();
  private readonly legs = new Map<string, Leg>();

  /** @param boxes Each node's box as it stands; at this point, every plate's is its header. */
  constructor({ levels }: MapModel, boxes: ReadonlyMap<string, Box>) {
    this.boxes = boxes;
    this.middleHeights = new Map([...boxes].map(([id, { height }]) => [id, height / 2]));
    this.expanded = new Set(levels.map(({ plate }) => plate));
    this.plateOf = new Map(levels.flatMap(({ plate, links }) => links.map((link) => [link.edge.id, plate])));
    this.links = levels.flatMap(({ links }) => links);
  }

  /** The lines between the cards in this plate and its sides. */
  linesIn(plate: string): PlateLine[] {
    return this.links
      .flatMap(({ source, target }) => [source, target])
      .filter((end) => around(end) === plate)
      .map((end) => ({ key: keyOf(end), side: end.side, child: end.path.at(-1) ?? '' }));
  }

  /** How far down its card a line meets it: where it comes out of an expanded plate, beside that plate's header, or at a card's middle. */
  heightAt({ child, key }: Pick<PlateLine, 'child' | 'key'>): number {
    return this.comesOut(child, key) ?? this.middleOf(child);
  }

  /** How far down an expanded plate the line comes out of it, or undefined where it ends at the card itself. */
  comesOut(card: string, key: string): number | undefined {
    return this.legs.get(`${card} ${key}`)?.points.at(-1)?.y;
  }

  /** The middle of a card, or of an expanded plate's header, clear of the edges to its children. */
  middleOf(card: string): number {
    return this.middleHeights.get(card) ?? 0;
  }

  isExpanded(card: string): boolean {
    return this.expanded.has(card);
  }

  addMiddle(edge: string, points: XYPosition[]): void {
    this.middles.set(edge, { plate: this.plateOf.get(edge) ?? null, points });
  }

  addLeg(plate: string, line: PlateLine, points: XYPosition[]): void {
    this.legs.set(`${plate} ${line.key}`, { plate, points });
  }

  /** Every routed edge's bend points on the map, once every level is laid out. */
  routes(): Map<string, XYPosition[]> {
    return new Map(
      this.links.map(({ edge: { id }, source, target }) => [
        id,
        straightened([...this.legOf(source), ...this.onMap(this.middles.get(id)), ...this.legOf(target).toReversed()]),
      ]),
    );
  }

  /** The way from an end's own node out through the plate around it, on the map. */
  private legOf(end: EdgeEnd): XYPosition[] {
    return this.onMap(this.legs.get(`${around(end) ?? ''} ${keyOf(end)}`));
  }

  private onMap(leg: Leg | undefined): XYPosition[] {
    const { x, y } = this.boxes.get(leg?.plate ?? '') ?? { x: 0, y: 0 };
    return leg?.points.map((point) => ({ x: point.x + x, y: point.y + y })) ?? [];
  }
}

/** The plate an end is reached through, if it is in one. */
function around({ path }: EdgeEnd): string | null {
  return path.at(-2) ?? null;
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
