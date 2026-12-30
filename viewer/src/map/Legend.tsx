import { useState } from 'react';
import { EDGE_COLORS } from '../layout/toFlow';
import { Chevron } from '../ui/Chevron';
import { StageCount } from './StageCount';

/** Kept for the next visit, like the theme. */
const LEGEND_KEY = 'dydo-map-legend';

/** Starts folded, as it lies over the map, and stays as the reader left it. */
export function Legend() {
  const [open, setOpen] = useState(wasOpen);
  const keep = (next: boolean) => {
    if (next === open) return;
    setOpen(next);
    try {
      localStorage.setItem(LEGEND_KEY, next ? 'open' : 'closed');
    } catch {
      return;
    }
  };
  return (
    <details className="legend" aria-label="Legend" open={open} onToggle={(event) => keep(event.currentTarget.open)}>
      <summary>
        <span>Legend</span>
        <Chevron open={open} />
      </summary>
      <LegendLine color={EDGE_COLORS.blocks} label="blocks (arrow points at the blocked ticket)" arrow />
      <LegendLine color={EDGE_COLORS.muted} label="resolved blocker" arrow />
      <LegendLine color={EDGE_COLORS.related} label="related" dashed />
      <div className="legend-row">
        <span className="legend-swatch pickable-swatch" /> <span className="line">pickable</span>
      </div>
      <div className="legend-row">
        <span className="legend-swatch external-swatch" /> <span className="line">ticket outside this map</span>
      </div>
      <div className="legend-row">
        <span className="legend-swatch chain-swatch">⛓</span> <span className="line">open blocker without an arrow</span>
      </div>
      <div className="legend-row">
        <span className="legend-swatch chain-swatch">✓</span> <span className="line">its blocker is closed and off this map</span>
      </div>
      <div className="legend-row">
        <span className="legend-swatch due overdue">Due</span> <span className="line">open and past its due date</span>
      </div>
      <div className="legend-row legend-stages">
        <StageCount stage="closed">closed</StageCount>
        <StageCount stage="review">in review</StageCount>
        <StageCount stage="running">in progress</StageCount>
        <StageCount stage="waiting">not started</StageCount>
      </div>
    </details>
  );
}

/** Blocked storage throws on any access; it reads as folded. */
function wasOpen(): boolean {
  try {
    return localStorage.getItem(LEGEND_KEY) === 'open';
  } catch {
    return false;
  }
}

function LegendLine({ color, label, arrow = false, dashed = false }: { color: string; label: string; arrow?: boolean; dashed?: boolean }) {
  return (
    <div className="legend-row">
      <svg width="34" height="10" aria-hidden="true">
        <line x1="1" y1="5" x2={arrow ? 26 : 33} y2="5" stroke={color} strokeWidth="2" {...(dashed ? { strokeDasharray: '5 3' } : {})} />
        {arrow && <path d="M26 1 L33 5 L26 9 z" fill={color} />}
      </svg>
      <span className="line">{label}</span>
    </div>
  );
}
