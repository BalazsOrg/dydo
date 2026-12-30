import type { Issue } from '../api/types';
import { isClosed } from '../graph/rules';

const DAY = 86_400_000;
const HALF_A_YEAR = 183 * DAY;

/** The day a ticket is due, such as `Due 2 Jan`; an open one past it stands out. */
export function Due({ issue }: { issue: Issue }) {
  if (issue.dueDate === null) return null;
  const { text, past } = dueOn(issue.dueDate, new Date());
  const overdue = past && !isClosed(issue);
  return (
    <span className={overdue ? 'due overdue' : 'due'} {...(overdue ? { 'data-tip': 'Past its due date and still open', tabIndex: 0 } : {})}>
      Due {text}
    </span>
  );
}

/** A due date names no hour or place, so it is the reader's own day. The year is said when the day alone could mean another. */
export function dueOn(dueDate: string, now: Date): { text: string; past: boolean } {
  const [year = 0, month = 1, day = 1] = dueDate.split('-').map(Number);
  const [due, today] = [new Date(year, month - 1, day), new Date(now.getFullYear(), now.getMonth(), now.getDate())];
  const far = Math.abs(due.getTime() - today.getTime()) > HALF_A_YEAR;
  return { text: due.toLocaleDateString('en-GB', { day: 'numeric', month: 'short', ...(far ? { year: 'numeric' } : {}) }), past: due < today };
}
