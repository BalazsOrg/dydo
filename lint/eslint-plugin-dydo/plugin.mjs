export function createPlugin(meta, rules) {
  const plugin = { meta: { ...meta, namespace: 'dydo' }, rules, configs: {} };
  plugin.configs.recommended = {
    name: 'dydo/recommended',
    plugins: { dydo: plugin },
    rules: Object.fromEntries(Object.keys(rules).map((rule) => [`dydo/${rule}`, 'error'])),
  };
  return plugin;
}
