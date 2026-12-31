import { readFileSync } from 'node:fs';
import { createPlugin } from './plugin.mjs';
import commentForms from './rules/comment-forms.mjs';
import stepdown from './rules/stepdown.mjs';

export { default as guardClassOrder } from './rules/class-member-order.mjs';

const { name, version } = JSON.parse(readFileSync(new URL('./package.json', import.meta.url), 'utf8'));

const rules = { 'comment-forms': commentForms, stepdown };

export default createPlugin({ name, version }, rules);
