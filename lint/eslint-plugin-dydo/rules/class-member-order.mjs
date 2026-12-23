import { hasScopedDirectives } from './order-safety.mjs';

export default function guardClassOrder(sortClasses) {
  return {
    ...sortClasses,
    create(context) {
      const reports = [];
      const reportOnly = !stableInitializers(context.options) || hasScopedDirectives(context.sourceCode);
      const collect = Object.create(context, { report: { value: report => reports.push(report) } });
      const listeners = sortClasses.create(collect);
      return {
        ...listeners,
        'ClassBody:exit'(body) {
          listeners['ClassBody:exit'](body);
          if (!reports.length) return;
          const batch = reports.splice(0);
          const unsafe = reportOnly || sensitive(body) ||
            batch.some(r => r.messageId === 'unexpectedClassesDependencyOrder');
          const fix = unsafe ? null : checkedFix(context, body, batch);
          for (const report of batch) context.report({ ...report, fix });
        },
      };
    },
  };
}

function stableInitializers(options) {
  const [sort] = options;
  if (options.length !== 1 || sort.type !== 'unsorted' || !sort.useExperimentalDependencyDetection ||
    sort.customGroups?.length || !sort.groups) return false;
  const groups = sort.groups.map(group => [group].flat());
  const fields = groups.findIndex(group => group.includes('property'));
  const statics = groups.findIndex(group => group.includes('static-property'));
  if (statics < 0 || statics >= fields) return false;
  for (const [index, group] of groups.entries()) {
    for (const selector of group) {
      if (typeof selector !== 'string') return false;
      if (!selector.endsWith('property') && selector !== 'static-block') continue;
      if (index !== (selector.startsWith('static-') ? statics : fields)) return false;
    }
  }
  return groups[fields].includes('accessor-property') && groups[statics].includes('static-accessor-property') &&
    groups[statics].includes('static-block');
}

function sensitive(body) {
  if (body.parent.decorators?.length) return true;
  const keys = new Map();
  for (const member of body.body) {
    if (member.computed || member.decorators?.length || member.value?.params?.some(decorated)) return true;
    if (!member.key || member.value?.type === 'TSEmptyBodyFunctionExpression') continue;
    const key = member.key;
    const name = key.type === 'PrivateIdentifier' ? '#' + key.name : key.name ?? key.value;
    const id = String(!!member.static) + ':' + name;
    if (keys.has(id)) {
      const pair = new Set([keys.get(id), member.kind]);
      if (!pair.has('get') || !pair.has('set')) return true;
      keys.set(id, 'pair');
    } else {
      keys.set(id, member.kind);
    }
  }
  return false;
}

function decorated(parameter) {
  return parameter.decorators?.length || parameter.parameter?.decorators?.length ||
    parameter.left?.decorators?.length;
}

// Perfectionist repeats one merged edit on every report. Validate it once, before
// any report can offer a partial or conflicting fix.
function checkedFix(context, body, reports) {
  let checked;
  return fixer => {
    if (checked !== undefined) return checked;
    const edits = reports.map(report => report.fix?.(fixer));
    const edit = edits[0];
    checked = edits.every(candidate => sameEdit(candidate, edit)) && preservesOrder(context, body, edit)
      ? edit : null;
    return checked;
  };
}

function sameEdit(candidate, edit) {
  if (!Array.isArray(candidate?.range) || candidate.range.length !== 2) return false;
  const [start, end] = candidate.range;
  return Number.isInteger(start) && Number.isInteger(end) && start === edit.range[0] && end === edit.range[1] &&
    typeof candidate.text === 'string' && candidate.text === edit.text;
}

function preservesOrder(context, body, edit) {
  const [start, end] = edit.range;
  const [open, close] = body.range;
  if (start <= open || end >= close || start >= end) return false;
  // Parse the complete edited body, including untouched members outside the fix range.
  const source = context.sourceCode.text;
  const header = body.parent.superClass ? 'class Candidate extends Base ' : 'class Candidate ';
  const proposed = header + source.slice(open, start) + edit.text + source.slice(end, close);
  let parsed;
  try {
    parsed = context.languageOptions.parser.parse(proposed, {
      filePath: context.filename,
      ecmaVersion: 'latest', sourceType: 'module', range: true,
    });
  } catch {
    return false;
  }
  const candidate = parsed.body?.[0]?.body;
  if (candidate?.type !== 'ClassBody' || parsed.body.length !== 1 ||
    candidate.range?.[0] !== header.length || candidate.range[1] !== proposed.length) return false;

  const originals = memberTexts(body, source);
  const replacements = memberTexts(candidate, proposed, originals);
  return originals && replacements && originals.size === replacements.size &&
    sameSequences(originals, replacements);
}

function sameSequences(originals, replacements) {
  // Each sequence must visit the original members in increasing source order.
  const last = new Map();
  for (const [text, replacement] of replacements) {
    const member = originals.get(text);
    if (!member || member.type !== replacement.type) return false;
    const sequences = observableSequences(member);
    if (!sequences) return false;
    for (const sequence of sequences) {
      if (last.get(sequence) >= member.range[0]) return false;
      last.set(sequence, member.range[0]);
    }
  }
  return true;
}

function memberTexts(body, source, originals) {
  const members = new Map();
  let cursor = body.range[0] + 1;
  for (const member of body.body) {
    const [start, end] = member.range;
    let text = source.slice(start, end);
    // Perfectionist may terminate a field moved onto the same line as another member.
    const field = member.type === 'PropertyDefinition' || member.type === 'AccessorProperty';
    if (originals && field && text.endsWith(';') && !originals.has(text)) text = text.slice(0, -1);
    if (members.has(text) || source.slice(cursor, start).trim()) return null;
    members.set(text, member);
    cursor = end;
  }
  return source.slice(cursor, body.range[1] - 1).trim() ? null : members;
}

function observableSequences(member) {
  const initialization = member.static ? 'static' : 'instance';
  const definitions = member.static ? 'constructor' : 'prototype';
  switch (member.type) {
    case 'StaticBlock': return ['static'];
    case 'PropertyDefinition': return [initialization];
    case 'AccessorProperty':
      return member.key.type === 'PrivateIdentifier' ? [initialization] : [initialization, definitions];
    case 'MethodDefinition':
      return member.kind === 'constructor' || member.key.type === 'PrivateIdentifier' ? [] : [definitions];
    case 'TSIndexSignature': return [];
    default: return null;
  }
}
