# Matt Pocock's Skills

Several dydo skills contain adaptations of material from
[mattpocock/skills](https://github.com/mattpocock/skills), originally pinned at commit
`6654f6b60cd9d5be8b54c6fafe44346dabeb3b76`, except for portions that a later section of this notice
repins. The skill files carry no attribution of their own: the last section of this notice lists
the credit line each adapted file carried before it moved here.

| Upstream skill | Adapted in |
|---|---|
| `codebase-design` | `skills/engineering/codebase-design/SKILL.md`, `skills/engineering/codebase-design/resources/deepening.md`, `skills/engineering/codebase-design/resources/design-it-twice.md` |
| `diagnosing-bugs` | `skills/engineering/diagnosing-bugs/SKILL.md` |
| `handoff` | `skills/productivity/handoff/SKILL.md` |
| `improve-codebase-architecture` | `skills/engineering/improve-codebase-architecture/SKILL.md`, `skills/engineering/improve-codebase-architecture/resources/html-report.md` |
| `teach` | `skills/productivity/teach/SKILL.md`, `skills/productivity/teach/resources/mission-format.md`, `skills/productivity/teach/resources/glossary-format.md`, `skills/productivity/teach/resources/learning-record-format.md`, `skills/productivity/teach/resources/resources-format.md` |
| `to-spec` | `skills/productivity/to-project/SKILL.md` |
| `to-tickets` | `skills/productivity/to-ticket/SKILL.md` |
| `wizard` and its `template.sh` | `skills/engineering/wizard/SKILL.md`, `skills/engineering/wizard/resources/template.md` |
| `wayfinder` | `skills/productivity/wayfinder/SKILL.md` |
| `writing-for-agents` | `skills/productivity/writing-for-agents/SKILL.md` |
| `writing-for-agents/SKILL-MECHANICS` | `skills/productivity/writing-for-agents/resources/skill-mechanics.md` |

The following portions are imported or updated from v1.3.1, commit
`24fe0ef7737efae15c87225755e9f6f5965e4888`. Other portions and unchanged adaptations above retain
the original baseline, unless a later section of this notice repins them.

| Upstream portion | Adapted in |
|---|---|
| `pr` | `skills/engineering/pr/SKILL.md`, `skills/engineering/pr/agents/openai.yaml` |

The `pr` files were first imported from v1.3.1 and are now adapted at the later commit below;
upstream's `pr` files are identical at both commits. dydo's changes to `pr`: the body is written
for its intended merger and opens with the door and one sentence; videos are chosen per merger;
summary, evidence, blast radius and review sit in a collapsed block for agents; and the
`## Independent review` section with its one PASS line, the body-file and `dydo pr-ready`
paragraph, and the `dydo/glossary.md` path are dydo's. Its **Summary** section also carries Dex
Horthy's `show-me` material, credited in [HumanLayer's Skills](humanlayer-skills.md).

The following portions are imported, updated or adapted from commit
`6f7f7831a625f040a8e06a0e7954826b87ce775a`. `agents/openai.yaml` files never carried a credit line.

| Upstream portion | Adapted in |
|---|---|
| `codebase-design` | `skills/engineering/codebase-design/SKILL.md`, `skills/engineering/codebase-design/resources/deepening.md`, `skills/engineering/codebase-design/resources/design-it-twice.md`, `skills/engineering/codebase-design/agents/openai.yaml` |
| `diagnosing-bugs` | `skills/engineering/diagnosing-bugs/SKILL.md`, `skills/engineering/diagnosing-bugs/agents/openai.yaml` |
| `domain-modeling` and its `GLOSSARY-FORMAT.md` | `skills/engineering/domain-modeling/SKILL.md`, `skills/engineering/domain-modeling/resources/glossary-format.md` |
| `improve-codebase-architecture` | `skills/engineering/improve-codebase-architecture/SKILL.md`, `skills/engineering/improve-codebase-architecture/resources/html-report.md`, `skills/engineering/improve-codebase-architecture/agents/openai.yaml` |
| `pr` | `skills/engineering/pr/SKILL.md`, `skills/engineering/pr/agents/openai.yaml` |
| `prototype` | `skills/engineering/prototype/SKILL.md`, `skills/engineering/prototype/resources/logic.md`, `skills/engineering/prototype/resources/ui.md`, `skills/engineering/prototype/agents/openai.yaml` |
| `retro` | `skills/productivity/retro/SKILL.md`, `skills/productivity/retro/agents/openai.yaml` |
| `tdd` and its `mocking.md` | `skills/engineering/tdd/SKILL.md`, `skills/engineering/tdd/resources/mocking.md` |
| `teach` | `skills/productivity/teach/SKILL.md` |
| `to-spec` | `skills/productivity/to-spec/SKILL.md`, `skills/productivity/to-spec/agents/openai.yaml` |
| `wait-what` | `skills/productivity/bro/SKILL.md` |

