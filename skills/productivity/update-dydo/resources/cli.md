# Update the CLI

Bring the machine's `dydo` to new, and end with exactly one copy that answers to `dydo`. Install the new
copy before you remove an old one, so the machine never lacks a `dydo`.

1. **Install new.** Take the first line that fits.

   | The machine | Do |
   | -- | -- |
   | `dotnet tool list -g` lists dydo | `dotnet tool update -g dydo` |
   | has the .NET 10 SDK, and `dotnet --list-runtimes` shows Microsoft.NETCore.App 10.0.14 or a later 10.x | `dotnet tool install -g dydo` |
   | any other | unpack the archive for its platform from new's GitHub release into a folder of its own; it needs no .NET |

2. **Prove that copy by its path**, not by its name: `<its folder>/dydo version` prints new. A dotnet tool
   is in `~/.dotnet/tools`. If it stops with "You must install or update .NET", the runtime is missing: take
   the archive, and once that runs, `dotnet tool uninstall -g dydo`.
3. **Remove npm's copy** when `npm ls -g dydo` lists one, whichever line you took: `npm uninstall -g dydo`.
   npm has no dydo after 3.5.1. Replace an older archive's copy with the new one, too.
4. **Check the name.** In a new shell, `dydo version` prints new. If not, `command -v dydo` (Windows:
   `where.exe dydo`) shows the copy that answers, or none. The new copy's folder is then missing from
   `PATH` or comes after another: tell the user which folder to put first, and wait until the check holds.
