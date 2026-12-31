# Setup-animatic provenance

Source: [mattpocock/skills, skills/in-progress/setup-animatic](https://github.com/mattpocock/skills/tree/71009050da79506823464512ee76d71bbc014ce1/skills/in-progress/setup-animatic),
commit `71009050da79506823464512ee76d71bbc014ce1`, the head of the open pull request
[#1422](https://github.com/mattpocock/skills/pull/1422), the same pin as `../animatic/`. MIT,
Copyright (c) 2026 Matt Pocock; the license text is in the repository's
`third-party-notices/mattpocock-skills.md`.

`agents/openai.yaml` is byte-identical to upstream. The Markdown files carry light dydo tailoring,
nothing more:

- The config lives at `dydo/reference/animatic.md`, in place of `docs/agents/animatic.md`, and the
  seed `animatic.md` carries dydo frontmatter so `dydo check` passes. A style sheet moves to
  `dydo/reference/animatic.css` with it, recorded as `--css "<repo>/dydo/reference/animatic.css"`,
  since every command runs outside the repo and `--css` resolves against the working directory; the
  quotes keep a repository path with a space in one argument.
- In place of the `## Agent skills` pointer in `CLAUDE.md` or `AGENTS.md`, the skill adds one
  Contents line to `dydo/reference/_reference.md` when it is missing.
- An existing config, dydo's shipped default included, gives the recommended answers.
- Each candidate voice gets its own sample file for comparison.
- Both skills check local readiness before use. Each acquisition needs its own
  direct approval and step identifier. The CLI configures npm to skip ONNX Runtime CUDA
  downloads during package setup. The screenshot recipe uses the animatic CLI to find
  the same local Playwright as rendering, including in numbered projects.
- `VOICE.md` gives Kokoro's first install as about 470MB with its runtime and model, where upstream
  gives 90MB, the model alone.

dydo ships a default config built from the seed: `Scaffold/dydo/reference/animatic.md`, which
`dydo init` writes, with local Kokoro `af_heart` as its voice so that no line leaves the machine.
