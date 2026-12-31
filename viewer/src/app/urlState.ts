export interface UrlState {
  team: string | null;
  project: string | null;
  at: string | null;
  focus: string | null;
  showRelated: boolean;
  expanded: readonly string[];
}

const KEYS = ['team', 'project', 'at', 'focus'] as const;

export function readUrlState(search: string): UrlState {
  const params = new URLSearchParams(search);
  return {
    team: params.get('team'), project: params.get('project'), at: params.get('at'), focus: params.get('focus'),
    showRelated: params.get('related') === '1', expanded: params.getAll('expanded'),
  };
}

export function toSearch(state: UrlState): string {
  const params = new URLSearchParams();
  KEYS.forEach((key) => {
    const value = state[key];
    if (value) params.set(key, value);
  });
  if (state.showRelated) params.set('related', '1');
  [...state.expanded].sort().forEach((id) => params.append('expanded', id));
  const search = params.toString();
  return search === '' ? '' : `?${search}`;
}
