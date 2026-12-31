import type { XYPosition } from '@xyflow/react';
import type { EdgeEnd, LevelLink, MapModel } from '../graph/mapModel';
import type { Box, PlateLine } from './arrange';

interface Leg {
  plate: string | null;
  points: XYPosition[];
}

export class Crossings {
  private readonly boxes: ReadonlyMap<string, Box>;
  private readonly middleHeights: ReadonlyMap<string, number>;
  private readonly expanded: ReadonlySet<string | null>;
  private readonly plateOf: ReadonlyMap<string, string | null>;
  private readonly links: LevelLink[];
  private readonly middles = new Map<string, Leg>();
  private readonly legs = new Map<string, Leg>();

  constructor({ levels }: MapModel, boxes: ReadonlyMap<string, Box>) {
    this.boxes = boxes;
    this.middleHeights = new Map([...boxes].map(([id, { height }]) => [id, height / 2]));
    this.expanded = new Set(levels.map(({ plate }) => plate));
    this.plateOf = new Map(levels.flatMap(({ plate, links }) => links.map((link) => [link.edge.id, plate])));
    this.links = levels.flatMap(({ links }) => links);
  }

  linesIn(plate: string): PlateLine[] {
    return this.links
      .flatMap(({ source, target }) => [source, target])
      .filter((end) => around(end) === plate)
      .map((end) => ({ key: keyOf(end), side: end.side, child: end.path.at(-1) ?? '' }));
  }

  heightAt({ child, key }: Pick<PlateLine, 'child' | 'key'>): number {
    return this.comesOut(child, key) ?? this.middleOf(child);
  }

  comesOut(card: string, key: string): number | undefined {
    return this.legs.get(`${card} ${key}`)?.points.at(-1)?.y;
  }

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

  routes(): Map<string, XYPosition[]> {
    return new Map(
      this.links.map(({ edge: { id }, source, target }) => [
        id,
        straightened([...this.legOf(source), ...this.onMap(this.middles.get(id)), ...this.legOf(target).toReversed()]),
      ]),
    );
  }

  private legOf(end: EdgeEnd): XYPosition[] {
    return this.onMap(this.legs.get(`${around(end) ?? ''} ${keyOf(end)}`));
  }

  private onMap(leg: Leg | undefined): XYPosition[] {
    const { x, y } = this.boxes.get(leg?.plate ?? '') ?? { x: 0, y: 0 };
    return leg?.points.map((point) => ({ x: point.x + x, y: point.y + y })) ?? [];
  }
}

function around({ path }: EdgeEnd): string | null {
  return path.at(-2) ?? null;
}

function keyOf({ side, edge }: Pick<EdgeEnd, 'side' | 'edge'>): string {
  return `${side} ${edge}`;
}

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
