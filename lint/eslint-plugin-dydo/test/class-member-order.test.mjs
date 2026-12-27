import assert from 'node:assert/strict';
import { test } from 'node:test';
import dydo, { guardClassOrder } from 'eslint-plugin-dydo';
import { Linter, parser, perfectionist } from '../../../DynaDocs.Tests/coverage/ordering-tools.mjs';

const options = {
  type: 'unsorted',
  useExperimentalDependencyDetection: true,
  newlinesBetweenOverloadSignatures: 'ignore',
  groups: [
    'index-signature',
    ['static-property', 'static-accessor-property', 'static-block'],
    ['property', 'accessor-property'],
    'constructor', 'static-method', ['get-method', 'set-method'],
    'public-method', 'protected-method', 'private-method',
  ],
};

function check(source, expected, { filename = 'Cart.ts', settings = options, sorter } = {}) {
  const rule = 'perfectionist/sort-classes';
  const guarded = guardClassOrder(sorter ?? perfectionist.rules['sort-classes']);
  const config = [dydo.configs.recommended, { rules: { 'dydo/comment-forms': 'off' } }, {
    files: ['**/*.{ts,tsx}'],
    languageOptions: { parser },
    plugins: { perfectionist: { ...perfectionist, rules: { ...perfectionist.rules, 'sort-classes': guarded } } },
    rules: { 'no-console': 'error', [rule]: settings ? ['error', settings] : 'error' },
  }];
  const lint = new Linter();
  const diagnostics = lint.verify(source, config, { filename });
  assert.ok(diagnostics.length, `expected a class order error in ${source}`);
  for (const message of diagnostics) {
    assert.equal(message.ruleId, rule, message.message);
    assert.equal(message.severity, 2);
    if (expected === undefined) {
      assert.equal(message.fix, undefined, message.message);
    } else {
      assert.ok(message.fix, message.message);
      const { range: [start, end], text } = message.fix;
      assert.equal(source.slice(0, start) + text + source.slice(end), expected);
    }
  }
  const result = lint.verifyAndFix(source, config, { filename });
  assert.equal(result.fixed, expected !== undefined, JSON.stringify(diagnostics));
  assert.equal(result.output, expected ?? source);
  assert.deepEqual(result.messages, expected === undefined ? diagnostics : []);
  const again = lint.verifyAndFix(result.output, config, { filename });
  assert.deepEqual(again, { ...result, fixed: false });
  return diagnostics;
}

// Job: contract: typescript.md sort-classes and DYD-2998, stable groups preserve each initializer and key sequence
for (const [name, before, after] of [
  ['non-alphabetic peers', 'z() {} a() {} count = 0;', 'count = 0; z() {} a() {}'],
  ['independent constructor and prototype keys', 'read() {} static open() {}', 'static open() {} read() {}'],
  ['constructor and private method', '#save() {} read() {} constructor() {}', 'constructor() {} read() {} #save() {}'],
  ['erased signature', 'size = 1; [key: string]: number;', '[key: string]: number; size = 1;'],
  ['private accessor', 'run() {} accessor #x = 1;', 'accessor #x = 1; run() {}'],
  ['visible accessors', 'accessor x = 1; run() {} static accessor y = 2; static make() {} last = 3;',
    'static accessor y = 2; accessor x = 1; last = 3; static make() {} run() {}'],
  ['static block', 'run() {} static z = log(1); static { log(this.z) } static a = log(2);',
    'static z = log(1); static { log(this.z) } static a = log(2); run() {}'],
  ['two initializer sequences', 'one = 1; static two = 2; three = 3; static four = 4;',
    'static two = 2; static four = 4; one = 1; three = 3;'],
]) {
  test(`apply a stable class fix for ${name}`, () => {
    check(`class Cart { ${before} }`, `class Cart { ${after} }`);
  });
}

// Job: contract: typescript.md sort-classes and DYD-2998, withhold the whole edit when an observable order is at risk
for (const [risk, members] of [
  ['prototype keys', 'read() {} get value() { return 1; } count = 1;'],
  ['constructor keys', 'static open() {} static accessor value = 1;'],
  ['instance initializer dependency', 'first = this.second; second = 2;'],
  ['static initializer dependency', 'static first = Cart.second; static second = 2;'],
  ['protected runtime key', 'protected read() {} save() {}'],
  ['private runtime key', 'private read() {} save() {}'],
  ['instance accessor key', 'read() {} accessor value = 1;'],
  ['static getter', 'static get x() { return 1 } static make() {} id = 1;'],
]) {
  test(`keep the diagnostic and withhold the fix for ${risk}`, () => check(`class Cart { ${members} }`));
}

// Job: trap: DYD-2989, a moved arrow without a terminator can absorb the following member
test('a deferred callback can cross methods without a source semicolon', () => {
  check('export class View { render() {} reset() {} onClick = () => this.render() }',
    'export class View { onClick = () => this.render(); render() {} reset() {} }');
});

// Job: trap: DYD-3230, a class edit can detach a comment from its callback
test('keep the commented field in place and identify the misplaced member', () => {
  const messages = check('export class View { render() {} reset() {}\n  /** Redraws the view on click. */\n  onClick = () => this.render(); }');
  assert.equal(messages.length, 1);
  assert.match(messages[0].message, /"onClick".*before "reset"/);
});

