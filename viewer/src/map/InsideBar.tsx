import type { Inside, Stage } from '../graph/inside';

const STAGES: [Stage, string][] = [
  ['closed', 'closed'],
  ['review', 'in review'],
  ['running', 'in progress'],
  ['waiting', 'not started'],
];

/**
 * How much inside a ticket is closed, in review, in progress and not started: a bar, and the numbers in its order. With
 * everything inside closed, an `open` ticket asks for a look.
 */
export function InsideBar({ inside, open }: { inside: Inside; open: boolean }) {
  const words = `${String(inside.total)} inside: ${inWords(inside)}`;
  const filled = STAGES.filter(([stage]) => inside[stage] > 0);
  return (
    <div className="inside" role="img" aria-label={words} title={words}>
      <div className="inside-bar">
        {filled.map(([stage]) => (
          <span key={stage} className={`stage-${stage}`} style={{ flexGrow: inside[stage] }} />
        ))}
      </div>
      <div className="inside-counts">
        {inside.closed === inside.total ? (
          <span className={open ? 'work-chip good' : 'stage-count stage-closed'}>
            {inside.total > 1 && 'all '}
            {inside.total} closed
          </span>
        ) : (
          filled.map(([stage]) => (
            <span key={stage} className={`stage-count stage-${stage}`}>
              {inside[stage]}
            </span>
          ))
        )}
      </div>
    </div>
  );
}

/** Such as `12 closed, 3 in progress`; nothing is said of a stage no ticket is in. */
export function inWords(counts: Pick<Inside, Stage>): string {
  return STAGES.filter(([stage]) => counts[stage] > 0).map(([stage, name]) => `${String(counts[stage])} ${name}`).join(', ');
}
