# The map's sample boards

Where these files come from, for whoever captures or changes them.

Fixtures in the `dydo map` HTTP API contract shape (plan §3), captured 2026-09-25 through the Linear
MCP (list_issues per Project and team, get_issue with relations per Project issue), keeping only
contract fields; the assignee is the display name.

Fields the MCP does not expose were derived deterministically:

- `state.color`: the MCP lists statuses without colours, so each Dydo status name maps to one fixed
  colour from Linear's palette (Backlog #bec2c8, FutureFeature #a3a7ae, Todo #e2e2e2,
  In Progress #f2c94c, Implementing #f2994a, In Review #26b5ce, Ready to Merge #4cb782,
  Done #5e6ad2, Canceled and Duplicate #95a2b3). `state.type` is the MCP's statusType.
- Relation `id`: the MCP gives no relation id, so each is a UUIDv5 (URL namespace) of
  `dydo-map-fixture/<type>/<from>/<to>`; a related pair is ordered by issue id. `blocks` runs from
  the blocker to the blocked issue; duplicate and similar relations are not captured.
- `team.key` comes from the identifier prefix; `external` holds the non-archived far ends outside the
  Project, looked up in the team's issue list.

`graph-scenario.json` is P-DYD-20 plus hand-built additions that make every AC2-AC4 case certain:
DYD-9001 (an assigned Todo), DYD-261 (Done) blocks DYD-267 (a closed blocker), external DYD-217
(In Progress, with a Project) blocks DYD-271, and external DYD-198 (Canceled, no Project) blocks
DYD-272. DYD-268 is the pickable issue; graph-scenario-assigned.json gives it an assignee and
graph-scenario-blocked.json adds its open blocker DYD-263.

`graph-scenario-refreshed.json` is what a Refresh of graph-scenario.json finds (DYD-289): DYD-263,
DYD-264 and DYD-265 move on a status, DYD-268 is taken (In Progress, assigned, no longer pickable),
DYD-266 is renamed, DYD-262 and DYD-9001 are gone, DYD-290 and DYD-291 (under DYD-265) are new with
UUIDv5 ids of `dydo-map-fixture/issue/<identifier>`, DYD-264 blocks DYD-290 which blocks DYD-291, and
DYD-270 no longer blocks DYD-266.

`createdAt`, `closedAt` and `work` are not in the files; `loadGraph` derives them.

`labels` (DYD-303) are each issue's real labels, captured 2026-10-02 through the Linear MCP
(list_issues with labels, in Linear's order), coloured as list_issue_labels gives the Dydo workspace's
labels: AFK #30A46C, HITL #F76B15, Feature #BB87FC, Bug #EB5757, Question #F2C94C, Research #95A2B3,
Merge #4EA7FC, Enablement #26B5CE, Inquisition #5E6AD2, Walkthrough #C69C6D, Grilling #D4A017 and the
retired Needs human #F5A623. The scenario files hand-build the card cases: DYD-9001 has none, DYD-269
three whose last (Needs human) does not fit, DYD-270 three short ones that fit side by side, DYD-271
five whose first three by name fit, and DYD-272 the long hand-made label "Blocked upstream on Linear
archived-relation semantics" (#D4A017) beside Merge; the refresh gives DYD-266 Needs human.

`projects-dydo.json` holds the team's Projects captured 2026-09-27 through the Linear MCP
(list_projects with targetDate, completedAt and canceledAt), plus hand-built Projects whose URLs end
in `-fixture` and whose ids are UUIDv5 (URL namespace) of `dydo-map-fixture/project/<name>`. They
give the picker every case: each open status type with past, future and undated target dates
(relative to the e2e clock, 2026-09-27), more than five completed Projects and a target in another year.
