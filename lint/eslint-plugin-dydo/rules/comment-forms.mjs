import { todoOrQuirk } from '../lib/comment-forms.mjs';
import { isDoc, lines } from '../lib/comment-text.mjs';
import { find } from '../lib/content-bans.mjs';
import { check } from '../lib/doc-shape.mjs';
import { isPublishedFile, surface } from '../lib/published-surface.mjs';
import { fileJsx, toolDirective } from '../lib/tool-directive.mjs';
import { messages, violation } from '../lib/violation.mjs';

const droppedBecause = {
  undeclared: 'no jsxEmitter is set for this file, so the rule cannot tell whether its JSX emitter keeps a pragma '
    + 'that carries a reason; TypeScript keeps it and Babel drops it',
  babel: 'Babel drops a JSX pragma once a reason follows it',
  automatic: 'TypeScript ignores @jsx and @jsxFrag under the automatic JSX runtime',
  'runtime-undeclared': 'no jsxRuntime is set for this file and no @jsxRuntime or @jsxImportSource settles it, so the '
    + 'rule cannot tell whether TypeScript applies @jsx or @jsxFrag; it applies them only under the classic runtime',
  'classic-import-source': 'TypeScript ignores @jsxImportSource under the classic JSX runtime that @jsxRuntime classic sets',
  'runtime-value': 'TypeScript reads @jsxRuntime only as classic or automatic',
  repeated: 'the file repeats this pragma or @jsxRuntime, and TypeScript applies only one of them',
  'no-argument': 'the pragma has no argument TypeScript can apply',
};

const isComment = (token) => token.type === 'Line' || token.type === 'Block';

const mayBeTodoOrQuirk = (comment) => comment.value.includes('TODO(') || comment.value.includes('QUIRK(');

const ledBy = (sourceCode, comment, decorators, isDeclaration) => {
  const before = sourceCode.getTokenBefore(comment);
  const token = sourceCode.getTokenAfter(comment, { includeComments: true });
  if (!token || isComment(token) || before?.loc.end.line === comment.loc.start.line) {
    return null;
  }
  const decorator = decorators.get(token.range[0]);
  if (decorator) {
    return isDeclaration(decorator.parent) ? decorator.parent : null;
  }
  for (let node = sourceCode.getNodeByRangeIndex(token.range[0]); node?.range[0] === token.range[0]; node = node.parent) {
    if (isDeclaration(node)) {
      return node;
    }
  }
  return null;
};

export default {
  meta: {
    type: 'problem',
    docs: { description: "A comment is one of dydo DR 074's allowed forms." },
    schema: [{
      type: 'object',
      properties: { jsxEmitter: { enum: ['typescript', 'babel'] }, jsxRuntime: { enum: ['classic', 'automatic'] } },
      dependencies: { jsxRuntime: { properties: { jsxEmitter: { enum: ['typescript'] } }, required: ['jsxEmitter'] } },
      additionalProperties: false,
    }],
    messages,
  },
  create(context) {
    const { sourceCode } = context;
    if (typeof sourceCode.getAllComments !== 'function') {
      return {};
    }
    const decorators = new Map();
    return {
      Decorator: (node) => void decorators.set(node.range[0], node),
      'Program:exit': (program) => {
        const firstToken = sourceCode.ast.tokens[0]?.range[0] ?? Infinity;
        const { jsxEmitter = null, jsxRuntime = null } = context.options[0] ?? {};
        const jsx = {
          emitter: jsxEmitter,
          ...(jsxEmitter === 'typescript' ? fileJsx(sourceCode.getAllComments(), firstToken, jsxRuntime) : {}),
        };
        const { isDeclaration, isPublished } = surface(program, sourceCode.scopeManager?.acquire(program, true));
        let publishedFile;
        const onSurface = (comment) => {
          const declaration = ledBy(sourceCode, comment, decorators, isDeclaration);
          if (declaration === null || !isPublished(declaration)) {
            return false;
          }
          publishedFile ??= isPublishedFile(context.filename);
          return publishedFile;
        };
        const evaluate = (comment) => {
          const directive = toolDirective(comment, comment.range[1] <= firstToken, jsx);
          if (directive?.dropped) {
            return find(directive.content) ?? violation('jsx-pragma', { why: droppedBecause[directive.dropped] });
          }
          if (directive) {
            return find(directive.content) ?? (directive.reasoned ? null : violation('reason'));
          }
          const form = mayBeTodoOrQuirk(comment) ? todoOrQuirk(lines(comment)) : null;
          if (form) {
            return form.banned;
          }
          if (!isDoc(comment)) {
            return violation('form');
          }
          if (!onSurface(comment)) {
            return violation('surface');
          }
          const text = lines(comment);
          return find(text.join('\n')) ?? check(text);
        };
        for (const comment of sourceCode.getAllComments()) {
          const found = evaluate(comment);
          if (found) {
            context.report({ loc: comment.loc, ...found });
          }
        }
      },
    };
  },
};
