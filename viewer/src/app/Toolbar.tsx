import type { Project, Team } from '../api/types';
import { ProjectPicker, type ProjectList } from '../picker/ProjectPicker';
import type { ThemePreference } from '../theme/theme';
import { ThemeControl } from '../theme/ThemeControl';
import { Chevron } from '../ui/Chevron';
import { RefreshButton } from './RefreshButton';

interface ToolbarProps {
  teams: Team[];
  projects: Project[];
  projectList: ProjectList;
  team: string | null;
  project: string | null;
  hasPlates: boolean;
  showRelated: boolean;
  canRefresh: boolean;
  refreshing: boolean;
  notice: string | null;
  theme: ThemePreference;
  onTeam: (id: string) => void;
  onProject: (id: string) => void;
  onCollapseAll: () => void;
  onExpandAll: () => void;
  onShowRelated: (show: boolean) => void;
  onRefresh: () => void;
  onTheme: (preference: ThemePreference) => void;
}

export function Toolbar(props: ToolbarProps) {
  const { teams, projects, team, project, hasPlates, showRelated, notice } = props;
  const chosen = teams.find((option) => option.id === team);
  return (
    <header className="toolbar">
      <span className="brand line">dydo map</span>
      <label>
        <span className="line">Team</span>
        {/* The browser draws a select's text where its font puts it, so the choice is drawn here and the select lies over it unseen. */}
        <span className="select">
          <span className="picker-value" aria-hidden="true">
            {chosen === undefined ? 'Choose a team' : nameOf(chosen)}
          </span>
          <Chevron />
          <select value={team ?? ''} onChange={(event) => props.onTeam(event.target.value)}>
            <option value="" disabled>
              Choose a team
            </option>
            {teams.map((option) => (
              <option key={option.id} value={option.id}>
                {nameOf(option)}
              </option>
            ))}
          </select>
        </span>
      </label>
      <ProjectPicker projects={projects} read={props.projectList} value={project} disabled={team === null} onSelect={props.onProject} />
      <RefreshButton disabled={!props.canRefresh} busy={props.refreshing} onRefresh={props.onRefresh} />
      <button type="button" disabled={!hasPlates} onClick={props.onCollapseAll}>
        <span className="line">Collapse all</span>
      </button>
      <button type="button" disabled={!hasPlates} onClick={props.onExpandAll}>
        <span className="line">Expand all</span>
      </button>
      <label className="toggle">
        <input type="checkbox" checked={showRelated} onChange={(event) => props.onShowRelated(event.target.checked)} />
        <span className="line">Show related</span>
      </label>
      {notice !== null && (
        <span className="refresh-notice" role="status">
          {notice}
        </span>
      )}
      <ThemeControl preference={props.theme} onChoose={props.onTheme} />
    </header>
  );
}

const nameOf = ({ name, key }: Team) => `${name} (${key})`;
