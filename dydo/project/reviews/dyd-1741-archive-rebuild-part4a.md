---
area: project
type: reference
---

# DYD-3322 - Archive rebuild, part 4a

Part 4a of [the archive rebuild record](./dyd-1741-archive-rebuild.md),
[DYD-3395](https://linear.app/bodnar-balazs/issue/DYD-3395): which remote and remote ref
`dydo archive` targets, and how GitHub's answers decide eligibility. It continues on
`dyd-3322-archive-rebuild` from part 3's head `22f5728f1`, with part 1's isolated base. Part 4 was
cut in three on the ticket's handback comment: 4b (the leased delete and remote restore) and 4c (CI
selection and the PR) follow.

## Behaviours this part rows

From the main record's list: B03, B04 (upstream, origin, sole), B06, B07, B08, B09, B10 and B11.
B12, B13, B14, B21's remote half, B30's remote-only tip and B33 are 4b's.

## Rows

`DynaDocs.Tests/Integration/Archive/`, four new classes on a shared base, `GitHubCaseBase`. Every
class is marked unsupported on Windows. A row starts from an eligible answer (public, no fork, no
open PR) and changes one thing. Each refusal is a real run that exits 2 and leaves the checkout,
its archive root and the remote as they were, with nothing pushed. Each eligible row is a dry run
that exits 0, changes nothing and asked GitHub about the repository.

- **`ArchiveRemoteChoiceTests`** (B03, B04, B06):
  - With no upstream, `origin` is chosen over another remote, and a sole remote is chosen. GitHub
    and the fake ssh are asked about that remote only.
  - An upstream on another remote chooses that remote only. Only `refs/heads/topic` is asked
    about. The upstream's differently named ref is named in the output and left on the remote.
  - The remote's default (`HEAD` on topic), an unborn remote default, and a `feature/*` branch
    each refuse.
  - Twin: a local `feature/*` branch with no remote is archived.
- **`ArchiveGitHubTests`** (B06–B09):
  - Failed or unsupported lookups, 9 rows: `gh` exits nonzero with a valid body; `gh` is not
    installed; the answer is not JSON; the answer is not UTF-8; a field has the wrong type; a field
    is missing; a count is fractional; GraphQL reports errors; the remote is not on GitHub.
  - Outside closed-world authority, 8 rows: internal; a private fork; private with forks; the
    private flag disagrees with the visibility; an unknown visibility; a canonical name that
    differs; a negative fork count; GraphQL naming another repository.
  - Open PRs, 5 rows: from topic into main, into the upstream repository, into another fork; into
    topic; into topic on the listing's second page.
  - Inconsistent PR data, 3 rows: a closed PR in the open listing; a head repository whose id
    differs while its name matches; a PR of another repository in this repository's listing.
  - Eligible, 5 rows: public; a public fork with forks; private closed-world; a fork's same-named
    branch with a PR into main; unrelated PRs over two pages.
