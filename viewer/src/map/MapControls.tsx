import { ControlButton, Controls, useReactFlow, useStore } from '@xyflow/react';

const stroke = { fill: 'none', stroke: 'currentColor', strokeWidth: 1.75, strokeLinecap: 'round', strokeLinejoin: 'round' } as const;

/** React Flow's own zoom buttons, less the browser tooltips they come with. */
export function MapControls() {
  const { zoomIn, zoomOut, fitView } = useReactFlow();
  const furthestIn = useStore(({ transform, maxZoom }) => transform[2] >= maxZoom);
  const furthestOut = useStore(({ transform, minZoom }) => transform[2] <= minZoom);
  return (
    <Controls showZoom={false} showFitView={false} showInteractive={false} position="bottom-center" orientation="horizontal">
      <Control name="Zoom In" icon="M6 1.5v9M1.5 6h9" disabled={furthestIn} onClick={() => void zoomIn()} />
      <Control name="Zoom Out" icon="M1.5 6h9" disabled={furthestOut} onClick={() => void zoomOut()} />
      <Control name="Fit View" icon="M1.5 4V1.5H4M8 1.5h2.5V4M10.5 8v2.5H8M4 10.5H1.5V8" onClick={() => void fitView()} />
    </Controls>
  );
}

function Control({ name, icon, ...button }: { name: string; icon: string; disabled?: boolean; onClick: () => void }) {
  return (
    <ControlButton aria-label={name} data-tip={name} {...button}>
      <svg viewBox="0 0 12 12" aria-hidden="true">
        <path d={icon} {...stroke} />
      </svg>
    </ControlButton>
  );
}
