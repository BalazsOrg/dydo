# Update the CLI

Bring the machine's `dydo` to new, and end with exactly one copy. The guard hook starts `dydo` by name in
every open session, and a call it cannot judge goes through. So never replace a working copy with one that
has not started on this machine, and remove no old copy before this session finds the new one.

1. **Choose the way.**

   | The machine | Take |
   | -- | -- |
   | has a .NET SDK 10 or later (`dotnet --list-sdks`) | the .NET tool: go on with 2 |
   | has none, and is macOS or Linux with glibc 2.27 or later on x64 or arm64, or Windows on x64 | the archive for its platform from new's GitHub release, which needs no .NET: unpack it into a new folder of its own, then go on with 4 |
   | any other | stop: ask the user to install the .NET 10 SDK |

2. **Start new beside the old one.** Install it into an empty temp folder and run it there:

   ```bash
   dotnet tool install dydo --version <new, without its v> --tool-path <temp folder>
   <temp folder>/dydo version
   ```

   Go on only when it prints new. When it also prints a `WARNING` that names the machine's .NET, go on all the same: the
   guard works there. Tell the user that `dydo map`, `survey`, `usage`, `merge` and `statechart resume` refuse to run until
   they install .NET runtime 10.0.16 or a later 10.x. When it does not print new, stop, tell the user, and leave the working
   copy alone:
   - `You must install or update .NET`: on Windows, on Alpine Linux, and on any processor but x64 and arm64, dydo
     runs on the machine's .NET, and this one has no .NET 10 runtime. The user installs 10.0.16 or a later 10.x. Then try again.
   - A package such as `dydo.linux-x64` is not found: the NuGet source is a mirror without it, or the release is
     still being published. The mirror needs `dydo` and the package for each platform, all of new's version.
3. **Replace the old one.** `dotnet tool update -g dydo --version <new, without its v>` when `dotnet tool list -g`
   lists dydo, else `dotnet tool install -g dydo` with the same version. When it is cut off, run it again at once:
   until then there may be no `dydo`. Delete the temp folder.
4. **Prove that copy by its path**, not by its name: `<its folder>/dydo version` prints new. A dotnet tool
   is in `~/.dotnet/tools`.
5. **Find it by name.** `which -a dydo` (Windows: `where.exe dydo`) lists every copy this session finds;
   the first one answers. When the new copy is not among them, ask the user to add its folder to `PATH` and
   restart this session and every other open one: a running session keeps its old `PATH`. Wait, then look
   again. A tool that only a project's `dotnet-tools.json` names is not on `PATH`, so the hook does not find it.
6. **Remove every other copy.** npm's, when `npm ls -g dydo` lists one: `npm uninstall -g dydo`; npm has no
   dydo after 3.5.1. The dotnet tool, when you took the archive and `dotnet tool list -g` lists it:
   `dotnet tool uninstall -g dydo`. A dotnet tool in a folder of its own, when `dotnet tool list --tool-path <its
   folder>` lists dydo: `dotnet tool uninstall dydo --tool-path <its folder>`. An older archive's copy: ask the user
   to delete it.
7. **Check.** `which -a dydo` (Windows: `where.exe dydo`) lists the new copy alone, and `dydo version` prints new.
   Then prove it where the hook runs, in a project whose guard hook is wired: make the tool call `python3 -c pass`.
   dydo refuses it with `BLOCKED: Dangerous command pattern detected` and names inline interpreter execution. A
   refusal in other words is another program's and proves nothing. When dydo does not refuse, or the host reports
   a failed hook, the guard is off: tell the user at once.
