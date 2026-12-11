interface DydoRule {
  meta?: object;
  create: (context: unknown) => Record<string, ((...nodes: never[]) => unknown) | undefined>;
}

interface DydoPlugin {
  meta: { name: string; version: string; namespace: 'dydo' };
  rules: { 'comment-forms': DydoRule };
  configs: {
    recommended: {
      name: 'dydo/recommended';
      plugins: { dydo: DydoPlugin };
      rules: { 'dydo/comment-forms': 'error' };
    };
  };
}

declare const plugin: DydoPlugin;

export default plugin;
