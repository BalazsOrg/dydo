import { createRequire } from 'node:module';

export { Linter, RuleTester } from 'eslint';
export { default as parser } from '@typescript-eslint/parser';
export { default as perfectionist } from 'eslint-plugin-perfectionist';

export const typescript = createRequire(import.meta.resolve('@typescript-eslint/parser'))('typescript');
