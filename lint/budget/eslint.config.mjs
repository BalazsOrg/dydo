import dydo from '../eslint-plugin-dydo/index.mjs';

export const rule = 'dydo/comment-forms';

export const coreRules = [
  'no-unused-vars',
  'no-redeclare',
  'no-shadow',
  'prefer-const',
  'no-use-before-define',
  'no-unreachable',
  'consistent-return',
  'array-callback-return',
  'no-fallthrough',
  'curly',
  'no-unexpected-multiline',
  'no-useless-escape',
];

export default [
  {
    files: ['**/*.js', '**/*.mjs', '**/*.cjs'],
    plugins: { dydo },
    languageOptions: { ecmaVersion: 'latest' },
    linterOptions: { reportUnusedDisableDirectives: 'off' },
    rules: { ...Object.fromEntries(coreRules.map((name) => [name, 'warn'])), [rule]: 'warn' },
  },
];
