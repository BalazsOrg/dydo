# The renderer and the style

## Another renderer

The default renders each storyboard `"frame"` on the kit with Playwright. Another tool (headless Chrome, Puppeteer, Remotion stills, mermaid-cli, Excalidraw, Figma exports, a screenshot of the user's running app) renders a frame to a PNG (1920x1080 is sharpest; `build` letterboxes any other size), and the storyboard entry takes it as `"image"`. Record the tool's command in the config's Stages, with what it is for ("diagrams: mermaid-cli"); the generated frames still cover every other screen. Two recipes:

```
# mermaid-cli, for a diagram (npm i -g @mermaid-js/mermaid-cli)
mmdc -i flow.mmd -o frames/04.png -w 1920 -H 1080 -t dark -b '#101011'

# A page of the user's running app, using the same installed Playwright as render
node "<animatic>/scripts/animatic.mjs" screenshot http://localhost:3000/orders -o frames/05.png <flags>
```

`screenshot` never replaces a file: give each one a new name. For a missing screenshot dependency, follow [the render-stage check and approval steps](../animatic/SKILL.md#1-read-the-toolchain).

## A style of their own

The user has a brand, a stylesheet or a slide template. Write a stylesheet in the repo (say `dydo/reference/animatic.css`) that sets the custom properties at the top of the kit's `house.css` (`<animatic>/kit/house.css`: `--ground`, `--accent`, `--sans`, `--mono` and their neighbours) to their colours and fonts, and add `--css "<repo>/dydo/reference/animatic.css"` to the config's flags. `--css` resolves against the working directory, and every command runs in a folder outside the repo, so each one passes the repository root's absolute path for `<repo>`, inside the quotes, so a path with a space stays one argument. `build` layers it over `house.css` on every generated frame. Leave the kit's own files untouched, so the skill updates cleanly.

Their look replaces the kit's look. The legibility rules in the animatic skill's `STYLE.md` (the 28px floor, words off the frame, one lit thing) still apply, because they are about being watched, not about taste.
