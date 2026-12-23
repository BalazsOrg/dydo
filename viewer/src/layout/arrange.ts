import type { XYPosition } from '@xyflow/react';

export interface Size {
  width: number;
  height: number;
}

/** A node's box, placed from its plate's corner, or from the map's at top level. */
export type Box = XYPosition & Size;

/** Where a group goes, and the lanes around it that no card stands in, for links that leave the plate. */
export interface Slot {
  x: number;
  y: number;
  /** The lane along the whole row of groups, reached from the plate's edge. */
  strip: number;
  /** The lanes left and right of the group's column. */
  left: number;
  right: number;
  /** The lane just above the group. */
  above: number;
}

/** Between two groups; wider than the gaps inside one, so a group reads as one. */
const GAP = { x: 56, y: 36 } as const;
/** A lane's distance from the cards beside it. */
export const LANE = 8;
/** A row of groups may grow this wide, or this many times as wide as the level is tall, before groups share a column. */
const ROW = 1200;
const ASPECT = 1.7;

/**
 * Places one level's groups by map order: the mainline is the top row; the rest go below it in columns, oldest
 * left, so no group ever stands right of a newer one. A column holds one group until the row grows too wide.
 */
export function arrange(mainline: Size | null, rest: Size[]): { slots: Slot[]; size: Size } {
  const slots: Slot[] = [];
  let top = 0;
  if (mainline !== null) {
    slots.push({ x: 0, y: 0, strip: -LANE, left: -LANE, right: mainline.width + LANE, above: -LANE });
    top = mainline.height + GAP.y;
  }

  const columns = fill(rest, top, mainline?.width ?? 0);
  let x = 0;
  for (const column of columns) {
    let y = top;
    for (const group of column) {
      slots.push({ x, y, strip: top - LANE, left: x - LANE, right: x + widest(column) + LANE, above: y - LANE });
      y += group.height + GAP.y;
    }
    x += widest(column) + GAP.x;
  }

  const width = Math.max(mainline?.width ?? 0, x - GAP.x);
  const height = Math.max(mainline?.height ?? 0, ...columns.map((column) => top + heightOf(column)));
  return { slots, size: { width, height } };
}

/** The groups in columns, as few in each as keep the row from growing too wide; the mainline may be wider still. */
function fill(groups: Size[], top: number, mainlineWidth: number): Size[][] {
  for (let limit = 0; ; limit += GAP.y) {
    const columns: Size[][] = [];
    for (const group of groups) {
      const last = columns.at(-1);
      if (last !== undefined && heightOf(last) + GAP.y + group.height <= limit) last.push(group);
      else columns.push([group]);
    }
    const width = columns.reduce((sum, column) => sum + widest(column) + GAP.x, -GAP.x);
    if (columns.length <= 1 || width <= Math.max(ROW, mainlineWidth, ASPECT * (top + tallest(columns)))) return columns;
  }
}

const widest = (column: Size[]) => Math.max(...column.map((group) => group.width));
const tallest = (columns: Size[][]) => Math.max(...columns.map(heightOf));
const heightOf = (column: Size[]) => column.reduce((sum, group) => sum + group.height + GAP.y, -GAP.y);
