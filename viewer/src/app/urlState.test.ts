import { describe, expect, it } from 'vitest';
import { readUrlState, toSearch } from './urlState';

const none = { team: null, project: null, at: null, focus: null, showRelated: false, expanded: [] };

describe('url state', () => {
  it('reads team, project, the open map, focus and the expanded plates', () => {
    expect(readUrlState('?team=t&project=p&at=m&focus=f&expanded=a&expanded=b')).toEqual({ team: 't', project: 'p', at: 'm', focus: 'f', showRelated: false, expanded: ['a', 'b'] });
  });

  it('reads missing keys as null, and no expanded plate as none', () => {
    expect(readUrlState('')).toEqual(none);
  });

  it('writes only the keys that have values, in a stable order', () => {
    expect(toSearch({ ...none, focus: 'f', team: 't' })).toBe('?team=t&focus=f');
    expect(toSearch(none)).toBe('');
    expect(toSearch({ ...none, team: '', project: 'p' })).toBe('?project=p');
  });

  it('writes the expanded plates last, sorted, so one view has one URL', () => {
    expect(toSearch({ ...none, project: 'p', expanded: ['b', 'a'] })).toBe('?project=p&expanded=a&expanded=b');
  });

  it('round-trips', () => {
    const state = { team: 'a b', project: 'p&q', at: 'm', focus: 'x', showRelated: true, expanded: ['c,d', 'e'] };
    expect(readUrlState(toSearch(state))).toEqual(state);
  });
});
