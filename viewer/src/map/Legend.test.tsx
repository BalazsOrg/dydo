import { fireEvent, render, screen, waitFor } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { EDGE_COLORS } from '../layout/toFlow';
import { Legend } from './Legend';

/** Each line sample as its colour, where the line ends, its dash and its arrowhead fill. */
function samples() {
  return [...document.querySelectorAll('.legend-row')].flatMap((row) => {
    const line = row.querySelector('line');
    if (line === null) return [];
    return [
      {
        label: row.textContent,
        stroke: line.getAttribute('stroke'),
        end: line.getAttribute('x2'),
        dash: line.getAttribute('stroke-dasharray'),
        arrow: row.querySelector('path')?.getAttribute('fill') ?? null,
      },
    ];
  });
}

describe('Legend', () => {
  it('starts folded, and stays on the next visit as it was left', async () => {
    localStorage.clear();
    const { unmount } = render(<Legend />);
    const legend = () => screen.getByLabelText<HTMLDetailsElement>('Legend');
    expect(legend().open).toBe(false);
    expect(document.querySelector('.legend summary .chevron.open')).toBeNull();
    fireEvent.click(screen.getByText('Legend'));
    await waitFor(() => expect(localStorage.getItem('dydo-map-legend')).toBe('open'));
    unmount();
    render(<Legend />);
    expect(legend().open).toBe(true);
    expect(document.querySelector('.legend summary .chevron.open')).not.toBeNull();
    localStorage.clear();
  });

  it('explains the three edge styles', () => {
    render(<Legend />);
    expect(samples()).toEqual([
      { label: 'blocks (arrow points at the blocked ticket)', stroke: EDGE_COLORS.blocks, end: '26', dash: null, arrow: EDGE_COLORS.blocks },
      { label: 'resolved blocker', stroke: EDGE_COLORS.muted, end: '26', dash: null, arrow: EDGE_COLORS.muted },
      { label: 'related', stroke: EDGE_COLORS.related, end: '33', dash: '5 3', arrow: null },
    ]);
  });

  it('shows the pickable, outside-the-map, outside-its-group and overdue swatches', () => {
    render(<Legend />);
    expect(screen.getByLabelText('Legend')).toBeTruthy();
    const swatches = [...document.querySelectorAll('.legend-swatch')].map((swatch) => [swatch.className, swatch.parentElement?.textContent?.trim()]);
    expect(swatches).toEqual([
      ['legend-swatch pickable-swatch', 'pickable'],
      ['legend-swatch external-swatch', 'ticket outside this map'],
      ['legend-swatch chain-swatch', '⛓ open blocker without an arrow'],
      ['legend-swatch chain-swatch', '✓ its blocker is closed and off this map'],
      ['legend-swatch due overdue', 'Due open and past its due date'],
    ]);
    expect([...document.querySelectorAll('.stage-count')].map((stage) => stage.textContent)).toEqual(['closed', 'in review', 'in progress', 'not started']);
  });
});
