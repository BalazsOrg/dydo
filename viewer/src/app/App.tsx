import { ReactFlowProvider } from '@xyflow/react';
import type { ELK } from 'elkjs/lib/elk-api';
import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import { fetchProjects, fetchTeams } from '../api/client';
import type { Graph, Issue, Project, Team } from '../api/types';
import { describeDiff } from '../graph/graphDiff';
import { buildMapModel, homeOf, pathTo, platesOn } from '../graph/mapModel';
import { layoutMap } from '../layout/layout';
import type { MapFlow } from '../layout/toFlow';
import { exitCascade, exitHold, planCascade, REDUCED_MOTION, type Cascade } from '../map/cascade';
import { MapCanvas } from '../map/MapCanvas';
import { ThemeContext, useThemePreference } from '../theme/useTheme';
import { momentText } from '../ui/days';
import { Tooltip } from '../ui/Tooltip';
import { failure, failureOf, NO_GRAPH, ProjectVisit, valueOf, type Loaded, type Refresh, type VisitState } from './ProjectVisit';
import type { ProjectList } from '../picker/ProjectPicker';
import { MapPath } from './MapPath';
import { Toolbar } from './Toolbar';
import { readUrlState, toSearch, type UrlState } from './urlState';

interface View extends VisitState {
  url: UrlState;
  projects: Loaded<Project[]> | null;
  visit: number;
}

interface Layout {
  graph: Graph;
  loaded: Loaded<{ flow: MapFlow; fitKey: string; centreKey: number }>;
  cascade: Cascade | null;
}

