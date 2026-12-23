---
area: project
type: reference
---

# DYD-3322 - Archive rebuild, part 4a plants

The plant table of [part 4a](./dyd-1741-archive-rebuild-part4a.md), kept apart for size.

The driver is kept out of the repo and copies part 1's mechanism: each plant is one or more exact
source edits; every anchor must occur exactly once; the named tests run through `run_tests.py`
under the gate lock and the 8G cap; the bytes are restored and their hash checked. A compile or
analyzer error counts as a build error, not a result. After each round, `git status` was clean.

- **r1** ran every plant on `ba8f9ed5a`. Four plants failed to build on the analyzers (an unused
  member, an unused parameter, a nested ternary) and one hung: the 10 s deadline plant ended the
  held `gh` before the row released it, and the release then waited for a reader for the whole
  hour. Nothing was left running.
- **r2** ran on `f09c778e2`, which fixed the release, added the 90 s guard, replaced the
  inconsistent-head row (P06 was green: the row's name mismatch was also caught by the identity
  check) and added the public-fork twin. It reran the four rebuilt plants, the new F08 and B01c,
  and every plant whose rows changed. The table cites r2 for those and r1 for the rest; between the
  two commits no other row changed, and `FakeGitHub.cs` changed only in `Release`, which only the
  bound rows call.

Plant groups: R remote choice, D protected targets, G and E failed lookups and their exception
types, M repository authority, P pull requests, PG paging, F ref identity and absence, B bounds, X
the fakes.

