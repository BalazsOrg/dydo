import assert from 'node:assert/strict';
import { createRequire } from 'node:module';
import { test } from 'node:test';
import { pathToFileURL } from 'node:url';
import guardClassOrder from '../rules/class-member-order.mjs';

const require = createRequire(
  new URL('../../../DynaDocs.Tests/coverage/package.json', import.meta.url),
);
const { Linter } = require('eslint');
const parser = require('@typescript-eslint/parser');
const { default: perfectionist } = await import(pathToFileURL(require.resolve('eslint-plugin-perfectionist')));
const linter = new Linter();
const config = {
  languageOptions: { parser },
  plugins: { perfectionist: { rules: { 'sort-classes': guardClassOrder(perfectionist.rules['sort-classes']) } } },
  rules: {
    'perfectionist/sort-classes': ['error', {
      type: 'unsorted',
      useExperimentalDependencyDetection: true,
      newlinesBetweenOverloadSignatures: 'ignore',
      groups: [
        'index-signature',
        ['static-property', 'static-accessor-property', 'static-block'],
        ['property', 'accessor-property'],
        'constructor',
        'static-method',
        ['get-method', 'set-method'],
        'public-method',
        'protected-method',
        'private-method',
      ],
    }],
  },
};

function check(source, expected, settings = config, options) {
  const diagnostics = linter.verify(source, settings, options);
  assert.ok(diagnostics.length && diagnostics.every(d =>
    d.ruleId === 'perfectionist/sort-classes' && d.severity === 2 && d.fix), source + '\n' + JSON.stringify(diagnostics));
  for (const { fix } of diagnostics) {
    const [start, end] = fix.range;
    assert.equal(source.slice(0, start) + fix.text + source.slice(end), expected);
  }
  const result = linter.verifyAndFix(source, settings, options);
  assert.equal(result.output, expected, source);
  assert.deepEqual(result.messages, []);
  assert.deepEqual(linter.verifyAndFix(result.output, settings, options), { output: expected, fixed: false, messages: [] });
  return result.output;
}

function checkRefusal(source, settings = config, options) {
  const diagnostics = linter.verify(source, settings, options);
  assert.ok(diagnostics.length && diagnostics.every(d =>
    d.ruleId === 'perfectionist/sort-classes' && d.severity === 2 && !d.fix), source + '\n' + JSON.stringify(diagnostics));
  const result = linter.verifyAndFix(source, settings, options);
  assert.equal(result.output, source);
  assert.equal(result.fixed, false);
  assert.deepEqual(result.messages, diagnostics);
  assert.deepEqual(linter.verifyAndFix(result.output, settings, options), result);
  return diagnostics;
}

test('trap: the first push to a local array can invoke an inherited index setter', () => {
  checkRefusal([
    'const events = [];',
    'class View { render() {} id = events.push(1); get state() { return 1 } }',
    'Object.defineProperty(Array.prototype, "0", { set() { observe(Reflect.ownKeys(View.prototype)) } });',
    'new View()',
  ].join('\n'));
});

test('trap: a literal field emitted as an assignment can invoke a prototype setter', () => {
  checkRefusal([
    'class View { render() {} id = 1; get state() { return 1 } }',
    'Object.defineProperty(View.prototype, "id", { set() { observe(Reflect.ownKeys(View.prototype)) } });',
    'new View()',
  ].join('\n'));
});

test('trap: a static factory can expose its receiver to an instance initializer', () => {
  checkRefusal([
    'let saved;',
    'function inspect() { return Reflect.ownKeys(saved.prototype) }',
    'class C {',
    '  static build() { saved = this; return new this() }',
    '  make() {}',
    '  names = inspect();',
    '  get read() { return 1 }',
    '}',
    'C.build()',
  ].join('\n'));
});

test('trap: spreading an object during initialization can run a getter', () => {
  checkRefusal([
    'const input = { get keys() { return Reflect.ownKeys(C.prototype) } };',
    'class C { make() {} snapshot = { ...input }; get read() { return 1 } }',
    'new C()',
  ].join('\n'));
});

test('trap: an earlier factory result can expose method order during later initialization', () => {
  checkRefusal([
    'let first;',
    'class View {',
    '  static create() { return new View() }',
    '  render() {}',
    '  keys = first && Reflect.ownKeys(first.constructor.prototype);',
    '  get state() { return 1 }',
    '}',
    'first = View.create();',
    'View.create()',
  ].join('\n'));
});

