import type { Issue } from '../api/types';

const SHOWN = 3;

export function LabelChips({ labels }: { labels: Issue['labels'] }) {
  if (labels.length === 0) return null;
  const sorted = labels.toSorted((a, b) => a.name.localeCompare(b.name, 'en', { sensitivity: 'base' }));
  const names = sorted.map((label) => capitalised(label.name)).join(', ');
  return (
    <div className="labels" {...(sorted.length > SHOWN ? { 'data-tip': names, tabIndex: 0 } : { 'data-tip-full': names })}>
      {sorted.slice(0, SHOWN).map((label) => (
        <span key={label.name} className="label-chip">
          <span className="label-dot" style={{ background: label.color }} />
          <span className="label-name">{capitalised(label.name)}</span>
        </span>
      ))}
    </div>
  );
}

function capitalised(name: string): string {
  return name.replace(/^\p{Ll}/u, (first) => first.toUpperCase());
}
