import type { XYPosition } from '@xyflow/react';

export interface Size {
  width: number;
  height: number;
}

export type Box = XYPosition & Size;

export interface PlateLine {
  key: string;
  side: 'source' | 'target';
  child: string;
}

export interface Block extends Size {
  lines: PlateLine[];
}

export interface Detour {
  x: number;
  y: number;
}

export interface Arrangement {
  places: XYPosition[];
  detours: Map<string, Detour>;
  size: Size;
}

const GAP = { x: 56, y: 36 } as const;
const LANE = 8;
const STEP = 6;
const SIDE_LANES = 2;
const ROW = 2800;
const ASPECT = 1.7;
const TALL = 1500;

export function arrange(mainline: Block | null, rest: Block[]): Arrangement {
  const columns = fill(rest, mainline);
  const detours = new Map<string, Detour>();
  const turning = (block: Block, side: PlateLine['side'], straight: boolean) => (straight ? [] : block.lines.filter((line) => line.side === side));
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
  const mainlineTop = first.size === 0 ? 0 : LANE + (first.size - 1) * STEP;
  const restTop = mainline === null ? mainlineTop : mainlineTop + mainline.height + Math.max(GAP.y, 2 * LANE + between.size * STEP);

  const places: XYPosition[] = [];
  let [width, height] = [0, 0];
  const place = (column: Block[], lines: ReturnType<typeof sides>, x: number, y: number, lanes: Map<string, number>) => {
    lines.left.forEach((line, index) => detours.set(line.key, { x: x - LANE - index * STEP, y: y - LANE - (lanes.get(line.key) ?? 0) * STEP }));
    lines.right.forEach((line, index) => detours.set(line.key, { x: x + widest(column) + LANE + index * STEP, y: y - LANE - (lanes.get(line.key) ?? 0) * STEP }));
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

export function block(cards: Size[]): Size & { places: XYPosition[] } {
  for (let across = Math.min(WIDE, cards.length); ; across += 1) {
    const places: XYPosition[] = [];
    let [x, tall] = [0, 0];
    for (let index = 0; index < across; index += 1) {
      const column = cards.slice(places.length, places.length + Math.ceil((cards.length - places.length) / (across - index)));
      let y = 0;
      for (const card of column) {
        places.push({ x, y });
        y += card.height + CARD_GAP;
      }
      tall = Math.max(tall, y - CARD_GAP);
      x += widest(column) + CARD_GAP;
    }
    if (tall <= TALL || across === cards.length) return { places, width: x - CARD_GAP, height: tall };
  }
}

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
    if (columns.length <= 1 || top + limit >= TALL || width <= Math.max(ROW, mainline?.width ?? 0, ASPECT * (top + tallest(columns)))) return columns;
  }
}

const widest = (column: Size[]) => Math.max(...column.map((group) => group.width));

const tallest = (columns: Size[][]) => Math.max(...columns.map(heightOf));

const heightOf = (column: Size[]) => column.reduce((sum, group) => sum + group.height + GAP.y, -GAP.y);

const WIDE = 4;
const CARD_GAP = 18;

function rowLanes(lines: PlateLine[]): Map<string, number> {
  return new Map(lines.map(({ key }, index) => [key, index]));
}
