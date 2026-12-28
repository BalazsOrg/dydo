import { ReactFlowProvider } from '@xyflow/react';
import type { ELK } from 'elkjs/lib/elk-api';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { fetchProjects, fetchTeams } from '../api/client';
import type { Graph, Issue, Project, Team } from '../api/types';
import { describeDiff } from '../graph/graphDiff';
import { buildMapModel, platesAbove } from '../graph/mapModel';
import { layoutMap } from '../layout/layout';
import type { MapFlow } from '../layout/toFlow';
import { exitCascade, exitHold, planCascade, REDUCED_MOTION, type Cascade } from '../map/cascade';
import { MapCanvas } from '../map/MapCanvas';
import { ThemeContext, useThemePreference } from '../theme/useTheme';
import { failure, failureOf, NO_GRAPH, ProjectVisit, valueOf, type Loaded, type Refresh, type VisitState } from './ProjectVisit';
import type { ProjectList } from '../picker/ProjectPicker';
import { Toolbar } from './Toolbar';
import { readUrlState, toSearch, type UrlState } from './urlState';

interface View extends VisitState {
  url: UrlState;
  projects: Loaded<Project[]> | null;
  visit: number;
}

/** A laid-out graph, and the marks of the refresh it landed, if it did. */
interface Layout {
  graph: Graph;
  loaded: Loaded<{ flow: MapFlow; fitKey: number; centreKey: number }>;
  cascade: Cascade | null;
}