export function App({ elk }: { elk: ELK }) {
  const [view, setView] = useState<View>(() => ({ url: readUrlState(window.location.search), projects: null, visit: 0, ...NO_GRAPH }));
  const [teams, setTeams] = useState<Loaded<Team[]> | null>(null);
  const [layout, setLayout] = useState<Layout | null>(null);
  const [fits, setFits] = useState(0);
  const [centreKey, setCentreKey] = useState(0);
  const [drawn, setDrawn] = useState<Layout | null>(null);
  const { preference, theme, choose } = useThemePreference();

  const { url, refresh, refreshing, visit } = view;
  const { showRelated } = url;
  const activeVisit = useRef<ProjectVisit | null>(null);
  const graph = valueOf(view.graph);
  const at = useMemo(() => (graph === null ? null : (pathTo(graph, url.at).at(-1)?.id ?? null)), [graph, url.at]);
  const plates = useMemo(() => (graph === null ? [] : platesOn(graph, at)), [graph, at]);
  const expanded = useMemo(() => new Set(url.expanded), [url.expanded]);
  const fitKey = `${at ?? ''} ${String(fits)}`;
  const replacing = refresh !== null && layout?.graph === refresh.from;
  const exiting = useMemo(() => (refresh === null ? null : exitCascade(refresh.diff)), [refresh]);
  const laidOut = layout !== null && (layout.graph === graph || replacing) ? layout.loaded : null;
  const map = valueOf(laidOut);
  const drawnCards = valueOf(drawn?.loaded ?? null)?.flow.nodes.length ?? 0;
  const previous = map !== null && drawnCards > 0 && drawn?.graph === refresh?.from ? refresh : null;
  const savedAt = previous?.savedAt ?? view.savedAt;
  const mapFailure = failureOf(view.graph) ?? failureOf(laidOut);
  const busy = refreshing || replacing || (graph !== null && map === null && mapFailure === null) || (map !== null && drawn?.graph !== layout?.graph);
  const failures = [failureOf(teams), failureOf(view.projects), mapFailure, view.refreshFailure];

  const navigate = useCallback((change: (current: UrlState) => UrlState, mode: 'push' | 'replace') => {
    const next = change(readUrlState(window.location.search));
    const target = `${window.location.pathname}${toSearch(next)}`;
    if (mode === 'push') window.history.pushState(null, '', target);
    else window.history.replaceState(null, '', target);
    setView((current) => moveTo(current, next));
  }, []);

  useEffect(() => settle(fetchTeams(), setTeams), []);

  useEffect(() => {
    const onPop = () => {
      const next = readUrlState(window.location.search);
      if (graph !== null && view.savedAt === null && next.project === url.project && namesTheGone(graph, next))
        navigate(() => withoutTheGone(graph, next), 'replace');
      else setView((current) => moveTo(current, next));
    };
    window.addEventListener('popstate', onPop);
    return () => {
      window.removeEventListener('popstate', onPop);
    };
  }, [graph, view.savedAt, url.project, navigate]);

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
      if (shown !== null && state.savedAt === null && namesTheGone(shown, readUrlState(window.location.search))) navigate((current) => withoutTheGone(shown, current), 'replace');
      if (revealed || requested === null || shown === null || !shown.issues.some((issue) => issue.id === requested)) return;
      revealed = true;
      navigate((current) => (current.focus === requested && !isDrawn(shown, current) ? { ...current, at: homeOf(shown, requested) } : current), 'replace');
    });
    activeVisit.current = currentVisit;
    return () => { currentVisit.dispose(); activeVisit.current = null; };
  }, [url.project, visit, navigate]);

  const refreshMap = useCallback(() => activeVisit.current?.refresh(), []);
  const canvasDrawn = useCallback(() => setDrawn(layout), [layout]);
  const canvasReady = useCallback(() => {
    if (graph !== null) activeVisit.current?.ready(graph);
  }, [graph]);

  const shownLayout = useRef(layout);
  useEffect(() => {
    shownLayout.current = layout;
  });

  useEffect(() => {
    if (graph === null) return undefined;
    const reduced = prefersReducedMotion();
    const hold = refresh !== null && shownLayout.current?.graph === refresh.from ? exitHold(refresh.diff, reduced) : 0;
    const laid = layoutMap(elk, buildMapModel(graph, { at, expanded, showRelated }));
    const request = (hold === 0 ? laid : Promise.all([laid, pause(hold)]).then(([flow]) => flow)).then((flow) => ({ flow, fitKey, centreKey }));
    return settle(request, (loaded) => {
      setLayout((shown) => ({ graph, loaded, cascade: landed(refresh, shown, loaded, reduced) }));
      if ('failure' in loaded) activeVisit.current?.layoutFailed(graph);
    });
  }, [elk, graph, at, expanded, showRelated, fitKey, centreKey, refresh, visit]);

  const focus = useCallback((id: string) => navigate((current) => ({ ...current, focus: id }), 'replace'), [navigate]);
  const openMap = useCallback((id: string | null, focused: string | null) => navigate((current) => ({ ...current, at: id, focus: focused }), 'push'), [navigate]);
  const openPlate = useCallback((id: string) => openMap(id, null), [openMap]);
  const togglePlate = useCallback((id: string) => {
    navigate((current) => {
      const others = current.expanded.filter((shown) => shown !== id);
      return { ...current, focus: id, expanded: others.length === current.expanded.length ? [...others, id] : others };
    }, 'replace');
    setCentreKey((key) => key + 1);
  }, [navigate]);
  const openExternal = useCallback(
    (issue: Issue) => navigate((current) => {
      const project = issue.project?.id ?? null;
      if (project === current.project && graph !== null) return { ...current, at: homeOf(graph, issue.id), focus: issue.id };
      return { ...current, team: issue.team.id, project, at: null, focus: issue.id, expanded: [] };
    }, 'push'),
    [navigate, graph],
  );
  const setAll = (change: (current: UrlState) => UrlState) => {
    navigate(change, 'replace');
    setFits((key) => key + 1);
  };
  const elsewhere = (current: UrlState) => current.expanded.filter((id) => !plates.includes(id));
  const collapseAll = (current: UrlState): UrlState => {
    const next = { ...current, expanded: elsewhere(current) };
    return { ...next, focus: graph !== null && isDrawn(graph, next) ? next.focus : null };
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
          hasPlates={plates.length > 0}
          showRelated={showRelated}
          canRefresh={view.graph !== null}
          refreshing={busy}
          onRefresh={refreshMap}
          onTeam={(team) => navigate((current) => ({ ...current, team, project: null, at: null, focus: null, expanded: [] }), 'push')}
          onProject={(project) => navigate((current) => ({ ...current, project, at: null, focus: null, expanded: [] }), 'push')}
          onCollapseAll={() => setAll(collapseAll)}
          onExpandAll={() => setAll((current) => ({ ...current, expanded: [...elsewhere(current), ...plates] }))}
          onShowRelated={(showRelated) => navigate((current) => ({ ...current, showRelated }), 'replace')}
          theme={preference}
          onTheme={choose}
        />
        {savedAt !== null && (
          <p className="saved-map">
            Saved map · <time dateTime={savedAt}>{momentText(new Date(savedAt), new Date())}</time>
          </p>
        )}
        {failures.map(
          (shown, stage) =>
            shown !== null && (
              <div key={stage} className="error" role="alert">
                <strong>{shown.code}</strong> {shown === view.refreshFailure && view.savedAt !== null ? 'Failed to fetch fresh map. ' : ''}{shown.message}
              </div>
            ),
        )}
        {graph !== null && <MapPath graph={previous?.from ?? graph} at={at} notice={refreshing || view.refreshFailure !== null || refresh === null ? null : describeDiff(refresh.diff)} onOpen={openMap} />}
        <main className="canvas">
          {!replacing && map !== null && map.flow.nodes.length === 0 && <Empty at={at} />}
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
                onOpenPlate={openPlate}
                onTogglePlate={togglePlate}
              />
            </ReactFlowProvider>
          )}
        </main>
        <Tooltip />
      </div>
    </ThemeContext.Provider>
  );
}

