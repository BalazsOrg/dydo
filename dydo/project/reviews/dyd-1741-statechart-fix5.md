---
area: project
type: reference
---

# DYD-3326 - Statechart rebuild, round 5 fix

Closes [DYD-4906](https://linear.app/bodnar-balazs/issue/DYD-4906)'s blocker
([DYD-4910](https://linear.app/bodnar-balazs/issue/DYD-4910)) and its shoulds 1 and 3
([DYD-4911](https://linear.app/bodnar-balazs/issue/DYD-4911)). Tests and records only. It is the author's;
it claims no independent review.

## The blocker: a build before any test had a folder

`EndToEndFixture` looked for `bin/Debug/net10.0/dydo.dll` and, when it was missing, ran `dotnet build -c Debug`
with the machine's settings. A setting such as `BaseOutputPath` could send that build anywhere. The fixture now
takes the dydo the build put beside the tests, in the configuration they run in. When its DLL, runtime
configuration, dependency list or executable is missing it stops, and names each missing file. It starts no process.

**Who uses it.** The process classes in `EndToEnd/`, `CompletionsTests`, `DenylistProcessTests`,
`GuardShellBoundsTests` and the statechart classes. All ran, below.

**Other fixtures.** The test project was searched once for process starts, module initializers, assembly,
collection and class fixtures, and scenario hooks. No other one starts a build or a tool before a test has its folder:

| Where | What it starts, and when |
|---|---|
| `ViewerPackTests` | the .NET SDK, with an environment of its own, after its folder exists |
| `DotnetMemberOrderFixTests` | the .NET SDK, after its folder exists, but with the machine's environment. Outside this ticket; reported to its officer |
| `NodeTestGuardTests` | `pwsh`, after its folder exists |
| `MapProcess`, `CliScenario` | the dydo loaded beside the tests; no build |
| `DeveloperProfileGuard` | nothing; it reads the shell profiles before the first test and after the last |

## One platform name

`StatechartRows.Rid` was checked for the fixtures, while a started dydo asked .NET again. With
`DOTNET_RUNTIME_ID=linux-arm64` on an x64 machine the two disagreed. The sandbox now hands dydo the same checked
name, which has to be a Linux name the lock holds. The runtime rows still name others on purpose.

## Texts

[The round 4 record](./dyd-1741-statechart-fix4.md) now calls its table what it is, a finite list of what was
checked, and holds the three values it lacked. `StatechartSandbox`, `StatechartProcessEnvironment`,
`StatechartFixtureTests` and [the rebuild record](./dyd-1741-statechart-rebuild.md) name their exceptions.
No proof shows that another operating system is refused.

**Open.** `DOTNET_SYSTEM_IO_DISABLEFILELOCKING=1` on the test host turns .NET's file locks off before a row
begins. The rows that hold a lock then prove nothing; the install-lock row fails, the cancellation rows pass.
Nothing is written outside a row. It belongs with DYD-3536 and DYD-3575.

## Red-check record

Release, scratch copy, one exact edit each, original bytes written back.

| Plant | Selection | Red run |
|---|---|---|
| E1 a missing build is not noticed | `EndToEndFixtureTests` | 3 of 3 |
| E2 only `dydo.dll` is looked for | the same | 3 of 3 |
| E3 dydo is not told the row's runtime name | `StatechartFixtureTests` | 1 of 12: the environment row |
| E4 a Windows runtime name is taken | the same | 1 of 12: `win-x64` |

## Runs

Local Linux x64, from fresh copies that held no build:

- Release, the other users of the fixture: 145 passed, 0 failed, 0 skipped. No Debug build of dydo existed afterwards.
- Debug, the same classes: 145 passed, 0 failed, 0 skipped.
- Release, the statechart classes: 125 passed, 0 failed, 0 skipped. No Debug build of dydo existed afterwards.
- The same with `DOTNET_RUNTIME_ID=linux-arm64` on the test host: 125 passed, 0 failed, 0 skipped.
- The full suite is hosted CI's; its result is on DYD-3326. No coverage or mutation campaign ran on this change.

## Related

- [The rebuild record](./dyd-1741-statechart-rebuild.md)
- [Round 4 fix](./dyd-1741-statechart-fix4.md)
