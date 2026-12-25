import type { FakeIssue } from './workspace';

type Filter = Record<string, unknown>;

/** Whether the `filter:` of a query lets an issue through, as Linear reads it; a query without one asks for every issue. */
export function asksFor(query: string, issue: FakeIssue): boolean {
  const filter = filterOf(query);
  return filter === null || passes(filter, issue);
}

/** The filter's literal, read as JSON: GraphQL leaves the quotes off its keys and may leave out its commas. */
function filterOf(query: string): Filter | null {
  const start = query.indexOf('filter: {');
  if (start === -1) return null;
  const from = start + 'filter: '.length;
  let depth = 0;
  let end = from;
  do {
    depth += { '{': 1, '}': -1 }[query.charAt(end)] ?? 0;
    end += 1;
  } while (depth > 0 && end < query.length);
  return JSON.parse(query.slice(from, end).replaceAll(/(\w+):(?=\s)/g, '"$1":').replaceAll(/\}\s*\{/g, '},{')) as Filter;
}

/** One condition to an object: Linear reads two side by side in an `or` as alternatives, so dydo must never send that. */
function passes(filter: Filter, issue: FakeIssue): boolean {
  const [entry, ...others] = Object.entries(filter);
  if (entry === undefined || others.length > 0) throw new Error(`the fake Linear reads one condition at a time, not ${JSON.stringify(filter)}`);
  const [name, value] = entry;
  switch (name) {
    case 'and':
      return (value as Filter[]).every((part) => passes(part, issue));
    case 'or':
      return (value as Filter[]).some((part) => passes(part, issue));
    case 'id':
      return compares(value, issue.id);
    case 'title':
      return compares(value, issue.title);
    case 'state':
      return compares((value as Filter)['type'], issue.state.type);
    case 'project':
      return compares((value as Filter)['id'], issue.projectId);
    case 'parent':
      return compares((value as Filter)['id'], issue.parentId);
    case 'labels':
      return issue.labels.some((label) => compares(((value as Filter)['some'] as Filter)['name'], label.name));
    case 'completedAt':
      return compares(value, issue.state.type === 'completed' ? issue.closedAt : null);
    case 'canceledAt':
      return compares(value, issue.state.type === 'completed' ? null : issue.closedAt);
    default:
      throw new Error(`the fake Linear does not filter on ${name}`);
  }
}

function compares(comparator: unknown, actual: string | null): boolean {
  const [[operator, wanted] = []] = Object.entries(comparator as Filter);
  switch (operator) {
    case 'eq':
      return actual === wanted;
    case 'in':
      return actual !== null && (wanted as string[]).includes(actual);
    case 'nin':
      return actual === null || !(wanted as string[]).includes(actual);
    case 'contains':
      return actual?.includes(wanted as string) === true;
    case 'gte':
      return actual !== null && Date.parse(actual) >= daysAgo(wanted);
    case 'lt':
      return actual !== null && Date.parse(actual) < daysAgo(wanted);
    default:
      throw new Error(`the fake Linear does not compare by ${String(operator)}`);
  }
}

/** A time Linear reads against its own clock, such as `-P3D`. */
function daysAgo(duration: unknown): number {
  const days = /^-P(\d+)D$/.exec(String(duration))?.[1];
  if (days === undefined) throw new Error(`the fake Linear does not read the time ${String(duration)}`);
  return Date.now() - Number(days) * 24 * 60 * 60 * 1000;
}
