import { stepdownOrder } from './stepdown-order.mjs';
import { hasScopedDirectives } from './order-safety.mjs';

const TYPE_DEFINITIONS = /^(?:(?:template )*(?:typedef (?:(?:property|prop) )*|callback (?:(?:param|arg|argument) )*(?:returns? )?))+$/u;

export default {
  meta: {
    type: 'suggestion',
    fixable: 'code',
    schema: [],
    messages: {
      order: 'Move {{name}} to the position of {{slot}} in caller-first order.',
      unsafe: 'Cannot safely reorder {{name}} into caller-first order. {{reason}}',
    },
  },
  create(context) {
    const { sourceCode } = context;
    let opaque = false;
    return {
      'Identifier[name="eval"], JSXElement, JSXFragment'() { opaque = true; },
      'CallExpression[callee.type="MemberExpression"]'({ callee }) {
        const method = callee.property.name ?? callee.property.value;
        if (['mock', 'unmock', 'hoisted'].includes(method)) opaque = true;
      },
      'Program:exit'(program) {
        const scope = sourceCode.scopeManager.acquire(program, true);
        if (scope?.type !== 'module') return;
        const functions = collectFunctions(program.body);
        if (functions.length < 2) return;
        connectReferences(functions, scope);
        const moves = stepdownOrder(functions)
          .map((fn, i) => ({ fn, slot: functions[i] }))
          .filter(({ fn, slot }) => fn !== slot);
        if (!moves.length) return;
        const reason = unsafeReason(sourceCode, program.body, moves, opaque);
        for (const [i, { fn, slot }] of moves.entries()) {
          context.report({
            node: fn.id ?? fn.statement,
            messageId: reason ? 'unsafe' : 'order',
            data: { name: fn.id?.name ?? 'default', slot: slot.id?.name ?? 'default', reason },
            fix: !reason && i === 0 ? fixer => reorder(fixer, sourceCode, moves) : null,
          });
        }
      },
    };
  },
};

function collectFunctions(statements) {
  const functions = [];
  const signatures = new Map();
  for (const [index, statement] of statements.entries()) {
    const node = declaration(statement);
    if (!node) continue;
    const unit = { statement, index, first: statement, exported: statement !== node, movable: true };
    // The signatures of a default export and its implementation need not agree on a name.
    const overloaded = statement.type === 'ExportDefaultDeclaration' ? 'default' : node.id?.name;
    if (node.type === 'TSDeclareFunction' && !node.declare) {
      const positions = signatures.get(overloaded) ?? [];
      positions.push(index);
      signatures.set(overloaded, positions);
    } else if (node.type === 'FunctionDeclaration' && node.body) {
      const positions = signatures.get(overloaded) ?? [];
      const start = index - positions.length;
      unit.movable = positions.every((position, offset) => position === start + offset);
      functions.push({ ...unit, first: statements[start], node, id: node.id });
    } else if (node.type === 'VariableDeclaration' && ['let', 'const', 'var'].includes(node.kind)) {
      const movable = node.kind !== 'var' && node.declarations.length === 1;
      for (const { id, init } of node.declarations.filter(functionBinding)) {
        functions.push({ ...unit, node: init, id, movable });
      }
    } else if (statement.type === 'ExportDefaultDeclaration' && isFunctionExpression(node)) {
      functions.push({ ...unit, node });
    }
  }
  return functions.map(unit => ({ ...unit, calls: new Set(), callers: new Set() }));
}

function declaration(statement) {
  return 'declaration' in statement ? statement.declaration : statement;
}

function functionBinding({ id, init }) {
  return id.type === 'Identifier' && isFunctionExpression(init);
}

function connectReferences(functions, scope) {
  const owners = new Map(functions.map(unit => [unit.node, unit]));
  const edges = [];
  for (const target of functions) {
    const binding = scope.set.get(target.id?.name);
    if (!binding) continue;
    if (binding.defs.some(def => def.node.type === 'TSModuleDeclaration')) target.movable = false;
    collectEdges(binding.references, target, owners, edges);
  }
  for (const { owner, target } of edges.sort((a, b) => a.position - b.position)) {
    owner.calls.add(target);
    target.callers.add(owner);
  }
}

function collectEdges(references, target, owners, edges) {
  for (const ref of references) {
    if (!ref.isRead() || ref.isValueReference === false) continue;
    const node = ref.identifier;
    if (isExport(node.parent)) target.exported = true;
    if (returnedReference(node)) continue;
    let parent = node.parent;
    while (parent && !owners.has(parent) && parent.type !== 'TSTypeQuery') parent = parent.parent;
    const owner = owners.get(parent);
    if (owner && owner !== target) edges.push({ owner, target, position: node.range[0] });
  }
}

function isExport(parent) {
  if (parent.type === 'ExportDefaultDeclaration') return true;
  return parent.type === 'ExportSpecifier' && parent.exportKind !== 'type' && parent.parent.exportKind !== 'type';
}