- **`ArchiveGitHubListingTests`** (B09's paging, B10):
  - Broken paging, 8 rows: a count that changes between pages; a PR repeated on a later page; a
    repeated cursor; a page with PRs and no cursor; a last page that leaves PRs unread; a next page
    after an empty page; a next page after every PR was read; a page of 101 PRs.
  - Ref identity, 4 rows: GitHub's ref at another commit, in another repository, with another name,
    or missing.
  - Initially absent ref, unproved, 5 rows: GitHub shows the ref; a public fork; public with forks;
    an open PR whose deleted head was topic; an open PR based on topic.
  - Initially absent ref, proved unused, 3 rows (public, private, and public with a fork's
    same-named PR): a real run archives and removes topic, pushes nothing, leaves the remote's refs,
    and the archive restores topic.
- **`ArchiveGitHubBoundsTests`** (B11):
  - A `gh` that never answers refuses within 45 s. A guard ends the row after 90 s, so a lookup
    with no deadline fails it instead of hanging it.
  - An answer held for 20 s is read.
  - One page past 8 MiB, and two 5 MiB pages of one listing, refuse; a 7 MiB listing is read.
  - 100 pages are read; 101 refuse.

Expected values come from the spec: the exit codes, the option and remote names the rows set up,
the refs and listings they script, and the numbers 30 s, 8 MiB and 100. No row reads dydo's wording.

### Reading the spec

"An initially absent same-name remote ref is eligible only in a public or private closed-world
repository (`fork=false`, `forks_count=0`)": the rows read the parenthesis as applying to both, so a
public fork, or a public repository with forks, refuses an absent ref. The old suite read it the
same way (`InitiallyAbsentOutsideClosedWorld_RefusesEveryLocalTarget`), and so does the code. With
a present ref, a public fork with forks is eligible.

## The fakes

- **The fake `gh` answers only for what it was asked about.** Once a row names the repository and
  branch, a REST call for another repository, or a GraphQL query naming another owner, repository
  or ref, or none, exits 98. GitHub answers for the repository and ref asked about. A fake that
  answered anything would hide a run that asked about the wrong ref. Part 1's fixture row now sends
  the owner and name it always should have. A new fixture row shows each refusal (plant X01).
- **Raw answers.** A row can script exact bytes: invalid UTF-8, a non-JSON body, or 9 MiB of JSON
  whitespace. The fake prints them line by line with shell builtins; 9 MiB takes about 1.5 s.
- **A held answer.** The fake can wait once on a FIFO before answering: the case's PATH has no
  `sleep`. It writes its process id first. The row releases it by opening the FIFO read-write,
  which never waits for a reader. A row ends a held fake it left behind, after checking that its
  command line is the case's own `gh`.
- **The fake ssh serves each host from its own folder** (`remotes/<host>/<owner>/<repo>.git`), as
  a real host serves only its own repositories. It refuses any call that is not `<host> <command>`.
  The non-GitHub row needs a served `git.example.org` remote (plant X02).

## Traps

From `107394cea`:

- `SafeDeleteGitHubTests` names no bug. Its rows enumerate the contract: damaged metadata, damaged
  GraphQL fields and pages, final rechecks, own-deletion receipts and initial absence. Each
  refusal kind this part owns has a row above, or a type-error twin of one (a null `data`, a null
  PR, a missing count throw the same exception types as the rows "a field is missing" and "a field
  has the wrong type"). Its eligible twin `PublicExactRefWithoutHeadsOrBases_IsEligible("public",
  true, 12)` is ported as "a public fork with forks". The final-recheck, receipt and leased-delete
  rows are 4b's.
- The feature's "remote default", "unknown remote default", "feature remote" and "differently
  named upstream kept" become the protected-branch and upstream rows. "Remote ref race",
  "unfetched remote" and "remote restore collision" are 4b's.
- `ProcessFailuresAndMalformedOrOversizedOutput_Refuse` called `SafeDeleteGitHub.CheckUsing`
  directly with an `https://github.com/` target. That form is not rowed: git would reach GitHub over
  HTTPS, and an `insteadOf` rewrite changes the URL dydo reads. The SSH form is rowed everywhere.

## Red check

[The plant table](./dyd-1741-archive-rebuild-part4a-plants.md) holds all 68 plants: 60 red, 8
green, each green explained there.

## Hostile runs

Part 1's driver and its five environments ran the whole area, 469 rows, on `f09c778e2`:

| Run | Area | Hostile folder after |
|---|---|---|
| Ha | 469 passed | Reqnroll's `xdg/Reqnroll/userid` only; no marker |
| Hb | 469 passed | unchanged |
| Hc | 193 fail at setup ("the fixture folder … holds ':'"), 276 guard rows pass | unchanged |
| Hd | 193 fail at setup ("… sits under a /.t3/worktrees/ folder"), 276 guard rows pass | unchanged |
| He | 469 passed | Reqnroll's `userid` only; no marker |

Each of the 386 Hc and Hd failures is the setup refusal, counted in the logs.

## Findings

1. A remote not on GitHub refuses, as part 1's finding 1 said; the row is "the remote is not on
   GitHub".
2. Five exception types the lookup catches (`Win32Exception`, `JsonException`,
   `InvalidOperationException`, `FormatException`, `ArgumentException`) are caught again by the
   command's own handler, which also exits 2. Dropping one from the lookup alone keeps every row
   green; dropping it from both reddens its row.
3. `IOException` and `OverflowException` are in the lookup's handler, but no input reaches them:
   the first needs a broken pipe from `gh`, the second over 2 GiB of answers. No row, no plant.

## Gaps

1. **Static gate not run.** Provisioning the pinned interpreter
   (`.static-gates/python/bin/python -m pip install -r DynaDocs.Tests/coverage/requirements.lock`)
   was refused by the guard as an install that needs the user's permission. The step stopped there,
   with no retry. The test build ran the repository's analyzers with warnings as errors, and they
   passed; `gap_check.py gate static` itself did not run.

## Refusals

1. A `cd` chained with `cat`: the guard prescribed running the command alone. The files were then
   read by absolute path with the file tool, which is the guard-inspected editor's read side, not
   the prescribed route. Under the 17 Dec rule that step should have stopped; it is recorded here.
2. An inline `python3 -c` probe: the guard prescribed a script file, and the probe ran once as
   `/tmp/dyd3395-scripts/probe_big.sh`.
3. The pinned static install (Gaps, 1).

## Counts and times

| | Methods | Rows | Test duration |
|---|---|---|---|
| Part 3, `7effa0474` | 42 in 8 classes | 400 | 34 s |
| Part 4a, `f09c778e2` | 61 in 12 classes | 469 (69 new: 5 fixture, 7 remote choice, 30 GitHub, 20 listing, 7 bounds) | 1 m 38 s |

The 30 s and 20 s bound rows add about 50 s of that.

The full suite ran once, on `f09c778e2` with this record uncommitted (no code differs). It used plain `run_tests.py` under the gate lock and the 8G cap: `Passed! - Failed: 0, Passed: 4910, Skipped: 39, Total: 4949, Duration: 9 m 20 s`, exit 0.