test('trap: a local collection can invoke user code when converting elements to text', () => {
  checkRefusal([
    'const values = [];',
    'values.push({ toString() { return Reflect.ownKeys(View.prototype).join() } });',
    'class View { render() {} snapshot = values.join(); get state() { return 1 } }',
    'new View()',
  ].join('\n'));
});

test('trap: an aliased or overridden array method may observe initialization', () => {
  for (const prefix of [
    'const events = []; configure(events);',
    'const events = []; events.push = observe;',
    'export const events = []; export',
  ]) {
    checkRefusal(prefix + ' class View { render() {} id = events.push(1); get state() { return 1 } }');
  }
});

test('trap: even a sole export lets a consumer replace the array method before construction', () => {
  for (const declaration of [
    'export const events = [];',
    'const events = []; export { events };',
    'const events = []; export { events as history };',
    'const events = []; export default events;',
    'const events = []; export const history = events;',
    'const events = []; export function history() { return events }',
    'const events = []; export function history() { return eval("events") }',
  ]) {
    checkRefusal([
      declaration,
      'class View { render() {} id = events.push(1); get state() { return 1 } }',
      'register(View);',
    ].join('\n'));
  }
});

test('contract: DYD-2989, a deferred arrow moves ahead of methods without changing their order', () => {
  for (const terminator of [';', '']) {
    check(
      `export class View { render() {} reset() {} onClick = () => this.render()${terminator} }`,
      'export class View { onClick = () => this.render(); render() {} reset() {} }',
    );
  }
});

test('contract: DYD-3230, a comment between members keeps the order error but blocks the deferred field fix', () => {
  const diagnostics = checkRefusal([
    'export class View { render() {} reset() {}',
    '  /** Redraws the view on click. */',
    '  onClick = () => this.render(); }',
  ].join('\n'));
  assert.equal(diagnostics.length, 1);
  assert.equal(diagnostics[0].messageId, 'unexpectedClassesGroupOrder');
  assert.equal(diagnostics[0].message, 'Expected "onClick" (property) to come before "reset" (public-method).');
});

const tsx = { ...config, files: ['**/*.tsx'] };
const view = { filename: 'View.tsx' };

test('contract: DYD-3007, a TSX callback moves ahead of render and reset in their original order', () => {
  check(
    'export class View { render() { return <div /> } reset() {} onClick = () => this.render(); }',
    'export class View { onClick = () => this.render(); render() { return <div /> } reset() {} }',
    tsx, view,
  );
});

test('trap: a TSX callback move must not carry a getter ahead of render', () => {
  checkRefusal(
    'export class View { render() { return <div /> } get state() { return 1 } onClick = () => this.render(); }',
    tsx, view,
  );
});

test('contract: DYD-1612, stable member groups keep field and static initialization order', async () => {
  const members = [
    'static z = log.push("first");', 'static { log.push(this.z) }', 'static a = log.push("last");',
    'z = log.push("instance");', 'a = this.z + 1;', 'constructor() { log.push(this.a) }',
    'static make() { return new C() }', 'get value() { return this.a }',
    'zMethod() { return this.#read() }', 'aMethod() {}', '#read() { return this.value }',
  ];
  const source = rows => [
    'const log = [];',
    'class C {', ...rows, '}',
    'const instance = C.make();',
    'export const counts = [C.z, C.a, instance.z, instance.zMethod(), log.push("end")];',
  ].join('\n');
  checkRefusal(source([members[10], ...members.slice(8, 10), ...members.slice(5, 8), ...members.slice(0, 5)]));
  const before = source([members[10], ...members.slice(7, 10), ...members.slice(5, 7), ...members.slice(0, 5)]);
  const after = source(members);
  const output = check(before, after);
  const run = text => import('data:text/javascript,' + encodeURIComponent(text));
  for (const text of [before, output]) assert.deepEqual((await run(text)).counts, [1, 3, 4, 5, 6]);
});

test('contract: LC-1944, TypeScript index signatures, fields and method visibility use stable groups', () => {
  const members = ['[key: string]: unknown;', 'private callback = () => 1;', 'constructor() {}',
    'public read() {}', 'protected write() {}', 'private run() {}'];
  const source = rows => ['class Store {', ...rows, '}'].join('\n');
  checkRefusal(source([...members].reverse()));
  checkRefusal('class Store { private run() {} public read() {} }');
  checkRefusal('class Store { protected write() {} public read() {} }');
  check(source([...members.slice(3), ...members.slice(0, 3).reverse()]), source(members));
});

