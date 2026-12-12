---
area: understand
type: context
explains:
  - Program.cs
  - Commands/CliParsing.cs
  - Commands/DydoRootCommand.cs
  - DynaDocs.csproj
  - Serialization/*JsonContext.cs
  - Services/Statechart/StatechartRequestJson.cs
  - Services/MarkdownParser*.cs
  - setup-skills.mjs
  - Commands/InitCommand*.cs
  - Services/FolderScaffolder*.cs
  - Services/ScaffoldTree*.cs
  - Services/ClaudeGuardWiring.cs
  - Commands/GuardCommand*.cs
  - Services/OffLimitsService*.cs
  - Services/GuardLift*.cs
  - Services/Bash*.cs
  - Services/ShellReader*.cs
  - Services/ShellDialect.cs
  - Services/ShellScript.cs
  - Services/CommandPosition*.cs
  - Services/DydoInvocationScanner*.cs
  - Services/PrCallScanner.cs
  - Services/FileOperation*.cs
  - Utils/GlobMatcher.cs
  - Models/HookInput*.cs
  - Models/ToolInputData.cs
  - Models/WriteTarget*.cs
  - Services/Config*.cs
  - Utils/ConfigFileLocator.cs
  - Models/DydoConfig.cs
  - Models/StructureConfig.cs
  - Models/NudgeConfig.cs
  - Commands/Check*.cs
  - Commands/Fix*.cs
  - Commands/Index*.cs
  - Commands/Graph*.cs
  - Services/Doc*.cs
  - Services/Frontmatter*.cs
  - Utils/FrontmatterParser.cs
  - Services/AnchorExtractor*.cs
  - Services/LinkExtractor*.cs
  - Services/LinkResolver*.cs
  - Utils/PathUtils*.cs
  - Utils/PathContainment.cs
  - Models/DocFile.cs
  - Models/Frontmatter.cs
  - Models/Link*.cs
  - Models/ValidationResult.cs
  - Models/Violation*.cs
  - Services/IndexGenerator*.cs
  - Services/Explains*.cs
  - Rules/**
  - Commands/MapCommand*.cs
  - Commands/SurveyCommand*.cs
  - Services/Map/**/Linear*.cs
  - Services/Map/**/Map*.cs
  - Services/Map/Contract/**
  - Services/Survey/**
---

# About This Project

DynaDocs (dydo) is a documentation, skill-authoring, and guardrail framework for AI coding assistants.
It makes durable project context explicit and versioned, then authors shared methods as native skills
for coding agent runtimes. Linear owns live project management; dydo/Git owns knowledge, temporary feature specs and reviewed proof.

This repository is both the dydo implementation and a living example of its documentation model. Claude
Code and Codex own runtime identity, permissions, process lifecycle, worktree isolation, and native
agent coordination.

## What dydo does

- **Documentation as memory** - agents onboard from structured, reviewable project knowledge.
- **Native skill authoring** - skills are plain `skills/<category>/<name>/` folders, edited
  directly and exposed flat through each host's discovery roots by `setup-skills.mjs`; there is no
  compile step.
- **Guard enforcement** - `dydo guard` applies universal off-limits rules and project nudges.
- **Documentation tooling** - `dydo check`, `dydo fix`, indexes, and graph commands keep knowledge usable.
- **Reviewed delivery knowledge** - Decisions, audits, and assimilation evidence remain in Git.

dydo does not manage Linear objects or mirror their state. A fresh project scaffolds durable knowledge,
with optional [working specs](../reference/working-specs/_working-specs.md); FutureFeatures live in Linear.

## Technology

The product is a .NET 10 CLI with Native AOT, System.CommandLine, Markdig, and source-generated JSON.
Markdown and JSON are durable local state; Linear remains the external system of record for current work.

## Related

- [Architecture](./architecture.md) - Component and boundary overview
- [DynaDocs](../reference/about-dynadocs.md) - Product overview and setup
- [Work Model](./work-model.md) - Linear/Git operating standard