// Job: trap: DYD-3007, losing TSX syntax suppressed safe fixes and a getter must still not cross render
test('the TSX parser accepts the stable callback move and rejects the key inversion', () => {
  const tsx = { filename: 'View.tsx' };
  check('export class View { render() { return <div /> } reset() {} onClick = () => this.render(); }',
    'export class View { onClick = () => this.render(); render() { return <div /> } reset() {} }', tsx);
  check('export class View { render() { return <div /> } get state() { return 1 } onClick = () => this.render(); }',
    undefined, tsx);
});

// Job: trap: DYD-2975, initialization can expose method order through a setter, callback or getter
for (const [observer, source] of [
  ['inherited array setter', `const events = [];
class View { render() {} id = events.push(1); get state() { return 1 } }
Object.defineProperty(Array.prototype, "0", { set() { observe(Reflect.ownKeys(View.prototype)) } });
new View()`],
  ['assignment setter', `class View { render() {} id = 1; get state() { return 1 } }
Object.defineProperty(View.prototype, "id", { set() { observe(Reflect.ownKeys(View.prototype)) } });
new View()`],
  ['static factory', `let saved;
function inspect() { return Reflect.ownKeys(saved.prototype) }
class C {
  static build() { saved = this; return new this() }
  make() {}
  names = inspect();
  get read() { return 1 }
}
C.build()`],
  ['spread getter', `const input = { get keys() { return Reflect.ownKeys(C.prototype) } };
class C { make() {} snapshot = { ...input }; get read() { return 1 } }
new C()`],
  ['conversion', `const values = [];
values.push({ toString() { return Reflect.ownKeys(View.prototype).join() } });
class View { render() {} snapshot = values.join(); get state() { return 1 } }
new View()`],
  ['earlier instance', `let first;
class View {
  static create() { return new View() }
  render() {}
  keys = first && Reflect.ownKeys(first.constructor.prototype);
  get state() { return 1 }
}
first = View.create();
View.create()`],
  ['external helper', 'function inspect() { return Reflect.ownKeys(C.prototype) }\nclass C { make() {} names = inspect(); get read() { return 1 } }'],
]) {
  test(`keep prototype order during initialization (${observer})`, () => check(source));
}

// Job: trap: DYD-2975, exporting or aliasing a collection lets consumers replace a field initializer's push
for (const declaration of [
  'const events = []; configure(events);', 'const events = []; events.push = observe;',
  'export const events = [];', 'const events = []; export { events };',
  'const events = []; export { events as history };', 'const events = []; export default events;',
  'const events = []; export const history = events;', 'const events = []; export function history() { return events }',
  'const events = []; export function history() { return eval("events") }',
]) {
  test(`retain order with ${declaration}`, () => {
    check(declaration + '\nclass View { render() {} id = events.push(1); get state() { return 1 } }\nregister(View);');
  });
}

// Job: trap: DYD-2998, one uncertain member must stop every edit in the class
for (const source of [
  'class C { [key()]() {} static [key()] = 2; }',
  '@decorate class C { run() {} x = 1; }',
  'class C { @mark run() {} @mark x = 1; }',
  'class C { run(@mark n: number) {} x = 1; }',
  'class C { static { read(this.x) } method() {} static x = 1; y = 2; }',
  'class C { get read() { return 1 } static make() {} read() { return 2 } x = 1; }',
  'class C { run() {}\n// @ts-expect-error reason\nx = 1; }',
  '// @ts-ignore reason\nclass C { run() {} x = 1; }',
  '// eslint-disable-next-line no-console\nclass C { run() {} x = console.log(1); }',
]) {
  test(`withhold all fixes for ${source}`, () => check(source));
}

// Job: trap: default alphabetical sorting can reverse field initialization
test('unconfigured sort-classes can report but cannot fix', () => {
  check('class C { z = record(1); a = record(2); }', undefined, { settings: null });
});

function proposed(...edits) {
  return {
    meta: perfectionist.rules['sort-classes'].meta,
    create(context) {
      return {
        'ClassBody:exit'(node) {
          const range = [node.range[0] + 1, node.range[1] - 1];
          if (context.sourceCode.text.slice(...range) === edits[0]) return;
          for (const edit of edits)
            context.report({ node, message: 'Order', fix: fixer => fixer.replaceTextRange(range, edit) });
        },
      };
    },
  };
}

// Job: trap: treating any external sorter's proposal as uncertain would also suppress a valid complete edit
test('a consistent proposed permutation still moves the field across a method', () => {
  const sorter = proposed(' x = 1; run() {} ', ' x = 1; run() {} ');
  check('class C { run() {} x = 1; }', 'class C { x = 1; run() {} }', { sorter });
});

// Job: trap: a third-party proposal can violate the initializer order even with stable groups
for (const [first, second] of [
  ['static x = 1;', 'static { log() }'], ['static { log() }', 'static accessor y = 2;'],
  ['#x = 1;', 'accessor y = 2;'], ['accessor #x = 1;', 'y = 2;'],
]) {
  test(`reject a sorter proposal moving ${second} ahead of ${first}`, () => {
    check(`class C { ${first} ${second} }`, undefined, { sorter: proposed(second + ' ' + first) });
  });
}

// Job: trap: changed, lost, duplicate or conflicting edits cannot be accepted as permutations
for (const edits of [
  ['x = 2; run() {}'], ['x = 1;'], ['x = 1; x = 1;'], ['x = 1; run('],
  ['x = 1; run() {}', 'x = 2; run() {}'],
]) {
  test(`withhold the entire proposal ${edits.join(' versus ')}`, () => {
    const messages = check('class C { run() {} x = 1; }', undefined, { sorter: proposed(...edits) });
    assert.equal(messages.length, edits.length);
  });
}
