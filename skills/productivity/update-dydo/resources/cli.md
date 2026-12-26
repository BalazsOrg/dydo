# Update the CLI

Bring the machine's `dydo` to new, and end with exactly one copy. The guard hook starts `dydo` by name in
every open session, and a call it cannot judge goes through. So remove no old copy before this session
finds the new one.

1. **Install new.**

   | The machine | Do |
   | -- | -- |
   | `dotnet tool list -g` lists `dydo.any` | `dotnet tool update -g dydo.any` |
   | has the .NET 10 SDK, and is Linux or macOS, or `dotnet --list-runtimes` shows Microsoft.NETCore.App 10.0.16 or a later 10.x | `dotnet tool update -g dydo` when `dotnet tool list -g` lists dydo, else `dotnet tool install -g dydo` |
   | any other | unpack the archive for its platform from new's GitHub release, over an older archive's copy or into a folder of its own; it needs no .NET |

2. **Prove that copy by its path**, not by its name: `<its folder>/dydo version` prints new. A dotnet tool
   is in `~/.dotnet/tools`. When it answers ``version `GLIBC_2.34' not found``, this Linux is too old for the native
   program: `dotnet tool uninstall -g dydo`, then `dotnet tool install -g dydo.any`, which needs the runtime above.
3. **Find it by name.** `which -a dydo` (Windows: `where.exe dydo`) lists every copy this session finds;
   the first one answers. When the new copy is not among them, ask the user to add its folder to `PATH` and
   restart this session and every other open one: a running session keeps its old `PATH`. Wait, then look
   again.
4. **Remove every other copy.** npm's, when `npm ls -g dydo` lists one: `npm uninstall -g dydo`; npm has no
   dydo after 3.5.1. The dotnet tool, when you took the archive and `dotnet tool list -g` lists it:
   `dotnet tool uninstall -g dydo`. An older archive's copy: ask the user to delete it.
5. **Check.** `which -a dydo` lists the new copy alone, and `dydo version` prints new.
