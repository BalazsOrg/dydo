interface DydoRule {
  meta?: object;
  create: (context: unknown) => Record<string, ((...nodes: never[]) => unknown) | undefined>;
}

interface DydoPlugin {
  meta: { name: string; version: string; namespace: 'dydo' };
  rules: Record<string, DydoRule>;
  configs: {
    recommended: {
      name: 'dydo/recommended';
      plugins: { dydo: DydoPlugin };
      rules: Record<string, 'error'>;
    };
  };
}

declare const plugin: DydoPlugin;

export declare function guardClassOrder<Context>(sortClasses: {
  meta?: object;
  create: (context: Context) => object;
}): DydoRule;

export default plugin;
