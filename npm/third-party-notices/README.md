# Third-Party Notices

One file per upstream source dydo adapts or bundles, each with its license, its pinned commits and
the dydo files that use it. Two files hold only a licence text that others point to. Copy this folder
with `skills/`: the licenses require the notices to travel with the copies.

Skills keep no credit lines of their own: an agent reads every line of a skill it loads. A credit
for a borrowed passage goes in its upstream's file here; a repository test fails CI on any
comment, credit or not, it finds in a skill file.

The dydo repository keeps this folder twice: `third-party-notices/` for the NuGet package and
`npm/third-party-notices/` for the npm package. Make every edit in both; a repository test fails CI
when the two differ.

| Notice | Covers |
|---|---|
| [Matt Pocock's Skills](mattpocock-skills.md) | skills adapted from mattpocock/skills and his “fig leaf” passage in Comment Sicko |
| [HumanLayer's Skills](humanlayer-skills.md) | `show-me`, and its material in `pr` |
| [Cursor's pstack](cursor-pstack.md) | skills adapted from cursor/plugins pstack |
| [tstack](tstack.md) | the Proof section adapted from t3dotgg/tstack |
| [React](react.md) | the `dydo map` viewer bundle |
| [React Flow](xyflow.md) | the `dydo map` viewer bundle |
| [zustand](zustand.md) | the `dydo map` viewer bundle |
| [classcat](classcat.md) | the `dydo map` viewer bundle |
| [d3](d3.md) | the `dydo map` viewer bundle |
| [elkjs](elkjs.md) | the `dydo map` viewer bundle, and the Java libraries compiled into it |
| [Eclipse Public License 2.0](epl-2.0.md) | the licence text for elkjs, the Eclipse Layout Kernel and Xtext |
| [Apache License 2.0](apache-2.0.md) | the licence text for Guava and GWT, inside elkjs |
| [.NET](dotnet.md) | System.CommandLine, System.IO.Hashing, and the runtime in the native programs |
| [Markdig](markdig.md) | the Markdown reader in the program |
| [CsToml](cstoml.md) | the TOML reader in the program |