export function App({ elk }: { elk: ELK }) {
  const [view, setView] = useState<View>(() => ({ url: readUrlState(window.location.search), projects: null, visit: 0, ...NO_GRAPH }));
  const [teams, setTeams] = useState<Loaded<Team[]> | null>(null);
  const [showRelated, setShowRelated] = useState(false);
  const [layout, setLayout] = useState<Layout | null>(null);
  const [fitKey, setFitKey] = useState(0);
  const [centreKey, setCentreKey] = useState(0);
  const [drawn, setDrawn] = useState<Graph>();
  const { preference, theme, choose } = useThemePreference();

  const { url, refresh, refreshing, visit } = view;
  const activeVisit = useRef<ProjectVisit | null>(null);
  const graph = valueOf(view.graph);
  const plateIds = useMemo(() => new Set(graph?.issues.flatMap((issue) => (issue.parentId === null ? [] : [issue.parentId]))), [graph]);
  const allPlates = useMemo(() => new Set(graph?.issues.filter((issue) => plateIds.has(issue.id)).map((issue) => issue.id)), [graph, plateIds]);
  // Every plate the URL does not name as expanded is collapsed, so a Project opens on its top-level tickets.
  const collapsed = useMemo(() => new Set([...allPlates].filter((id) => !url.expanded.includes(id))), [allPlates, url.expanded]);
  // While a refresh lays out, the map it replaces stays, its removals fading.
  const replacing = refresh !== null && layout?.graph === refresh.from;
  const exiting = useMemo(() => (refresh === null ? null : exitCascade(refresh.diff)), [refresh]);
  // Refresh waits until the last one has landed, so the map it compares with is the one on screen.
  const laidOut = layout !== null && (layout.graph === graph || replacing) ? layout.loaded : null;
  const map = valueOf(laidOut);
  const mapFailure = failureOf(view.graph) ?? failureOf(laidOut);
  // It also waits for the canvas to draw the new map, which React Flow does a render after App hands it down.
  const busy = refreshing || replacing || (graph !== null && map === null && mapFailure === null) || (map !== null && drawn !== layout?.graph);
  // One slot per stage, in a fixed order, so each failure on screen keeps its place.
  const failures = [failureOf(teams), failureOf(view.projects), mapFailure, view.refreshFailure];

  // Each change applies to the URL as it now stands, so two changes from one click both land.
  const navigate = useCallback((change: (current: UrlState) => UrlState, mode: 'push' | 'replace') => {
    const next = change(readUrlState(window.location.search));
    const target = `${window.location.pathname}${toSearch(next)}`;
    if (mode === 'push') window.history.pushState(null, '', target);
    else window.history.replaceState(null, '', target);
    setView((current) => moveTo(current, next));
  }, []);

  useEffect(() => {
    const onPop = () => {
      const next = readUrlState(window.location.search);
      setView((current) => moveTo(current, next));
    };
    window.addEventListener('popstate', onPop);
    return () => {
      window.removeEventListener('popstate', onPop);
    };
  }, []);

  useEffect(() => settle(fetchTeams(), setTeams), []);

  useEffect(() => {
    const team = url.team;
    if (team === null) return undefined;
    return settle(fetchProjects(team), (projects) => setView((current) => ({ ...current, projects })));
  }, [url.team]);

  useEffect(() => {
    if (url.project === null) return undefined;
    const requested = readUrlState(window.location.search).focus;
    let revealed = false;
    const currentVisit = new ProjectVisit(url.project, (state) => {
      setView((current) => current.visit === visit ? { ...current, ...state } : current);
      const shown = valueOf(state.graph);
      if (revealed || requested === null || shown === null || !shown.issues.some((issue) => issue.id === requested)) return;
      revealed = true;
      const { focus, expanded } = readUrlState(window.location.search);
      const hidden = focus === requested ? platesAbove(shown, requested).filter((id) => !expanded.includes(id)) : [];
      if (hidden.length > 0) navigate((current) => ({ ...current, expanded: [...current.expanded, ...hidden] }), 'replace');
    });
    activeVisit.current = currentVisit;
    return () => { currentVisit.dispose(); activeVisit.current = null; };
  }, [url.project, visit, navigate]);

  const refreshMap = useCallback(() => activeVisit.current?.refresh(), []);
  // Keyed to the graph, not the layout: a relayout of the graph on screen leaves Refresh free.
  const canvasDrawn = useCallback(() => setDrawn(layout?.graph), [layout]);
  const canvasReady = useCallback(() => {
    if (graph !== null) activeVisit.current?.ready(graph);
  }, [graph]);

  // The layout effect needs to know whether its graph replaces the map on screen, without relaying out when that map changes.
  const shownLayout = useRef(layout);
  useEffect(() => {
    shownLayout.current = layout;
  });

  useEffect(() => {
    if (graph === null) return undefined;
    const reduced = prefersReducedMotion();
    const hold = refresh !== null && shownLayout.current?.graph === refresh.from ? exitHold(refresh.diff, reduced) : 0;
    const laid = layoutMap(elk, buildMapModel(graph, { collapsed, showRelated }));
    const request = (hold === 0 ? laid : Promise.all([laid, pause(hold)]).then(([flow]) => flow)).then((flow) => ({ flow, fitKey, centreKey }));
    return settle(request, (loaded) => {
      setLayout((shown) => ({ graph, loaded, cascade: landed(refresh, shown, loaded, reduced) }));
      if ('failure' in loaded) activeVisit.current?.layoutFailed(graph);
    });
  }, [elk, graph, collapsed, showRelated, fitKey, centreKey, refresh, visit]);

  const focus = useCallback((id: string) => navigate((current) => ({ ...current, focus: id }), 'replace'), [navigate]);
  // The pill's click also reaches its plate, which focuses it. Its centring lands with the layout the
  // toggle asks for, as the plate moves there: centred on the old layout, it could end off screen.
  const togglePlate = useCallback((id: string) => {
    navigate((current) => {
      const expanded = current.expanded.filter((shown) => shown !== id);
      return { ...current, expanded: expanded.length === current.expanded.length ? [...expanded, id] : expanded };
    }, 'replace');
    setCentreKey((key) => key + 1);
  }, [navigate]);
  const openExternal = useCallback(
    (issue: Issue) => navigate((current) => {
      const project = issue.project?.id ?? null;
      return { team: issue.team.id, project, focus: issue.id, expanded: project === current.project ? current.expanded : [] };
    }, 'push'),
    [navigate],
  );
  const setAll = (change: (current: UrlState) => UrlState) => {
    navigate(change, 'replace');
    setFitKey((key) => key + 1);
  };
  const collapseAll = (current: UrlState): UrlState => {
    const kept = current.focus !== null && graph !== null && onTop(graph, current.focus);
    return { ...current, expanded: [], focus: kept ? current.focus : null };
  };

  return (
    <ThemeContext.Provider value={theme}>
      <div className="app">
        <Toolbar
          teams={valueOf(teams) ?? []}
          projects={valueOf(view.projects) ?? []}
          projectList={readOf(view.projects)}
          team={url.team}
          project={url.project}
          hasPlates={allPlates.size > 0}
          showRelated={showRelated}
          summary={graph === null ? null : summarize(graph, allPlates.size)}
          canRefresh={view.graph !== null}
          refreshing={busy}
          notice={refreshing || view.refreshFailure !== null || refresh === null ? null : describeDiff(refresh.diff)}
          onRefresh={refreshMap}
          onTeam={(team) => navigate(() => ({ team, project: null, focus: null, expanded: [] }), 'push')}
          onProject={(project) => navigate((current) => ({ ...current, project, focus: null, expanded: [] }), 'push')}
          onCollapseAll={() => setAll(collapseAll)}
          onExpandAll={() => setAll((current) => ({ ...current, expanded: [...allPlates] }))}
          onShowRelated={setShowRelated}
          theme={preference}
          onTheme={choose}
        />
        {view.savedAt !== null && <p className="saved-map">Saved map · <time dateTime={view.savedAt}>{view.savedAt}</time></p>}
        {failures.map(
          (shown, stage) =>
            shown !== null && (
              <div key={stage} className="error" role="alert">
                <strong>{shown.code}</strong> {shown === view.refreshFailure && view.savedAt !== null ? 'Failed to fetch fresh map. ' : ''}{shown.message}
              </div>
            ),
        )}
        <main className="canvas">
          {map === null ? (
            <Placeholder url={url} loading={mapFailure === null} />
          ) : (
            <ReactFlowProvider>
              <MapCanvas
                key={visit}
                flow={map.flow}
                onReady={canvasReady}
                onDrawn={canvasDrawn}
                focus={url.focus}
                fitKey={map.fitKey}
                centreKey={map.centreKey}
                cascade={replacing ? exiting : (layout?.cascade ?? null)}
                onFocus={focus}
                onOpenExternal={openExternal}
                onTogglePlate={togglePlate}
              />
            </ReactFlowProvider>
          )}
        </main>
      </div>
    </ThemeContext.Provider>
  );
}

