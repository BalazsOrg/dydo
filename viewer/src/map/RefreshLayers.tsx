import { createContext, useContext, useState, type ReactNode } from 'react';
import type { MapNode } from '../graph/mapModel';
import type { Cascade, NodeMark } from './cascade';

export const CascadeContext = createContext<Cascade | null>(null);

interface RefreshLayersProps {
  id: string;
  ring: string;
  region: 'card' | { header: number };
  drawOld: (previous: MapNode) => ReactNode;
}

export function RefreshLayers({ id, ring, region, drawOld }: RefreshLayersProps) {
  const mark = useContext(CascadeContext)?.nodes.get(id);
  const [faded, setFaded] = useState<NodeMark | null>(null);
  if (mark === undefined || mark.kind === 'removed') return null;
  return (
    <>
      {mark.kind === 'changed' && mark.previous !== null && faded !== mark && (
        <div className="refresh-ghost" aria-hidden="true" inert onAnimationEnd={(event) => {
            if (event.target === event.currentTarget) setFaded(mark);
          }}
        >
          {drawOld(mark.previous)}
        </div>
      )}
      <div
        className={`refresh-ring refresh-${region === 'card' ? 'card' : 'header'}`}
        style={{ '--ring': ring, ...(region === 'card' ? {} : { '--header': `${String(region.header)}px` }) } as React.CSSProperties}
        aria-hidden="true"
      />
    </>
  );
}
