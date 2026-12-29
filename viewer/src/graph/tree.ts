import type { Issue } from '../api/types';

/** Which ticket holds which, among those handed over; one whose parent is not among them stands on top. */
export class IssueTree {
  private readonly parent = new Map<string, string>();
  private readonly childMap = new Map<string, Issue[]>();
  private readonly issues: Issue[];

  constructor(issues: Issue[]) {
    this.issues = issues;
    const ids = new Set(issues.map((issue) => issue.id));
    for (const issue of issues) {
      if (issue.parentId === null || !ids.has(issue.parentId)) continue;
      this.parent.set(issue.id, issue.parentId);
      this.childMap.set(issue.parentId, [...(this.childMap.get(issue.parentId) ?? []), issue]);
    }
  }

  roots(): Issue[] {
    return this.issues.filter((issue) => !this.parent.has(issue.id));
  }

  children(id: string): Issue[] {
    return this.childMap.get(id) ?? [];
  }

  descendants(id: string): Issue[] {
    return this.children(id).flatMap((child) => [child, ...this.descendants(child.id)]);
  }

  parentOf(id: string): string | null {
    return this.parent.get(id) ?? null;
  }

  /** The issue and every issue above it, outermost first. */
  path(id: string): string[] {
    const path = [id];
    for (let up = this.parent.get(id); up !== undefined; up = this.parent.get(up)) path.unshift(up);
    return path;
  }
}