The following portions are updated or adopted from upstream `main` at commit
`bbadaa631c37af594e5a05c9cefacd9956136b18`. `grill-me`, `grill-with-docs` and `grilling` are
adopted with their `agents/openai.yaml`; their files are identical at
`6f7f7831a625f040a8e06a0e7954826b87ce775a`. `grill-me` and `grill-with-docs` are unchanged;
`grilling` is unchanged apart from one added paragraph marked "dydo addition".

| Upstream portion | Adapted in |
|---|---|
| `grill-me` | `skills/productivity/grill-me/SKILL.md`, `skills/productivity/grill-me/agents/openai.yaml` |
| `grill-with-docs` | `skills/engineering/grill-with-docs/SKILL.md`, `skills/engineering/grill-with-docs/agents/openai.yaml` |
| `grilling` | `skills/productivity/grilling/SKILL.md`, `skills/productivity/grilling/agents/openai.yaml` |
| `to-tickets` | `skills/productivity/to-ticket/SKILL.md` |

The following skills come from none of the commits above: they are on no upstream release or
`main`, only on the open pull request [#1422](https://github.com/mattpocock/skills/pull/1422),
adopted at its head, commit `71009050da79506823464512ee76d71bbc014ce1`. dydo adapts the animatic CLI,
speech and stitching stages and kit. Each skill's `PROVENANCE.md` records the commit.
The animatic record also pins the original script blobs, including the unchanged `frames.mjs`. dydo's shipped animatic config is built from
the setup-animatic seed.

| Upstream portion | Adapted in |
|---|---|
| `skills/in-progress/animatic` | `skills/productivity/animatic/SKILL.md`, `skills/productivity/animatic/PR.md`, `skills/productivity/animatic/STYLE.md`, `skills/productivity/animatic/FRAMES.md`, `skills/productivity/animatic/OWN-MEDIA.md`, `skills/productivity/animatic/agents/openai.yaml`, `skills/productivity/animatic/kit/`, `skills/productivity/animatic/scripts/` |
| `skills/in-progress/setup-animatic` | `skills/productivity/setup-animatic/SKILL.md`, `skills/productivity/setup-animatic/VOICE.md`, `skills/productivity/setup-animatic/RENDERER.md`, `skills/productivity/setup-animatic/animatic.md`, `skills/productivity/setup-animatic/agents/openai.yaml`, `Scaffold/dydo/reference/animatic.md`, `dydo/reference/animatic.md` |

## Comment Sicko

Decision 074 §10 credits Matt Pocock for the two sentences about a workaround's “fig leaf” in
`skills/engineering/tech-principles/resources/comment-sicko.md`. The leaf also adapts
[Cursor's pstack](cursor-pstack.md).

## Credit lines moved from the skill files

Each adapted file carried one of these lines as an HTML comment until it moved here.

| Skill file | Credit line it carried |
|---|---|
| `skills/engineering/codebase-design/SKILL.md` | Adapted from mattpocock/skills codebase-design at 6f7f7831a625f040a8e06a0e7954826b87ce775a (MIT). |
| `skills/engineering/codebase-design/resources/deepening.md` | Adapted from mattpocock/skills codebase-design at 6f7f7831a625f040a8e06a0e7954826b87ce775a (MIT). |
| `skills/engineering/codebase-design/resources/design-it-twice.md` | Adapted from mattpocock/skills codebase-design at 6f7f7831a625f040a8e06a0e7954826b87ce775a (MIT). |
| `skills/engineering/diagnosing-bugs/SKILL.md` | Adapted from mattpocock/skills diagnosing-bugs at 6f7f7831a625f040a8e06a0e7954826b87ce775a (MIT). |
| `skills/engineering/domain-modeling/SKILL.md` | Adapted from mattpocock/skills domain-modeling at 6f7f7831a625f040a8e06a0e7954826b87ce775a (MIT). |
| `skills/engineering/domain-modeling/resources/glossary-format.md` | Adapted from mattpocock/skills domain-modeling at 6f7f7831a625f040a8e06a0e7954826b87ce775a (MIT). |
| `skills/engineering/grill-with-docs/SKILL.md` | Adopted unchanged from mattpocock/skills grill-with-docs at bbadaa631c37af594e5a05c9cefacd9956136b18 (MIT). |
| `skills/engineering/improve-codebase-architecture/SKILL.md` | Adapted from mattpocock/skills improve-codebase-architecture at 6f7f7831a625f040a8e06a0e7954826b87ce775a (MIT). |
| `skills/engineering/improve-codebase-architecture/resources/html-report.md` | Adapted from mattpocock/skills improve-codebase-architecture at 6f7f7831a625f040a8e06a0e7954826b87ce775a (MIT). |
| `skills/engineering/pr/SKILL.md` | Adapted from mattpocock/skills pr at 6f7f7831a625f040a8e06a0e7954826b87ce775a (MIT). |
| `skills/engineering/prototype/SKILL.md` | Adapted from mattpocock/skills prototype at 6f7f7831a625f040a8e06a0e7954826b87ce775a (MIT). |
| `skills/engineering/prototype/resources/logic.md` | Adapted from mattpocock/skills prototype at 6f7f7831a625f040a8e06a0e7954826b87ce775a (MIT). |
| `skills/engineering/prototype/resources/ui.md` | Adapted from mattpocock/skills prototype at 6f7f7831a625f040a8e06a0e7954826b87ce775a (MIT). |
| `skills/engineering/tdd/SKILL.md` | Adapted from mattpocock/skills tdd at 6f7f7831a625f040a8e06a0e7954826b87ce775a (MIT). |
| `skills/engineering/tdd/resources/mocking.md` | Adapted from mattpocock/skills tdd/mocking at 6f7f7831a625f040a8e06a0e7954826b87ce775a (MIT). |
| `skills/engineering/wizard/SKILL.md` | Adapted from mattpocock/skills wizard at 6654f6b60cd9d5be8b54c6fafe44346dabeb3b76 (MIT). |
| `skills/engineering/wizard/resources/template.md` | Adapted from mattpocock/skills wizard at 6654f6b60cd9d5be8b54c6fafe44346dabeb3b76 (MIT). |
| `skills/productivity/animatic/FRAMES.md` | Adapted from mattpocock/skills animatic at 71009050da79506823464512ee76d71bbc014ce1 (PR #1422) (MIT). |
| `skills/productivity/animatic/OWN-MEDIA.md` | Adapted from mattpocock/skills animatic at 71009050da79506823464512ee76d71bbc014ce1 (PR #1422) (MIT). |
| `skills/productivity/animatic/PR.md` | Adapted from mattpocock/skills animatic at 71009050da79506823464512ee76d71bbc014ce1 (PR #1422) (MIT). |
| `skills/productivity/animatic/SKILL.md` | Adapted from mattpocock/skills animatic at 71009050da79506823464512ee76d71bbc014ce1 (PR #1422) (MIT). |
| `skills/productivity/animatic/STYLE.md` | Adapted from mattpocock/skills animatic at 71009050da79506823464512ee76d71bbc014ce1 (PR #1422) (MIT). |
| `skills/productivity/bro/SKILL.md` | Adapted from mattpocock/skills wait-what at 6f7f7831a625f040a8e06a0e7954826b87ce775a (MIT). |
| `skills/productivity/grill-me/SKILL.md` | Adopted unchanged from mattpocock/skills grill-me at bbadaa631c37af594e5a05c9cefacd9956136b18 (MIT). |
| `skills/productivity/grilling/SKILL.md` | Adapted from mattpocock/skills grilling at bbadaa631c37af594e5a05c9cefacd9956136b18 (MIT). |
| `skills/productivity/handoff/SKILL.md` | Adapted from mattpocock/skills handoff at 6654f6b60cd9d5be8b54c6fafe44346dabeb3b76 (MIT). |
| `skills/productivity/retro/SKILL.md` | Adapted from mattpocock/skills retro at 6f7f7831a625f040a8e06a0e7954826b87ce775a (MIT). |
| `skills/productivity/setup-animatic/RENDERER.md` | Adapted from mattpocock/skills setup-animatic at 71009050da79506823464512ee76d71bbc014ce1 (PR #1422) (MIT). |
| `skills/productivity/setup-animatic/SKILL.md` | Adapted from mattpocock/skills setup-animatic at 71009050da79506823464512ee76d71bbc014ce1 (PR #1422) (MIT). |
| `skills/productivity/setup-animatic/VOICE.md` | Adapted from mattpocock/skills setup-animatic at 71009050da79506823464512ee76d71bbc014ce1 (PR #1422) (MIT). |
| `skills/productivity/setup-animatic/animatic.md` | Adapted from mattpocock/skills setup-animatic at 71009050da79506823464512ee76d71bbc014ce1 (PR #1422) (MIT). |
| `skills/productivity/teach/SKILL.md` | Adapted from mattpocock/skills teach at 6f7f7831a625f040a8e06a0e7954826b87ce775a (MIT). |
| `skills/productivity/teach/resources/glossary-format.md` | Adapted from mattpocock/skills teach at 6654f6b60cd9d5be8b54c6fafe44346dabeb3b76 (MIT). |
| `skills/productivity/teach/resources/learning-record-format.md` | Adapted from mattpocock/skills teach at 6654f6b60cd9d5be8b54c6fafe44346dabeb3b76 (MIT). |
| `skills/productivity/teach/resources/mission-format.md` | Adapted from mattpocock/skills teach at 6654f6b60cd9d5be8b54c6fafe44346dabeb3b76 (MIT). |
| `skills/productivity/teach/resources/resources-format.md` | Adapted from mattpocock/skills teach at 6654f6b60cd9d5be8b54c6fafe44346dabeb3b76 (MIT). |
| `skills/productivity/to-project/SKILL.md` | Adapted from mattpocock/skills to-spec at 6654f6b60cd9d5be8b54c6fafe44346dabeb3b76 (MIT). |
| `skills/productivity/to-spec/SKILL.md` | Adapted from mattpocock/skills to-spec at 6f7f7831a625f040a8e06a0e7954826b87ce775a (MIT). |
| `skills/productivity/to-ticket/SKILL.md` | Adapted from mattpocock/skills to-tickets at 6654f6b60cd9d5be8b54c6fafe44346dabeb3b76 (MIT), updated from bbadaa631c37af594e5a05c9cefacd9956136b18. |
| `skills/productivity/wayfinder/SKILL.md` | Adapted from mattpocock/skills wayfinder at 6654f6b60cd9d5be8b54c6fafe44346dabeb3b76 (MIT). |
| `skills/productivity/writing-for-agents/SKILL.md` | Adapted from mattpocock/skills writing-for-agents at 6654f6b60cd9d5be8b54c6fafe44346dabeb3b76 (MIT). |
| `skills/productivity/writing-for-agents/resources/skill-mechanics.md` | Adapted from mattpocock/skills writing-for-agents/SKILL-MECHANICS at 6654f6b60cd9d5be8b54c6fafe44346dabeb3b76 (MIT). |

## License

MIT License

Copyright (c) 2026 Matt Pocock

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
