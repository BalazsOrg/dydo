---
area: guides
type: guide
explains:
- DynaDocs.Tests/mutation/*
- DynaDocs.Tests/.config/dotnet-tools.json
- DynaDocs.Tests/packages.lock.json
---

# Mutation Testing

A mutation campaign changes dydo's code one small edit at a time and sees whether a test fails. A change that
survives is a hypothesis for review. DYTEST runs Stryker.NET on Linux for the source files
`dytest.profile.json` lists. Nothing starts a campaign by itself, and no gate asks for one.

## Only behind the shield

A campaign runs your code with faults in it, as you. DYTEST 0.2.0 keeps it from the network and from nothing else; one
campaign on `dydo test` opened a text editor on the desktop
([DYD-4301](https://linear.app/bodnar-balazs/issue/DYD-4301)). So start one only like this, from a clean checkout:

```bash
DynaDocs.Tests/mutation/run.sh BASE    # BASE: the commit your change starts from
```

| Behind the shield, a fault | |
| --- | --- |
| opens a file or a window | It has no display and no session bus. Stand-ins for `xdg-open`, `gnome-open`, `gio` and `kfmclient` write the call down. |
| writes or deletes a file | Every disk is read-only, except `.dytest` in the checkout. `/tmp`, `/var/tmp` and `/dev` are the campaign's own. |
| ends another process | It sees only its own. |
| talks to a service of the machine, such as Docker | `/run` is empty. |
| **reads your files** | **It still can.** Nothing leaves the machine: DYTEST gives it no network. |
| **talks to a program that listens on a socket on a disk** | **It still can,** if you may. Dropbox has one in the home folder. |

Without the shield, DYTEST calls the campaign unavailable and starts nothing.

Stay with code that is harmless when it goes wrong. `Commands/TestCommand.cs` is; `Services/Merge/` runs git and has not
been tried.

## Prepare, once per machine

You need DYTEST as [Turn on DYTEST](./turn-on-dytest.md) installs it, and Bubblewrap (`/usr/bin/bwrap`).

```bash
dytest mutation setup-connectors --stack dotnet
dytest template stryker-net-prepare > /tmp/stryker-net-prepare.sh
cd DynaDocs.Tests
sh /tmp/stryker-net-prepare.sh DynaDocs.Tests.csproj ~/.nuget/NuGet/NuGet.Config ../.dytest/mutation-cache
```

The last line fills a cache of about 1 GB from the feeds that NuGet.Config names; a campaign itself fetches nothing. Run
it again when a package changes, and build `DynaDocs.Tests` before each campaign. A changed package, in `DynaDocs.Tests` or
in `DynaDocs.csproj`, also changes `DynaDocs.Tests/packages.lock.json`; commit it too.

## Read the result

| It ends with | It means |
| --- | --- |
| `complete (exit 1)`, and the feature's line names a `survivor` | Check whether the mutant changes observable behaviour before calling it a test gap. DYTEST counts survivors without naming them ([DYD-4303](https://linear.app/bodnar-balazs/issue/DYD-4303)). |
| `complete (exit 1)`, `killed` and no `survivor` | The tests notice every fault on the changed lines. It is no exit 0, because DYTEST leaves one fault open that Stryker skips itself: removing the whole method ([DYD-4302](https://linear.app/bodnar-balazs/issue/DYD-4302)). |
| `cancelled (exit 3)` | It was stopped. It says nothing about the tests. |
| `unavailable (exit 2)` | The shield, the tool or its cache is missing. The line below says which. |

An equivalent mutant needs its own [approval and reason](../project/decisions/068-gate-set-mutation-over-coverage-changed-files-only.md#amendment-2026-12-26---mutation-testing-is-a-tool).

Only faults on changed lines count, and only the tests of the file's feature run. They have to call the code in the test
process: a test that starts the built `dydo` runs the code without the fault.

A campaign on `Commands/TestCommand.cs` took about 100 seconds and 1.7 GB of memory on Nightfury (24 cores), with the four
test processes `mutation/stryker-config.json` allows. Stryker compiles all of dydo each time, so most of that is the same for
every file, and each changed file is a campaign of its own.

---

## Related

- [Testing Strategy](./testing-strategy.md)
- [Testing Measurements](./testing-measurements.md)
- [Turn on DYTEST](./turn-on-dytest.md)