function returnedReference(node) {
  let parent = node.parent;
  while (['TSAsExpression', 'TSSatisfiesExpression', 'TSNonNullExpression', 'TSTypeAssertion',
    'TSInstantiationExpression'].includes(parent.type) && parent.expression === node) {
    node = parent;
    parent = node.parent;
  }
  return parent.type === 'ReturnStatement' || (parent.type === 'ArrowFunctionExpression' && parent.body === node);
}

function unsafeReason(source, statements, moves, opaque) {
  if (hasScopedDirectives(source)) return 'A scoped directive could change its target.';
  let region = 0;
  const regions = statements.map(statement => passive(statement) ? region : ++region);
  for (const { fn, slot } of moves) {
    if (!fn.movable) return 'The declaration cannot move independently.';
    const trailing = source.getCommentsAfter(fn.statement)[0];
    if (trailing?.loc.start.line === fn.statement.loc.end.line) return 'A trailing comment could change its target.';
    const [start] = range(source, fn);
    if (source.getCommentsBefore(fn.first).some(comment => comment.range[0] < start && typesFunction(comment))) {
      return 'A comment that types its function could change its target.';
    }
    if (!isFunctionExpression(fn.node)) continue;
    if (opaque) return 'Implicit or hoisted references may read this binding early.';
    if (regions[fn.index] !== regions[slot.index]) return 'Moving an initializer across executable code could change evaluation.';
  }
  if (reordersExports(statements, moves)) return 'The exports of a CommonJS build could change order.';
}

function reordersExports(statements, moves) {
  const moved = new Map(moves.map(({ fn, slot }) => [slot.statement, fn.statement]));
  const after = statements.map(statement => moved.get(statement) ?? statement).filter(exportsValue);
  return statements.filter(exportsValue).some((statement, i) => statement !== after[i]);
}

function exportsValue({ type, exportKind, declaration: node, specifiers }) {
  if (!type.startsWith('Export') || exportKind === 'type') return false;
  if (node) return !['TSDeclareFunction', 'TSInterfaceDeclaration'].includes(node.type);
  return !specifiers || specifiers.some(specifier => specifier.exportKind !== 'type');
}

/** TypeScript can give these tags to the function below the comment, whatever else it says and whatever lines stand between. */
function typesFunction(comment) {
  if (comment.type !== 'Block' || !comment.value.startsWith('*')) return false;
  const tags = Array.from(comment.value.matchAll(/@(\w+)/gu), ([, tag]) => `${tag} `).join('');
  if (TYPE_DEFINITIONS.test(tags)) return false;
  return /@(?:param|arg|argument|returns?|type|template|this|overload|class|constructor|extends|augments|implements|satisfies|internal|callback|enum)\b/u
    .test(comment.value) || (isFileDirective(comment) && /@(?:typedef|property|prop|import)\b/u.test(comment.value));
}

function passive(statement) {
  const node = declaration(statement);
  if (!node || node.declare) return true;
  if (['FunctionDeclaration', 'TSDeclareFunction', 'TSTypeAliasDeclaration', 'TSInterfaceDeclaration',
    'EmptyStatement'].includes(node.type)) return true;
  if (node.type === 'VariableDeclaration' && ['const', 'let'].includes(node.kind)) {
    return node.declarations.every(functionBinding);
  }
  return statement.type === 'ExportDefaultDeclaration' && isFunctionExpression(node);
}

function reorder(fixer, source, moves) {
  return moves.map(({ fn, slot }) => {
    const span = range(source, fn);
    let text = source.text.slice(...span);
    const next = source.getTokenAfter(slot.statement);
    if (isFunctionExpression(fn.node) && next && !text.endsWith(';') &&
      (next.loc.start.line === slot.statement.loc.end.line || /^[([\x60.+\-/*<>=?%&|^,]/u.test(next.value))) {
      text += ';';
    }
    if (span[0] < fn.first.range[0] && source.getTokenBefore(slot.first)?.loc.end.line === slot.first.loc.start.line) {
      text = '\n' + text;
    }
    return fixer.replaceTextRange(range(source, slot), text);
  });
}

function range(source, fn) {
  let first = fn.first;
  const previous = source.getTokenBefore(first);
  const comments = source.getCommentsBefore(first);
  // TypeScript reads every @overload comment above a function, whatever blank lines stand between them.
  const overloads = comments.findIndex(isOverload);
  for (const [index, comment] of [...comments.entries()].reverse()) {
    const apart = comment.loc.end.line + 1 < first.loc.start.line && (overloads < 0 || index < overloads);
    if (apart || previous?.loc.end.line === comment.loc.start.line) break;
    if (isFileDirective(comment)) break;
    first = comment;
  }
  return [first.range[0], fn.statement.range[1]];
}

function isFileDirective({ type, value }) {
  return type === 'Shebang' || /^\s*(?:!|\/\s*<|eslint\b)/u.test(value) ||
    /@(?:license|preserve|jsx\w*|ts-(?:no)?check|jest-[\w-]+|vitest-environment|flow)\b/u.test(value);
}

function isOverload(comment) {
  return comment.type === 'Block' && /^\*[\s\S]*@overload\b/u.test(comment.value);
}

function isFunctionExpression(node) {
  return node?.type === 'ArrowFunctionExpression' || node?.type === 'FunctionExpression';
}
