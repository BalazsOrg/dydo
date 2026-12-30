import { Background, BackgroundVariant, MiniMap, Panel, ReactFlow, useReactFlow, useStore, useStoreApi, ViewportPortal, type NodeMouseHandler } from '@xyflow/react';
import { useEffect, useMemo, useRef } from 'react';
import type { Issue } from '../api/types';
import type { Day, MapFlow, MapFlowNode } from '../layout/toFlow';
import { useTheme } from '../theme/useTheme';
import { statusPalette } from './colors';
import { TIMING, type Cascade, type EdgeMark, type NodeMark } from './cascade';
import { Legend } from './Legend';
import { MapActionsContext } from './MapActions';
import { MapControls } from './MapControls';
import { nodeTypes } from './nodes';
import { CascadeContext } from './RefreshLayers';
import { edgeTypes } from './RoutedEdge';

interface MapCanvasProps {
  flow: MapFlow;
  focus: string | null;
  /** Changes whenever the whole map should be fitted again, e.g. another ticket's map or Collapse all. */
  fitKey: string;
  /** Changes whenever the focus should be centred again on the layout it comes with, e.g. after a plate toggle moved it. */
  centreKey: number;
  /** The latest refresh's marks, or null when nothing is animating. */
  cascade: Cascade | null;
  onReady?: () => void;
  /** Called once the canvas draws this flow's nodes, an effect after they are handed down. */
  onDrawn: () => void;
  onFocus: (id: string) => void;
  onOpenExternal: (issue: Issue) => void;
  onOpenPlate: (id: string) => void;
  onTogglePlate: (id: string) => void;
}

export function MapCanvas({ flow, focus, fitKey, centreKey, cascade, onReady, onDrawn, onFocus, onOpenExternal, onOpenPlate, onTogglePlate }: MapCanvasProps) {
  const nodes = useMemo(
    () => flow.nodes.map((node) => ({ ...node, selected: node.id === focus, ...marked(cascade?.nodes.get(node.id)) })),
    [flow.nodes, focus, cascade],
  );
  const edges = useMemo(() => flow.edges.map((edge) => ({ ...edge, ...marked(cascade?.edges.get(edge.id)) })), [flow.edges, cascade]);
  const actions = useMemo(() => ({ openPlate: onOpenPlate, togglePlate: onTogglePlate }), [onOpenPlate, onTogglePlate]);
  const theme = useTheme();

  const onNodeClick: NodeMouseHandler<MapFlowNode> = (_event, node) => {
    const { issue, kind } = node.data.node;
    if (kind === 'external' && issue.project !== null) onOpenExternal(issue);
    else if (kind === 'plate') onOpenPlate(issue.id);
    else onFocus(issue.id);
  };

  return (
    <MapActionsContext.Provider value={actions}>
      <CascadeContext.Provider value={cascade}>
        <ReactFlow
          nodes={nodes}
          edges={edges}
          nodeTypes={nodeTypes}
          edgeTypes={edgeTypes}
          onNodeClick={onNodeClick}
          nodesDraggable={false}
          nodesConnectable={false}
          elementsSelectable={false}
          minZoom={0.05}
          maxZoom={2}
          colorMode={theme}
          className={cascade?.glide === true ? 'refresh-glide' : undefined}
          style={TIMING_PROPERTIES}
        >
          <Viewport nodes={nodes} focus={focus} fitKey={fitKey} centreKey={centreKey} onReady={onReady} />
          <Drawn nodes={nodes} onDrawn={onDrawn} />
          <Days days={flow.days} />
          {/* Graph paper: a faint line every 24 px under a stronger one every five cells. */}
          <Background id="minor" variant={BackgroundVariant.Lines} gap={24} color="var(--grid-minor)" />
          <Background id="major" variant={BackgroundVariant.Lines} gap={120} color="var(--grid-major)" />
          {/* Between the legend and the minimap, which fill the two corners. */}
          <MapControls />
          <MiniMap ariaLabel="" pannable zoomable nodeColor={(node: MapFlowNode) => statusPalette(node.data.node.issue.state.color, theme).frame} nodeStrokeWidth={0} />
          {/* QUIRK(React Flow): it names the minimap by an svg title, which browsers show as a tooltip; without one it still points here. */}
          <span id="react-flow__minimap-desc-1" hidden>
            Mini map
          </span>
          <Panel position="bottom-left">
            <Legend />
          </Panel>
        </ReactFlow>
      </CascadeContext.Provider>
    </MapActionsContext.Provider>
  );
}

