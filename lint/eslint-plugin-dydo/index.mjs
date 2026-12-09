import { readFileSync } from 'node:fs';
import { createPlugin } from './plugin.mjs';

const { name, version } = JSON.parse(readFileSync(new URL('./package.json', import.meta.url), 'utf8'));

const rules = {};

export default createPlugin({ name, version }, rules);
