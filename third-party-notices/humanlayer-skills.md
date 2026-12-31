# HumanLayer's Skills

Two dydo skills contain material from [HumanLayer](https://github.com/humanlayer)'s `show-me`
skill by [Dex Horthy](https://github.com/dexhorthy).

| Upstream skill | Adapted in |
|---|---|
| `show-me`, from [humanlayer/skills](https://github.com/humanlayer/skills) at commit `6ab9013a10c28f5046f7f999549cd5328a0b30d7` | `skills/productivity/show-me/SKILL.md` |
| [`show-me`](https://github.com/humanlayer/skills/blob/main/plugins/show-me/skills/show-me/SKILL.md): the menu of visuals and its placement guidance | `skills/engineering/pr/SKILL.md`, its **Summary** section |

The **Summary** section of `pr` takes its menu of visuals (pseudocode, call trees, component trees,
file trees, Mermaid, diffs) and their placement guidance from `show-me`, reproduced almost word for
word and aimed at a diff instead of a live conversation. `pr` does not depend on `show-me` as a
skill (a hard dependency would break standalone installs), so the content is copied in rather than
pointed at; this notice is the attribution a dependency would otherwise have carried. It was in
`skills/engineering/pr/CREDITS.md` and the `metadata.credits` block of `pr`'s frontmatter (skill
`show-me`, author Dex Horthy, organisation Humanlayer) until both moved here.

## Credit lines moved from the skill files

Each adapted file carried one of these lines as an HTML comment until it moved here.

| Skill file | Credit line it carried |
|---|---|
| `skills/productivity/show-me/SKILL.md` | Adapted from humanlayer/skills show-me at 6ab9013a10c28f5046f7f999549cd5328a0b30d7 (MIT). |

## License

MIT License

Copyright (c) 2026 HumanLayer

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