const TIMING_PROPERTIES = Object.fromEntries(
  Object.entries(TIMING).map(([name, ms]) => [`--refresh-${name}`, `${String(ms)}ms`]),
) as React.CSSProperties;

/** A node's or link's part in a refresh, as a class and its turn in the cascade, for map.css. */
function marked(mark: NodeMark | EdgeMark | undefined): { className?: string; style?: React.CSSProperties } {
  if (mark === undefined) return {};
  const delay = mark.kind === 'removed' ? {} : { style: { '--refresh-delay': `${String(mark.delay)}ms` } as React.CSSProperties };
  return { className: `refresh-${mark.kind}`, ...delay };
}

const DAY_FORMAT = new Intl.DateTimeFormat('en-GB', { weekday: 'short', day: 'numeric', month: 'short' });

/** Fits the map on a new layout request, or shows its newest end when all of it would be too small, and centres the focused node whenever focus moves or a layout asks again. */
function Viewport({ nodes, focus, fitKey, centreKey, onReady }: ViewportProps) {
  const { fitView, getNodesBounds, setViewport } = useReactFlow();
  const store = useStoreApi();
  const fitted = useRef<{ key: string; ready: Promise<boolean> } | null>(null);
  const centred = useRef<{ id: string | null; key: number } | null>(null);

  useEffect(() => {
    let live = true;
    let frame = 0;
    const target = nodes.some((node) => node.id === focus) ? focus : null;
    if (nodes.length === 0) {
      // QUIRK(React Flow): a fit of no nodes waits until there are some, so on an empty map it never ends.
      fitted.current = null;
    } else if (fitted.current?.key !== fitKey) {
      centred.current = { id: target, key: centreKey };
      const { width, height } = store.getState();
      const all = getNodesBounds(nodes);
      const whole = Math.min(width / all.width, height / all.height);
      const zoom = Math.max(READABLE, Math.min(1, (height - 3 * MARGIN) / all.height));
      let fit: Promise<boolean>;
      if (!(whole < READABLE)) fit = fitView({ padding: { top: '48px', bottom: '24px', x: '24px' }, maxZoom: 1 });
      else if (target === null) {
        const left = all.x + all.width - (width - 2 * MARGIN) / zoom;
        const top = getNodesBounds(nodes.filter((node) => node.parentId === undefined && node.position.x >= left)).y;
        fit = setViewport({ x: MARGIN - left * zoom, y: 2 * MARGIN - top * zoom, zoom });
      }
      else fit = fitView({ nodes: [{ id: target }], maxZoom: 1, duration: 0 });
      fitted.current = { key: fitKey, ready: fit };
    } else if (target !== null && (centred.current?.id !== target || centred.current.key !== centreKey)) {
      centred.current = { id: target, key: centreKey };
      void fitView({ nodes: [{ id: target }], maxZoom: 1, minZoom: 0.6, duration: 300 });
    }
    void (fitted.current?.ready ?? Promise.resolve(false)).then(() => {
      if (live) frame = requestAnimationFrame(() => {
        frame = requestAnimationFrame(() => { if (live) onReady?.(); });
      });
    });
    return () => { live = false; cancelAnimationFrame(frame); };
  }, [nodes, focus, fitKey, centreKey, fitView, getNodesBounds, setViewport, store, onReady]);
  return null;
}

interface ViewportProps {
  nodes: MapFlowNode[];
  focus: string | null;
  fitKey: string;
  centreKey: number;
  onReady: (() => void) | undefined;
}

/** A card is still read at this zoom. */
const READABLE = 0.5;
const MARGIN = 24;

/** React Flow takes the nodes it is handed into its store, and draws them, only in an effect after that render. */
function Drawn({ nodes, onDrawn }: { nodes: MapFlowNode[]; onDrawn: () => void }) {
  const drawn = useStore((state) => state.nodes);
  useEffect(() => {
    if (drawn === nodes) onDrawn();
  }, [drawn, nodes, onDrawn]);
  return null;
}

/** The day each block of loose tickets was opened on, above the block. */
function Days({ days }: { days: Day[] }) {
  return (
    <ViewportPortal>
      {days.map(({ key, opened, x, y }) => (
        <time key={key} className="day" dateTime={opened} style={{ transform: `translate(${String(x)}px, ${String(y)}px)` }}>
          Opened {DAY_FORMAT.format(new Date(opened))}
        </time>
      ))}
    </ViewportPortal>
  );
}
