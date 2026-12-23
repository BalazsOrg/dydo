import ELK from 'elkjs/lib/elk-api';
import elkWorkerUrl from 'elkjs/lib/elk-worker.min.js?url';
import type { ELK as Elk, ElkNode, ElkPort } from 'elkjs/lib/elk-api';
import type { XYPosition } from '@xyflow/react';
import type { LevelLink, MapLevel, MapModel, MapNode } from '../graph/mapModel';
import type { MapGroup } from '../graph/mapOrder';
import { arrange, type Size, type Slot } from './arrange';
import { Crossings } from './crossings';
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

/** A node's box, placed from its plate's corner, or from the map's at top level. */
export type Box = XYPosition & Size;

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
  'elk.layered.compaction.postCompaction.strategy': 'EDGE_LENGTH',
  'elk.layered.spacing.nodeNodeBetweenLayers': '56',
  'elk.layered.spacing.edgeNodeBetweenLayers': '14',
  'elk.layered.spacing.edgeEdgeBetweenLayers': '6',
  'elk.spacing.nodeNode': '18',
  'elk.spacing.edgeNode': '16',
  'elk.spacing.edgeEdge': '8',
};

async function layoutLevel(elk: Elk, level: MapLevel, boxes: Map<string, Box>, crossings: Crossings): Promise<void> {
  const { mainline, rest } = level.order;
  const groups = [...(mainline === null ? [] : [mainline]), ...rest];
  const linked = groups.filter((group) => group.ids.length > 1);
  const laidOut = linked.length === 0 ? [] : ((await elk.layout(elkLevel(linked, level.links, boxes, crossings))).children ?? []);
  const shapes = new Map(linked.map((group, index) => [group, laidOut[index]]));

  const sizes = groups.map((group): Size => sizeOf(shapes.get(group) ?? boxes.get(group.ids[0] ?? '')));
  const { slots, size } = arrange(mainline === null ? null : (sizes[0] ?? null), mainline === null ? sizes : sizes.slice(1));
  const origin = level.plate === null ? { x: 0, y: 0 } : { x: PLATE_PADDING.side, y: PLATE_PADDING.top };
  const slotOf = new Map<string, Slot>();
  groups.forEach((group, index) => {
    const slot = moved(slots[index], origin);
    const placed = new Map(shapes.get(group)?.children?.map((child) => [child.id, child]));
    for (const id of group.ids) {
      const at = placed.get(id);
      boxes.set(id, { ...sizeOf(boxes.get(id)), x: slot.x + (at?.x ?? 0), y: slot.y + (at?.y ?? 0) });
      slotOf.set(id, slot);
    }
    for (const edge of shapes.get(group)?.edges ?? []) crossings.addMiddle(edge, slot);
  });
  if (level.plate === null) return;
  const plate = { width: size.width + 2 * PLATE_PADDING.side, height: size.height + PLATE_PADDING.top + PLATE_PADDING.side };
  boxes.set(level.plate, { x: 0, y: 0, ...plate });
  crossings.leave(level.plate, plate, slotOf);
}

/** The linked groups of one level, each laid out for itself; `arrange` places them, so where ELK puts them is ignored. */
function elkLevel(groups: MapGroup[], links: LevelLink[], boxes: Map<string, Box>, crossings: Crossings): ElkNode {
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
      return {
        id: `group:${String(index)}`,
        layoutOptions: LAYERED,
        children: ids.map((id, place): ElkNode => {
          const own = ports.get(id) ?? [];
          return {
            id,
            ...sizeOf(boxes.get(id)),
            ports: own,
            layoutOptions: { 'elk.position': `(0,${String(place)})`, ...(own.length > 0 ? { 'elk.portConstraints': 'FIXED_POS' } : {}) },
          };
        }),
        edges,
      };
    }),
  };
}

function sizeOf(box: Partial<Size> | undefined): Size {
  return { width: box?.width ?? 0, height: box?.height ?? 0 };
}

function moved(slot: Slot | undefined, by: XYPosition): Slot {
  if (slot === undefined) throw new Error('A group was given no place.');
  return { x: slot.x + by.x, left: slot.left + by.x, right: slot.right + by.x, y: slot.y + by.y, strip: slot.strip + by.y, above: slot.above + by.y };
}