function moveTo(view: View, next: UrlState): View {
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

const namesTheGone = (graph: Graph, url: UrlState) => toSearch(withoutTheGone(graph, url)) !== toSearch(url);

function withoutTheGone(graph: Graph, url: UrlState): UrlState {
  const known = new Set([...graph.issues, ...graph.external].map((issue) => issue.id));
  return {
    ...url,
    at: pathTo(graph, url.at).length === 0 ? null : url.at,
    focus: url.focus !== null && known.has(url.focus) ? url.focus : null,
    expanded: url.expanded.filter((id) => known.has(id)),
  };
}

function isDrawn(graph: Graph, { at, focus, expanded }: UrlState): boolean {
  if (focus === null || !graph.issues.some((issue) => issue.id === focus)) return true;
  const home = homeOf(graph, focus);
  return home === at || (home !== null && expanded.includes(home) && homeOf(graph, home) === at);
}

const prefersReducedMotion = () => window.matchMedia(REDUCED_MOTION).matches;
const pause = (ms: number) => new Promise<void>((done) => setTimeout(done, ms));

function landed(refresh: Refresh | null, shown: Layout | null, loaded: Layout['loaded'], reduced: boolean): Cascade | null {
  const before = valueOf(shown?.loaded ?? null);
  const after = valueOf(loaded);
  if (refresh === null || shown?.graph !== refresh.from || before === null || after === null) return null;
  return planCascade(refresh.diff, before.flow, after.flow, reduced);
}

function readOf(projects: Loaded<Project[]> | null): ProjectList {
  if (projects === null) return 'loading';
  return failureOf(projects) === null ? 'ready' : 'failed';
}

function Empty({ at }: { at: string | null }) {
  const what = at === null ? 'This Project has no open tickets.' : 'Everything inside this ticket is closed.';
  return <p className="placeholder">{what} The map leaves out what closed more than 3 days ago; Linear still has it.</p>;
}

function Placeholder({ url, loading }: { url: UrlState; loading: boolean }) {
  if (url.team === null) return <p className="placeholder">Choose a team to list its Projects.</p>;
  if (url.project === null) return <p className="placeholder">Choose a Project to draw its map.</p>;
  return <p className="placeholder">{loading ? 'Loading the Project map…' : 'The map could not be drawn.'}</p>;
}
