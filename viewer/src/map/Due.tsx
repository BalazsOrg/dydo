import type { Issue } from '../api/types';
import { isClosed } from '../graph/rules';
import { plannedDay } from '../ui/days';

/** The day a ticket is due, such as `Due 2 Jan`; an open one past it stands out. */
export function Due({ issue }: { issue: Issue }) {
  if (issue.dueDate === null) return null;
  const { text, past } = plannedDay(issue.dueDate, new Date());
  const overdue = past && !isClosed(issue);
  return (
    <span className={overdue ? 'due overdue' : 'due'} {...(overdue ? { 'data-tip': 'Past its due date and still open', tabIndex: 0 } : {})}>
      Due {text}
    </span>
  );
}
