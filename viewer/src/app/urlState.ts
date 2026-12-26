/** The view a URL holds, so a shared link opens the same picture. */
export interface UrlState {
  team: string | null;
  project: string | null;
  focus: string | null;
  /** The plates shown expanded; every other plate is collapsed. */
  expanded: readonly string[];
}

const KEYS = ['team', 'project', 'focus'] as const;

export function readUrlState(search: string): UrlState {
  const params = new URLSearchParams(search);
  return { team: params.get('team'), project: params.get('project'), focus: params.get('focus'), expanded: params.getAll('expanded') };
}

/** The query string for a state; empty values are left out, and the expanded plates come last, sorted. */
export function toSearch(state: UrlState): string {
  const params = new URLSearchParams();
  KEYS.forEach((key) => {
    const value = state[key];
    if (value) params.set(key, value);
  });
  [...state.expanded].sort().forEach((id) => params.append('expanded', id));
  const search = params.toString();
  return search === '' ? '' : `?${search}`;
}
