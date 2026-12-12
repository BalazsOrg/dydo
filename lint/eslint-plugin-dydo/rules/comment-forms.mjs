import { todoOrQuirk } from '../lib/comment-forms.mjs';
import { isDoc, lines } from '../lib/comment-text.mjs';
import { find } from '../lib/content-bans.mjs';
import { check } from '../lib/doc-shape.mjs';
import { isPublishedFile, surface } from '../lib/published-surface.mjs';
import { toolDirective } from '../lib/tool-directive.mjs';
import { messages, violation } from '../lib/violation.mjs';

const droppedBecause = {
  undeclared: 'no jsxEmitter is set for this file, so the rule cannot tell whether its JSX emitter keeps a pragma '
    + 'that carries a reason; TypeScript keeps it and Babel drops it',
  babel: 'Babel drops a JSX pragma once a reason follows it',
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
      properties: { jsxEmitter: { enum: ['typescript', 'babel'] } },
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
        const jsxEmitter = context.options[0]?.jsxEmitter ?? null;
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
          const directive = toolDirective(comment, comment.range[1] <= firstToken, jsxEmitter);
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
