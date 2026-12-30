import type { ReactNode } from 'react';
import type { Stage } from '../graph/inside';

/** A number or a name of one stage, after a dot in the stage's colour. */
export function StageCount({ stage, children }: { stage: Stage; children: ReactNode }) {
  return (
    <span className={`stage-count stage-${stage}`}>
      <span>{children}</span>
    </span>
  );
}
