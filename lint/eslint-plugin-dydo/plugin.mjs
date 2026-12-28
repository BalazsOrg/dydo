export function createPlugin(meta, rules) {
  const plugin = { meta: { ...meta, namespace: 'dydo' }, rules, configs: {} };
  plugin.configs.recommended = {
    name: 'dydo/recommended',
    plugins: { dydo: plugin },
    rules: Object.fromEntries(Object.keys(rules).map((rule) => [`dydo/${rule}`, 'error'])),
  };
  // QUIRK(ESLint): it reads a TypeScript file only when a config names it, and is silent about the others.
  plugin.configs.typescript = { ...plugin.configs.recommended, name: 'dydo/typescript', files: ['**/*.{ts,tsx,mts,cts}'] };
  return plugin;
}
