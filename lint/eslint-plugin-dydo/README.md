# eslint-plugin-dydo

dydo's own ESLint rules. The plugin carries only rules dydo wrote, for gaps no maintained plugin
fills, and its `recommended` config turns every one of them on at error. It releases with dydo, at
dydo's version.

Turn it on in a flat config (`eslint.config.js` or `eslint.config.ts`):

```js
import dydo from "eslint-plugin-dydo";

export default [
  dydo.configs.recommended,
];
```

Adopting it includes making the project pass it, in the same change.

Third-party rules worth adopting are recorded, with the line that turns each one on, in the
project's `dydo/reference/stacks/typescript.md`.
