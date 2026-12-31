import type { Issue } from '../api/types';
import type { MapNode } from '../graph/mapModel';
import { isClosed } from '../graph/rules';
import { Chevron } from '../ui/Chevron';
import { Due } from './Due';
import { InsideBar } from './InsideBar';
import { LabelChips } from './LabelChips';
import { useMapActions } from './MapActions';
import { StatusIcon } from './StatusIcon';
import { WorkRows } from './WorkRows';

interface IssueSummaryProps {
  node: MapNode;
  color: string;
}

export function IssueSummary({ node, color }: IssueSummaryProps) {
  const { issue, pickable, inside, linearState } = node;
  return (
    <>
      <div className="card-top">
        <LabelChips labels={issue.labels} />
        <LinearLink issue={issue} />
      </div>
      {inside === null ? (
        <div className="title" data-tip-full={issue.title}>
          {issue.title}
        </div>
      ) : (
        <PlateTitle issue={issue} />
      )}
      <WorkRows node={node} />
      <div className="card-bottom">
        <span className="state" style={{ color }} {...(linearState === null ? {} : { 'data-tip': `Work inside is moving. Linear says ${linearState}.`, tabIndex: 0 })}>
          <StatusIcon type={issue.state.type} color={color} />
          <span className="state-name">{issue.state.name}</span>
        </span>
        <Due issue={issue} />
        {pickable ? (
          <span className="pickable-badge">Pickable</span>
        ) : (
          issue.assignee !== null && (
            <span className="assignee" data-tip-full={issue.assignee}>
              {issue.assignee}
            </span>
          )
        )}
      </div>
      {inside !== null && (
        <div className="card-inside">
          <InsideBar inside={inside} open={!isClosed(issue)} />
          {node.expanded !== null && <ExpandButton issue={issue} expanded={node.expanded} />}
        </div>
      )}
    </>
  );
}

export function LinearLink({ issue }: { issue: Issue }) {
  return (
    <a
      className="linear-link"
      href={issue.url}
      target="_blank"
      rel="noopener"
      data-tip={`Open ${issue.identifier} in Linear`}
      aria-label={`Open ${issue.identifier} in Linear`}
      onClick={(event) => event.stopPropagation()}
    >
      {issue.identifier} ↗
    </a>
  );
}

function PlateTitle({ issue }: { issue: Issue }) {
  const { openPlate } = useMapActions();
  return (
    <button
      type="button"
      className="title"
      data-tip-full={issue.title}
      data-tip="Open its map"
      onClick={(event) => {
        event.stopPropagation();
        openPlate(issue.id);
      }}
    >
      {issue.title}
    </button>
  );
}

function ExpandButton({ issue, expanded }: { issue: Issue; expanded: boolean }) {
  const { togglePlate } = useMapActions();
  const action = expanded ? 'Collapse' : 'Expand';
  return (
    <button
      type="button"
      className="plate-toggle"
      aria-expanded={expanded}
      aria-label={`${action} ${issue.identifier}`}
      data-tip={expanded ? 'Hide its sub-tickets' : 'Show its sub-tickets here'}
      onClick={(event) => {
        event.stopPropagation();
        togglePlate(issue.id);
      }}
    >
      <span>{action}</span>
      <Chevron open={expanded} />
    </button>
  );
}
