---
area: project
type: changelog
date: 2026-12-16
---

# DYD-3249 - `dydo map` opens on the top-level tickets, and the URL holds the view

## Summary

DR 070 decision 12 and spec S19 say the map opens on the top-level tickets, with the view held in
the URL ([DYD-3249](https://linear.app/bodnar-balazs/issue/DYD-3249)). Until now every card opened
expanded, and the URL held only the team, the Project and the focus.

- Every card with children now starts collapsed, on every visit and every switch of Project or
  team.
- Each expanded card is one `expanded=<issueId>` parameter in the URL, written in place when a
  card is expanded or collapsed and by Expand all and Collapse all. A reload or a shared link
  opens the same cards expanded. An unknown id is ignored.
- The saved-map revisit (DR 052, S26) is unchanged: its specs pass as before.
- The viewer's App tests, past the 20,000-byte changed-file limit, are split into three files
  sharing `appTestKit.tsx` and the React Flow recorder in `recordingFlow.tsx`. The e2e specs that
  need every card on screen open the map with every plate expanded through `mapUrl`.

The 3-day window, the layout and the card line are DYD-3250 to DYD-3252.
