import type { ReactNode } from 'react';
import type { Stage } from '../graph/inside';

export function StageCount({ stage, children }: { stage: Stage; children: ReactNode }) {
  return (
    <span className={`stage-count stage-${stage}`}>
      <span>{children}</span>
    </span>
  );
}