function moveTo(view: View, next: UrlState): View {
  // An unchanged expanded set keeps its identity, so a focus change does not lay the map out again.
  const url = sameIds(next.expanded, view.url.expanded) ? { ...next, expanded: view.url.expanded } : next;
  return {
    ...view,
    url,
    visit: url.project === view.url.project ? view.visit : view.visit + 1,
    projects: url.team === view.url.team ? view.projects : null,
    ...(url.project === view.url.project ? {} : NO_GRAPH),
  };
}

const sameIds = (a: readonly string[], b: readonly string[]) => a.length === b.length && a.every((id) => b.includes(id));

/** Hands the outcome of `request` to `done` unless the returned cleanup ran first, so a view left behind ignores late answers. */
function settle<T>(request: Promise<T>, done: (loaded: Loaded<T>) => void): () => void {
  let live = true;
  request.then(
    (value) => {
      if (live) done({ value });
    },
    (reason: unknown) => {
      if (live) done({ failure: failure(reason) });
    },
  );
  return () => {
    live = false;
  };
}

const prefersReducedMotion = () => window.matchMedia(REDUCED_MOTION).matches;
const pause = (ms: number) => new Promise<void>((done) => setTimeout(done, ms));

/** The marks of the refresh a new layout lands: only its first layout, replacing the map it refreshed. */
function landed(refresh: Refresh | null, shown: Layout | null, loaded: Layout['loaded'], reduced: boolean): Cascade | null {
  const before = valueOf(shown?.loaded ?? null);
  const after = valueOf(loaded);
  if (refresh === null || shown?.graph !== refresh.from || before === null || after === null) return null;
  return planCascade(refresh.diff, before.flow, after.flow, reduced);
}

function onTop(graph: Graph, id: string): boolean {
  return graph.external.some((issue) => issue.id === id) || (graph.issues.some((issue) => issue.id === id) && platesAbove(graph, id).length === 0);
}

function readOf(projects: Loaded<Project[]> | null): ProjectList {
  if (projects === null) return 'loading';
  return failureOf(projects) === null ? 'ready' : 'failed';
}

function summarize(graph: Graph, plates: number): string {
  const count = (n: number, one: string) => `${n} ${one}${n === 1 ? '' : 's'}`;
  return `${graph.project.name}: ${count(graph.issues.length, 'ticket')}, ${count(plates, 'plate')}`;
}

function Placeholder({ url, loading }: { url: UrlState; loading: boolean }) {
  if (url.team === null) return <p className="placeholder">Choose a team to list its Projects.</p>;
  if (url.project === null) return <p className="placeholder">Choose a Project to draw its map.</p>;
  return <p className="placeholder">{loading ? 'Loading the Project map…' : 'The map could not be drawn.'}</p>;
}
