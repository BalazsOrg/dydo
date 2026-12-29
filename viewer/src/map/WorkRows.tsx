import type { Part } from '../api/types';
import type { MapNode } from '../graph/mapModel';
import { hasChips, isRunning } from '../layout/cardSize';

const VERDICT_TONES: Partial<Record<string, string>> = { PASS: 'good', FAIL: 'bad' };

/** What runs on the ticket now, as `dydo survey board` says it, and the chips that ask for a look. */
export function WorkRows({ node }: { node: MapNode }) {
  const { issue, signals } = node;
  const now = issue.work?.now ?? [];
  const verdict = issue.work?.verdict ?? null;
  const outcome = verdict?.split(' ')[0] ?? '';
  return (
    <>
      {isRunning(node) && (
        <div className="card-now" title={now.map(named).join('\n')}>
          <span>now: {now.slice(0, 1).map(named)}</span>
          {now.length > 1 && <span className="more">+{now.length - 1}</span>}
        </div>
      )}
      {hasChips(node) && (
        <div className="card-chips">
          {verdict !== null && (
            <span className={`work-chip ${VERDICT_TONES[outcome] ?? ''}`} title={`Latest Review: ${verdict}`}>
              {outcome in VERDICT_TONES ? outcome : 'review ?'}
            </span>
          )}
          {signals.quiet.length > 0 && (
            <span className="work-chip warn" title={`In progress and quiet for 2 hours or more:\n${signals.quiet.map(named).join('\n')}`}>
              liveness
            </span>
          )}
          {signals.blockers.length > 0 && (
            <span className="work-chip outside" title={`Open blockers no arrow comes from:\n${signals.blockers.map(named).join('\n')}`}>
              ⛓ {signals.blockers[0]?.identifier}
              {signals.blockers.length > 1 && ` +${String(signals.blockers.length - 1)}`}
            </span>
          )}
          {signals.blocks.length > 0 && (
            <span className="work-chip outside passed" title={`It blocks a ticket it is inside of:\n${signals.blocks.map(named).join('\n')}`}>
              blocks {signals.blocks[0]?.identifier}
              {signals.blocks.length > 1 && ` +${String(signals.blocks.length - 1)}`}
            </span>
          )}
          {signals.passed.length > 0 && (
            <span className="work-chip outside passed" title={`Closed blockers that are not on this map:\n${signals.passed.map(named).join('\n')}`}>
              ✓ {signals.passed[0]?.identifier}
              {signals.passed.length > 1 && ` +${String(signals.passed.length - 1)}`}
            </span>
          )}
          {signals.shoulds > 0 && (
            <span className="work-chip" title="Open shoulds under this ticket">
              {signals.shoulds} should{signals.shoulds === 1 ? '' : 's'}
            </span>
          )}
        </div>
      )}
    </>
  );
}

function named({ identifier, title }: Part): string {
  return `${identifier} ${title}`;
}