| Plant | Planted in | Tests | Run | Result | First failure |
|---|---|---|---|---|---|
| R01-upstream-ignored | SafeDeleteRepository | Upstream | r1 | RED 1/1 | Expected success but got exit code 2. |
| R02-origin-not-preferred | SafeDeleteRepository | NoUpstream | r1 | RED 1/2 | Expected success but got exit code 2. |
| R03-sole-remote-not-chosen | SafeDeleteRepository | NoUpstream | r1 | RED 1/2 | Assert.NotEmpty() Failure: Collection was empty |
| R04-upstream-not-reported | SafeDeleteService | Upstream | r2 | RED 1/1 | Assert.Contains() Failure: Sub-string not found |
| R05-upstream-ref-targeted | SafeDeleteService | Upstream | r2 | RED 1/1 | Expected success but got exit code 2. |
| D01-remote-default-unprotected | SafeDeleteRepository | ProtectedRemoteBranch | r1 | RED 1/3 | Assert.Equal() Failure: Strings differ |
| D02-unknown-default-accepted | SafeDeleteRepository | ProtectedRemoteBranch | r1 | RED 1/3 | Assert.Equal() Failure: Strings differ |
| D03a-feature-unchecked-before-gh | SafeDeleteService | ProtectedRemoteBranch | r1 | GREEN 0/3 |  |
| D03b-feature-unchecked-everywhere | SafeDeleteGitHub, SafeDeleteService | ProtectedRemoteBranch | r1 | RED 1/3 | Assert.Equal() Failure: Strings differ |
| D04-local-feature-refused | SafeDeleteRepository | LocalFeatureBranch | r1 | RED 1/1 | Expected success but got exit code 2. |
| G01-gh-exit-ignored | SafeDeleteGitHub | FailedOrUnsupportedLookup | r1 | RED 1/9 | Assert.Equal() Failure: Strings differ |
| G02-graphql-errors-ignored | SafeDeleteGitHub | FailedOrUnsupportedLookup | r1 | RED 1/9 | Assert.Equal() Failure: Strings differ |
| G03-other-host-accepted | SafeDeleteGitHub | FailedOrUnsupportedLookup | r1 | RED 1/9 | the remote is not on GitHub: exit 0 |
| E04-key-not-found-escapes | SafeDeleteGitHub | FailedOrUnsupportedLookup | r1 | RED 1/9 | a field is missing: exit 1 |
| E05-cancellation-escapes | SafeDeleteGitHub | LookupPastThirtySeconds | r2 | RED 1/1 | a lookup that never answers: exit 1 |
| M01a-internal-line-dropped | SafeDeleteGitHub | RepositoryOutsideClosedWorldAuthority | r1 | GREEN 0/8 |  |
| M01b-internal-accepted | SafeDeleteGitHub | RepositoryOutsideClosedWorldAuthority | r1 | RED 1/8 | Assert.Equal() Failure: Strings differ |
| M02-unknown-visibility-accepted | SafeDeleteGitHub | RepositoryOutsideClosedWorldAuthority | r1 | RED 1/8 | Assert.Equal() Failure: Strings differ |
| M03-private-fork-accepted | SafeDeleteGitHub | RepositoryOutsideClosedWorldAuthority | r1 | RED 1/8 | Assert.Equal() Failure: Strings differ |
| M04-private-with-forks-accepted | SafeDeleteGitHub | RepositoryOutsideClosedWorldAuthority | r1 | RED 1/8 | Assert.Equal() Failure: Strings differ |
| M05-private-flag-unchecked | SafeDeleteGitHub | RepositoryOutsideClosedWorldAuthority | r1 | RED 1/8 | Assert.Equal() Failure: Strings differ |
| M06-negative-forks-accepted | SafeDeleteGitHub | RepositoryOutsideClosedWorldAuthority | r1 | RED 1/8 | Assert.Equal() Failure: Strings differ |
| M07-canonical-name-unchecked | SafeDeleteGitHub | RepositoryOutsideClosedWorldAuthority | r2 | RED 1/8 | Assert.Equal() Failure: Strings differ |
| M08-graphql-repository-unchecked | SafeDeleteGitHub | RepositoryOutsideClosedWorldAuthority | r1 | RED 1/8 | Assert.Equal() Failure: Strings differ |
| P01-head-association-accepted | SafeDeleteGitHub | OpenPullRequest | r1 | RED 3/5 | Assert.Equal() Failure: Strings differ |
| P02-base-unprotected | SafeDeleteGitHub | OpenPullRequest, InitiallyAbsentRef | r1 | RED 3/10 | Assert.Equal() Failure: Strings differ |
| P03-own-head-unprotected | SafeDeleteGitHub | InitiallyAbsentRef | r1 | RED 1/5 | an open PR's deleted head was topic: exit 0 |
| P04-fork-same-name-refused | SafeDeleteGitHub | CompleteEligibility, InitiallyAbsentRef | r2 | RED 2/8 | a fork's same-named branch has a PR into main: exit 2 |
| P05-state-unchecked | SafeDeleteGitHub | InconsistentPullRequest | r2 | RED 1/3 | Assert.Equal() Failure: Strings differ |
| P06-head-identity-unchecked | SafeDeleteGitHub | InconsistentPullRequest | r2 | RED 1/3 | Assert.Equal() Failure: Strings differ |
| P07-own-base-repository-unchecked | SafeDeleteGitHub | InconsistentPullRequest | r2 | RED 1/3 | Assert.Equal() Failure: Strings differ |
| P08-later-pages-unread | SafeDeleteGitHub | OpenPullRequest, CompleteEligibility | r2 | RED 2/10 | Assert.Contains() Failure: Filter not matched in collection |
| PG01-count-change-accepted | SafeDeleteGitHub | BrokenPaging | r1 | RED 1/8 | Assert.Equal() Failure: Strings differ |
| PG02-repeated-id-accepted | SafeDeleteGitHub | BrokenPaging | r1 | RED 1/8 | Assert.Equal() Failure: Strings differ |
| PG03-repeated-cursor-accepted | SafeDeleteGitHub | BrokenPaging | r1 | RED 1/8 | Assert.Equal() Failure: Strings differ |
| PG04-missing-cursor-accepted | SafeDeleteGitHub | BrokenPaging | r1 | RED 1/8 | Assert.Equal() Failure: Strings differ |
| PG05-terminal-count-unchecked | SafeDeleteGitHub | BrokenPaging | r1 | RED 1/8 | Assert.Equal() Failure: Strings differ |
| PG06-next-after-empty-page-followed | SafeDeleteGitHub | BrokenPaging | r1 | RED 1/8 | Assert.Equal() Failure: Strings differ |
| PG07-next-after-all-read-followed | SafeDeleteGitHub | BrokenPaging | r1 | RED 1/8 | Assert.Equal() Failure: Strings differ |
| PG08-oversized-page-accepted | SafeDeleteGitHub | BrokenPaging | r1 | RED 1/8 | Assert.Equal() Failure: Strings differ |
| F01-oid-unchecked | SafeDeleteGitHub | RefIdentity | r1 | RED 1/4 | Assert.Equal() Failure: Strings differ |
| F02-ref-repository-unchecked | SafeDeleteGitHub | RefIdentity | r2 | RED 1/4 | Assert.Equal() Failure: Strings differ |
| F08-public-fork-with-ref-refused | SafeDeleteGitHub | CompleteEligibility | r2 | RED 1/5 | a public fork with forks: exit 2 |
| F03-ref-name-unchecked | SafeDeleteGitHub | RefIdentity | r1 | RED 1/4 | Assert.Equal() Failure: Strings differ |
| F04-missing-ref-line-dropped | SafeDeleteGitHub | RefIdentity | r1 | GREEN 0/4 |  |
| F05-appeared-ref-accepted | SafeDeleteGitHub | InitiallyAbsentRef | r1 | RED 1/5 | GitHub shows the ref: exit 0 |
| F06-absence-outside-closed-world-accepted | SafeDeleteGitHub | InitiallyAbsentRef | r1 | RED 2/5 | a public repository with forks: exit 0 |
| F07-proved-absence-refused | SafeDeleteGitHub | InitiallyAbsentRef | r1 | RED 3/3 | Expected success but got exit code 2. |
| B01a-deadline-120s | SafeDeleteGitHub | LookupPastThirtySeconds | r2 | RED 1/1 | the run was still waiting on gh after 90 s |
| B01b-deadline-10s | SafeDeleteGitHub | LookupAnsweredInsideThirtySeconds | r2 | RED 1/1 | an answer after 20 seconds: exit 2 |
| B01c-no-deadline | SafeDeleteGitHub | LookupPastThirtySeconds | r2 | RED 1/1 | the run was still waiting on gh after 90 s |
| B02a-budget-16MiB | SafeDeleteGitHub | ResponsePastEightMiB | r1 | RED 2/2 | Assert.Equal() Failure: Strings differ |
| B02b-budget-per-response | SafeDeleteGitHub | ResponsePastEightMiB | r1 | RED 1/2 | Assert.Equal() Failure: Strings differ |
| B02c-budget-4MiB | SafeDeleteGitHub | ResponseUnderEightMiB | r1 | RED 1/1 | a 7 MiB listing: exit 2 |
| B03a-pages-101 | SafeDeleteGitHub | Listing | r1 | RED 1/2 | Assert.Equal() Failure: Strings differ |
| B03b-pages-99 | SafeDeleteGitHub | Listing | r1 | RED 2/2 | 100 pages: exit 2 |
| X01-fake-gh-ignores-the-scope | FakeGitHub | FakeGh | r2 | RED 4/5 | another repository's metadata |
| X02-fake-ssh-ignores-the-host | ArchiveHost | FailedOrUnsupportedLookup | r1 | RED 1/9 | git push -q origin main failed in /tmp/dydo-integration-test |
| E-Win32-github-handler | SafeDeleteGitHub | FailedOrUnsupportedLookup | r1 | GREEN 0/9 |  |
| E-Win32-both-handlers | SafeDeleteGitHub, SafeDeleteService | FailedOrUnsupportedLookup | r1 | RED 1/9 | gh is not installed: exit 1 |
| E-Json-github-handler | SafeDeleteGitHub | FailedOrUnsupportedLookup | r1 | GREEN 0/9 |  |
| E-Json-both-handlers | SafeDeleteGitHub, SafeDeleteService | FailedOrUnsupportedLookup | r1 | RED 1/9 | the answer is not JSON: exit 1 |
| E-InvalidOperation-github-handler | SafeDeleteGitHub | FailedOrUnsupportedLookup | r1 | GREEN 0/9 |  |
| E-InvalidOperation-both-handlers | SafeDeleteGitHub, SafeDeleteService | FailedOrUnsupportedLookup | r1 | RED 1/9 | a field has the wrong type: exit 1 |
| E-Format-github-handler | SafeDeleteGitHub | FailedOrUnsupportedLookup | r1 | GREEN 0/9 |  |
| E-Format-both-handlers | SafeDeleteGitHub, SafeDeleteService | FailedOrUnsupportedLookup | r1 | RED 1/9 | a count is fractional: exit 1 |
| E-Argument-github-handler | SafeDeleteGitHub | FailedOrUnsupportedLookup | r1 | GREEN 0/9 |  |
| E-Argument-both-handlers | SafeDeleteGitHub, SafeDeleteService | FailedOrUnsupportedLookup | r1 | RED 1/9 | the answer is not UTF-8: exit 1 |

60 red, 8 green.

## The greens

Each green row's promise held through a check the plant left in place:

- **D03a** drops the command's own `feature/*` check. The lookup's check refuses it. **D03b** drops
  both and is red.
- **M01a** drops the internal-visibility line. The unknown-visibility check then refuses
  `internal`. **M01b** drops both and is red.
- **F04** drops the "absent ref" check for a present ref GitHub calls missing. Reading the null
  ref's fields then throws `InvalidOperationException`, which the lookup also refuses. No input
  reaches past that.
- **E-…-github-handler**, five plants, each drop one exception type from the lookup's handler. The
  command's own handler catches the same type and exits 2 with nothing changed. Each
  **E-…-both-handlers** plant drops it from both, and is red. `KeyNotFoundException` and
  `OperationCanceledException` are in the lookup's handler only, so E04 and E05 are red alone.
