import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import type { Graph, Issue } from '../src/api/types';

const MINUTE = 60_000;
const CAPTURED = '2026-10-02T00:00:00.000Z';

/**
 * A captured graph as the API answers it now. The captures predate an issue's times (DYD-3250), so both are
 * derived: Linear numbers a team's issues as they are opened, here one a minute, and a closed issue was closed
 * when it was captured. Nor do they say what runs on an issue (DYD-3252), when it is due, or how much is closed inside it (DYD-5204).
 */
export function loadGraph(name: string): Graph {
  const graph = JSON.parse(readFileSync(join(import.meta.dirname, name), 'utf-8')) as Graph;
  return { ...graph, issues: graph.issues.map(timed), external: graph.external.map(timed) };
}

function timed(issue: Issue): Issue {
  const number = Number(issue.identifier.split('-')[1]);
  return {
    ...issue,
    createdAt: new Date(Date.parse('2026-09-01T00:00:00.000Z') + number * MINUTE).toISOString(),
    closedAt: ['completed', 'canceled', 'duplicate'].includes(issue.state.type) ? CAPTURED : null,
    dueDate: null,
    now: null,
    closedInside: 0,
    closedBlockers: null,
  };
}