test('contract: DYD-2998, constructor and prototype definitions may cross independently', () => {
  check(
    'class C { #help() {} get x() { return 1 } static make() {} run() {} static reset() {} id = inspect(); }',
    'class C { id = inspect(); static make() {} static reset() {} get x() { return 1 } run() {} #help() {} }',
  );
  checkRefusal('class C { static get x() { return 1 } static make() {} id = 1; }');
  checkRefusal('class C { run() {} get x() { return 1 } }');
});

test('contract: DYD-2998, exposed auto-accessors also define keys on their respective objects', () => {
  checkRefusal('class C { run() {} accessor value = 1; }');
  checkRefusal('class C { static make() {} static accessor value = 1; }');
  check('class C { run() {} accessor #x = 1; }', 'class C { accessor #x = 1; run() {} }');
  check(
    'class C { accessor x = 1; run() {} static accessor y = 2; static make() {} last = 3; }',
    'class C { static accessor y = 2; accessor x = 1; last = 3; static make() {} run() {} }',
  );
});

// Supply edits at the sorter boundary that today's stable groups normally prevent.
function proposals(...edits) {
  const rule = guardClassOrder({
    meta: perfectionist.rules['sort-classes'].meta,
    create(context) {
      return {
        'ClassBody:exit'(body) {
          for (const text of edits) {
            context.report({
              node: body, message: 'Unexpected order',
              fix: fixer => fixer.replaceTextRange([body.range[0] + 1, body.range[1] - 1], text),
            });
          }
        },
      };
    },
  });
  return { ...config, plugins: { perfectionist: { rules: { 'sort-classes': rule } } } };
}

test('trap: the proposed edit itself must keep each initialization sequence intact', () => {
  for (const [first, second] of [
    ['static x = 1;', 'static { log() }'],
    ['static { log() }', 'static accessor y = 2;'],
    ['#x = 1;', 'accessor y = 2;'],
    ['accessor #x = 1;', 'y = 2;'],
  ]) {
    checkRefusal(`class C { ${first} ${second} }`, proposals(`${second} ${first}`));
  }
});

test('trap: changed, missing, repeated or conflicting member edits withhold the entire fix', () => {
  const source = 'class C { run() {} x = 1; }';
  for (const edit of ['x = 2; run() {}', 'x = 1;', 'x = 1; x = 1;', 'x = 1; run(']) {
    checkRefusal(source, proposals(edit));
  }
  const settings = proposals('x = 1; run() {}', 'x = 2; run() {}');
  assert.equal(checkRefusal(source, settings).length, 2);
});

test('trap: one unsafe member must withhold every whole-class fix', () => {
  for (const source of [
    'class C { [key()]() {} static [key()] = 2; }',
    '@decorate class C { run() {} x = 1; }',
    'class C { @mark run() {} @mark x = 1; }',
    'class C { run(@mark n: number) {} x = 1; }',
    'class C { static { read(this.x) } method() {} static x = 1; y = 2; }',
    'class C { get read() { return 1 } static make() {} read() { return 2 } x = 1; }',
    'class C { run() {}\n// @ts-expect-error reason\nx = 1; }',
  ]) {
    checkRefusal(source);
  }
});

test('trap: initializers can observe method and accessor order before the class is used', () => {
  for (const initializer of [
    'static { this.names = Object.getOwnPropertyNames(this.prototype) }',
    'static names = Reflect.ownKeys(C.prototype);',
    'static { const target = this; inspect(target) }',
    'names = inspect(this.constructor.prototype);',
    'constructor() { inspect(new.target.prototype) }',
  ]) {
    checkRefusal('class C { make() {} ' + initializer + ' get read() { return 1 } }');
  }
});

test('trap: an instance initializer can call a helper with access to the class binding', () => {
  checkRefusal([
    'function inspect() { return Reflect.ownKeys(C.prototype) }',
    'class C { make() {} names = inspect(); get read() { return 1 } }',
  ].join('\n'));
});

test('trap: an alphabetical sort would reverse field initialization', () => {
  const source = 'class C { z = record(1); a = record(2); }';
  checkRefusal(source, { ...config, rules: { 'perfectionist/sort-classes': 'error' } });
});
