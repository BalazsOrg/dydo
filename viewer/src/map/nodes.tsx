import { Handle, Position, type NodeProps } from '@xyflow/react';
import type { ReactNode } from 'react';
import type { Issue } from '../api/types';
import type { MapNode } from '../graph/mapModel';
import { cardSize, isBrief } from '../layout/cardSize';
import type { MapFlowNode } from '../layout/toFlow';
import { useTheme } from '../theme/useTheme';
import { statusPalette } from './colors';
import { Due } from './Due';
import { IssueSummary, LinearLink } from './IssueSummary';
import { LabelChips } from './LabelChips';
import { RefreshLayers } from './RefreshLayers';
import { StatusIcon } from './StatusIcon';

function IssueNode({ id, data, selected }: NodeProps<MapFlowNode>) {
  const ring = statusPalette(data.node.issue.state.color, useTheme()).readable;
  return (
    <>
      <IssueCard node={data.node} selected={selected}>
        <Handles />
      </IssueCard>
      <RefreshLayers id={id} ring={ring} region="card" drawOld={(previous) => <IssueCard node={previous} selected={selected} />} />
    </>
  );
}

function IssueCard({ node, selected, children }: { node: MapNode; selected: boolean; children?: ReactNode }) {
  const { issue, pickable, closed } = node;
  const palette = statusPalette(issue.state.color, useTheme());
  return (
    <div
      className={classes('issue-card', issue.state.type === 'started' && 'started', closed && 'closed', pickable && 'pickable', selected && 'selected')}
      style={{ borderLeftColor: issue.state.color, background: palette.card, ...started(issue) }}
      data-identifier={issue.identifier}
    >
      {children}
      {isBrief(node) ? <Name issue={issue} color={palette.readable} due /> : <IssueSummary node={node} color={palette.readable} />}
    </div>
  );
}

function PlateNode({ id, data, selected }: NodeProps<MapFlowNode>) {
  const ring = statusPalette(data.node.issue.state.color, useTheme()).readable;
  return (
    <>
      <Plate node={data.node} selected={selected}>
        <Handles />
      </Plate>
      <RefreshLayers id={id} ring={ring} region={{ header: cardSize(data.node).height }} drawOld={(previous) => <Plate node={previous} selected={selected} />} />
    </>
  );
}

function Plate({ node, selected, children }: { node: MapNode; selected: boolean; children?: ReactNode }) {
  const { issue, pickable, closed, expanded } = node;
  const palette = statusPalette(issue.state.color, useTheme());
  return (
    <div
      className={classes(
        'plate',
        issue.state.type === 'started' && 'started',
        expanded !== true && 'collapsed',
        closed && 'closed',
        pickable && 'pickable',
        selected && 'selected',
      )}
      style={{ borderColor: palette.frame, background: expanded === true ? palette.plate : undefined, ...headerHeight(node), ...started(issue) }}
      data-identifier={issue.identifier}
    >
      {children}
      <div className="plate-header" style={{ borderLeftColor: issue.state.color, background: palette.card }}>
        <IssueSummary node={node} color={palette.readable} />
      </div>
    </div>
  );
}

/** A started issue carries its status colour for the stylesheet's glow. */
function started(issue: Issue): React.CSSProperties {
  return issue.state.type === 'started' ? ({ '--status': issue.state.color } as React.CSSProperties) : {};
}

/** The stylesheet sizes the header by it. */
function headerHeight(node: MapNode): React.CSSProperties {
  return { '--header': `${String(cardSize(node).height)}px` } as React.CSSProperties;
}

function ExternalNode({ id, data, selected }: NodeProps<MapFlowNode>) {
  const ring = statusPalette(data.node.issue.state.color, useTheme()).readable;
  return (
    <>
      <ExternalCard node={data.node} selected={selected}>
        <Handles />
      </ExternalCard>
      <RefreshLayers id={id} ring={ring} region="card" drawOld={(previous) => <ExternalCard node={previous} selected={selected} />} />
    </>
  );
}

function Handles() {
  return (
    <>
      <Handle type="target" position={Position.Left} isConnectable={false} className="hidden-handle" />
      <Handle type="source" position={Position.Right} isConnectable={false} className="hidden-handle" />
    </>
  );
}

function ExternalCard({ node, selected, children }: { node: MapNode; selected: boolean; children?: ReactNode }) {
  const { issue, closed } = node;
  const color = statusPalette(issue.state.color, useTheme()).readable;
  return (
    <div className={classes('external-card', closed && 'closed', selected && 'selected')} data-identifier={issue.identifier}>
      {children}
      <Name issue={issue} color={color} />
      <div className="external-foot">
        <span className="external-project" data-tip-full={node.place}>
          {node.place}
        </span>
        <Due issue={issue} />
      </div>
    </div>
  );
}

function classes(...names: (string | false)[]): string {
  return names.filter(Boolean).join(' ');
}

/** All a small card says of its ticket: the status as an icon, its labels, key and title, and where it has no line for it, when it is `due`. */
function Name({ issue, color, due = false }: { issue: Issue; color: string; due?: boolean }) {
  return (
    <>
      <div className="card-top">
        <StatusIcon type={issue.state.type} color={color} />
        <LabelChips labels={issue.labels} />
        <LinearLink issue={issue} />
      </div>
      <div className="card-name">
        <div className="title" data-tip-full={issue.title}>
          {issue.title}
        </div>
        {due && <Due issue={issue} />}
      </div>
    </>
  );
}

export const nodeTypes = { issue: IssueNode, plate: PlateNode, external: ExternalNode };
