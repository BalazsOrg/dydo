import type { Graph, Issue } from '../api/types';
import { insideOf, projectTotals } from '../graph/inside';
import { pathTo, waitsFor } from '../graph/mapModel';
import { isClosed } from '../graph/rules';
import { statusPalette } from '../map/colors';
import { Due } from '../map/Due';
import { InsideBar, inWords } from '../map/InsideBar';
import { LinearLink } from '../map/IssueSummary';
import { StatusIcon } from '../map/StatusIcon';
import { useTheme } from '../theme/useTheme';
import { Chevron } from '../ui/Chevron';

/** So many of the tickets a map waits for are named; hovering names them all. */
const NAMED = 3;

interface MapPathProps {
  graph: Graph;
  at: string | null;
  /** What the latest refresh changed; it fades after a few seconds. */
  notice: string | null;
  /** Opens the map of a ticket above, or the Project's, on the ticket the path goes on to. */
  onOpen: (at: string | null, from: string) => void;
}

/** Where the open map stands in the Project, the way back up, and how far the work on it is. */
export function MapPath({ graph, at, notice, onOpen }: MapPathProps) {
  const path = pathTo(graph, at);
  const here = path.at(-1);
  return (
    <div className="map-path">
      <nav aria-label="Path">
        <ol>
          <li>
            {here === undefined ? <strong aria-current="page">{graph.project.name}</strong> : <Step name={graph.project.name} onOpen={() => onOpen(null, path[0]?.id ?? here.id)} />}
          </li>
          {path.slice(0, -1).map((issue, index) => (
            <li key={issue.id}>
              <Chevron />
              <Step name={issue.title} onOpen={() => onOpen(issue.id, path[index + 1]?.id ?? here?.id ?? '')} />
            </li>
          ))}
          {here !== undefined && (
            <li>
              <Chevron />
              <strong aria-current="page" data-tip-full={here.title}>
                {here.title}
              </strong>
            </li>
          )}
        </ol>
      </nav>
      {here === undefined ? <span className="map-totals line">{inWords(projectTotals(graph)) || 'No open tickets'}</span> : <Standing graph={graph} issue={here} />}
      {notice !== null && (
        <span className="refresh-notice" role="status">
          {notice}
        </span>
      )}
    </div>
  );
}

function Step({ name, onOpen }: { name: string; onOpen: () => void }) {
  return (
    <button type="button" data-tip-full={name} onClick={onOpen}>
      {name}
    </button>
  );
}

/** What the ticket's card says of it, as the card itself is one map up. */
function Standing({ graph, issue }: { graph: Graph; issue: Issue }) {
  const inside = insideOf(graph).get(issue.id);
  const state = inside?.state ?? issue.state;
  const color = statusPalette(state.color, useTheme()).readable;
  const blockers = waitsFor(graph, issue.id);
  return (
    <div className="map-standing">
      <LinearLink issue={issue} />
      <span className="state" style={{ color }}>
        <StatusIcon type={state.type} color={color} />
        <span className="state-name">{state.name}</span>
      </span>
      <Due issue={{ ...issue, state }} />
      {inside !== undefined && <InsideBar inside={inside} open={!isClosed({ state })} />}
      {blockers.length > 0 && (
        <span className="work-chip outside" tabIndex={0} data-tip={blockers.map(({ identifier, title }) => `${identifier} ${title}`).join('\n')}>
          waits for {blockers.slice(0, NAMED).map(({ identifier }) => identifier).join(', ')}
          {blockers.length > NAMED && ` +${String(blockers.length - NAMED)}`}
        </span>
      )}
    </div>
  );
}
