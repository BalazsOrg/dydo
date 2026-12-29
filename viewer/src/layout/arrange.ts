import type { XYPosition } from '@xyflow/react';

export interface Size {
  width: number;
  height: number;
}

/** A node's box, placed from its plate's corner, or from the map's at top level. */
export type Box = XYPosition & Size;

/** A line between a group and a side of the plate it is in: out on the right of the group, in on its left. */
export interface PlateLine {
  key: string;
  side: 'source' | 'target';
  /** It joins the plate itself, so it turns back: a line out meets the plate's left side, a line in its right. */
  inside: boolean;
}

export interface Block extends Size {
  lines: PlateLine[];
}

/** A lane beside the group's column and one above its row, for a line that cannot run straight to the plate's side. */
export interface Detour {
  x: number;
  y: number;
}

export interface Arrangement {
  /** Each group's corner: the mainline's first, then the others' in their order. */
  places: XYPosition[];
  /** By line; one that is missing runs straight. */
  detours: Map<string, Detour>;
  size: Size;
}

/** Between two groups; wider than the gaps inside one, so a group reads as one. */
const GAP = { x: 56, y: 36 } as const;
/** From a card to the lane beside it, and from one lane to the next. */
const LANE = 8;
const STEP = 6;
/** A plate's side padding has room for this many lanes. */
const SIDE_LANES = 2;
/** A row of groups may grow this wide, or this many times as wide as the level is tall, before groups share a column. */
const ROW = 1200;
const ASPECT = 1.7;

/**
 * Places one level's groups by map order: the mainline is the top row; the rest go below it in columns, oldest
 * left, so no group ever stands right of a newer one. A column holds one group until the row grows too wide. Each
 * line that has to pass other groups gets lanes of its own, and the gaps grow with them.
 */
export function arrange(mainline: Block | null, rest: Block[]): Arrangement {
  const columns = fill(rest, mainline);
  const detours = new Map<string, Detour>();
  const turning = (block: Block, side: PlateLine['side'], straight: boolean) => block.lines.filter((line) => line.side === side && (line.inside || !straight));
  const sides = (column: Block[], first: boolean, last: boolean) => ({
    left: column.flatMap((block) => turning(block, 'target', first)),
    right: column.flatMap((block) => turning(block, 'source', last)),
  });
  const top = sides(mainline === null ? [] : [mainline], true, true);
  const below = columns.map((column, index) => sides(column, index === 0, index === columns.length - 1));

  const margin = (lines: PlateLine[]) => Math.max(0, lines.length - SIDE_LANES) * STEP;
  const left = Math.max(margin(top.left), margin(below[0]?.left ?? []));
  const above = rowLanes([...top.left, ...top.right]);
  const between = rowLanes(below.flatMap((column) => [...column.left, ...column.right]));
  const first = mainline === null ? between : above;
  // The lanes above the first row stay within the arrangement, so clear of what the plate shows above it.
  const mainlineTop = first.size === 0 ? 0 : LANE + (first.size - 1) * STEP;
  const restTop = mainline === null ? mainlineTop : mainlineTop + mainline.height + Math.max(GAP.y, 2 * LANE + between.size * STEP);

  const places: XYPosition[] = [];
  let [width, height] = [0, 0];
  const place = (column: Block[], lines: ReturnType<typeof sides>, x: number, y: number, lanes: Map<string, number>) => {
    lines.left.forEach((line, index) => detours.set(line.key, { x: x - LANE - index * STEP, y: y - LANE - (lanes.get(lane(line)) ?? 0) * STEP }));
    lines.right.forEach((line, index) => detours.set(line.key, { x: x + widest(column) + LANE + index * STEP, y: y - LANE - (lanes.get(lane(line)) ?? 0) * STEP }));
    let down = y;
    for (const block of column) {
      places.push({ x, y: down });
      height = Math.max(height, down + block.height);
      down += block.height + GAP.y;
    }
    width = Math.max(width, x + widest(column) + margin(lines.right));
  };

  if (mainline !== null) place([mainline], top, left, mainlineTop, above);
  let x = left;
  columns.forEach((column, index) => {
    const lines = below[index] ?? { left: [], right: [] };
    place(column, lines, x, restTop, between);
    x += widest(column) + Math.max(GAP.x, 2 * LANE + (lines.right.length + (below[index + 1]?.left.length ?? 0)) * STEP);
  });
  return { places, detours, size: { width, height } };
}

/** The groups in columns, as few in each as keep the row from growing too wide; the mainline may be wider still. */
function fill(groups: Block[], mainline: Block | null): Block[][] {
  const top = mainline === null ? 0 : mainline.height + GAP.y;
  for (let limit = 0; ; limit += GAP.y) {
    const columns: Block[][] = [];
    for (const group of groups) {
      const last = columns.at(-1);
      if (last !== undefined && heightOf(last) + GAP.y + group.height <= limit) last.push(group);
      else columns.push([group]);
    }
    const width = columns.reduce((sum, column) => sum + widest(column) + GAP.x, -GAP.x);
    if (columns.length <= 1 || width <= Math.max(ROW, mainline?.width ?? 0, ASPECT * (top + tallest(columns)))) return columns;
  }
}

const widest = (column: Size[]) => Math.max(...column.map((group) => group.width));

const tallest = (columns: Size[][]) => Math.max(...columns.map(heightOf));

const heightOf = (column: Size[]) => column.reduce((sum, group) => sum + group.height + GAP.y, -GAP.y);
/** The lanes above one row, by what they carry. */
function rowLanes(lines: PlateLine[]): Map<string, number> {
  return new Map([...new Set(lines.map(lane))].map((key, index) => [key, index]));
}
/** Lines that join the plate itself all end at one point of it, so they share a lane. */
function lane(line: PlateLine): string {
  return line.inside ? line.side : line.key;
}
