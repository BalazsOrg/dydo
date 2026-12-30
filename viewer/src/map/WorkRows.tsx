import type { Part } from '../api/types';
import type { MapNode } from '../graph/mapModel';
import { hasChips, isRunning } from '../layout/cardSize';

/** What runs on the ticket now, as `dydo survey board` says it, and the chips that ask for a look. */
export function WorkRows({ node }: { node: MapNode }) {
  const { issue, signals } = node;
  const now = (issue.now ?? []).map(named);
  return (
    <>
      {isRunning(node) && (
        <div className="card-now" {...(now.length > 1 ? { 'data-tip': now.join('\n'), tabIndex: 0 } : { 'data-tip-full': now[0] })}>
          <span>now: {now[0]}</span>
          {now.length > 1 && <span className="more">+{now.length - 1}</span>}
        </div>
      )}
      {hasChips(node) && (
        <div className="card-chips">
          {signals.blockers.length > 0 && (
            <span className="work-chip outside" tabIndex={0} data-tip={`Open blockers no arrow comes from:\n${signals.blockers.map(named).join('\n')}`}>
              ⛓ {signals.blockers[0]?.identifier}
              {signals.blockers.length > 1 && ` +${String(signals.blockers.length - 1)}`}
            </span>
          )}
          {signals.blocks.length > 0 && (
            <span className="work-chip outside passed" tabIndex={0} data-tip={`It blocks a ticket it is inside of:\n${signals.blocks.map(named).join('\n')}`}>
              blocks {signals.blocks[0]?.identifier}
              {signals.blocks.length > 1 && ` +${String(signals.blocks.length - 1)}`}
            </span>
          )}
          {signals.passed.length > 0 && (
            <span className="work-chip outside passed" tabIndex={0} data-tip={`Closed blockers that are not on this map:\n${signals.passed.map(named).join('\n')}`}>
              ✓ {signals.passed[0]?.identifier}
              {signals.passed.length > 1 && ` +${String(signals.passed.length - 1)}`}
            </span>
          )}
          {signals.shoulds > 0 && (
            <span className="work-chip" tabIndex={0} data-tip="Open shoulds under this ticket">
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
