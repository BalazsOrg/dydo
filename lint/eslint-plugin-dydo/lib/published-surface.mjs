import { existsSync, readFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';

const exportStatements = new Set(['ExportNamedDeclaration', 'ExportDefaultDeclaration', 'TSExportAssignment']);

const namedDeclarations = new Set([
  'FunctionDeclaration', 'ClassDeclaration', 'VariableDeclaration', 'TSDeclareFunction', 'TSInterfaceDeclaration',
  'TSTypeAliasDeclaration', 'TSEnumDeclaration', 'TSModuleDeclaration',
]);

const members = new Set([
  'MethodDefinition', 'PropertyDefinition', 'AccessorProperty', 'TSAbstractMethodDefinition', 'TSAbstractPropertyDefinition',
  'TSAbstractAccessorProperty', 'TSIndexSignature', 'TSPropertySignature', 'TSMethodSignature', 'TSCallSignatureDeclaration',
  'TSConstructSignatureDeclaration', 'TSEnumMember',
]);

const containers = new Set([
  'ClassBody', 'ClassExpression', 'TSInterfaceBody', 'TSEnumBody', 'TSTypeLiteral', 'TSTypeAnnotation', 'TSUnionType',
  'TSIntersectionType', 'TSArrayType', 'TSTupleType', 'TSNamedTupleMember', 'TSOptionalType', 'TSRestType', 'TSTypeOperator',
  'TSTypeReference', 'TSTypeParameterInstantiation', 'TSFunctionType', 'TSConstructorType',
]);

const isDeclaration = (node) =>
  members.has(node.type)
  || namedDeclarations.has(node.type)
  || node.type === 'VariableDeclarator'
  || (exportStatements.has(node.type) && (node.type !== 'ExportNamedDeclaration' || node.declaration !== null));

const concreteTargets = (target, found) => {
  if (typeof target === 'string') {
    if (target.startsWith('./') && !target.includes('*') && !target.endsWith('/')) {
      found.push(target);
    }
  } else if (Array.isArray(target)) {
    target.forEach((entry) => concreteTargets(entry, found));
  } else if (target !== null && typeof target === 'object') {
    Object.entries(target).filter(([key]) => !key.includes('*')).forEach(([, entry]) => concreteTargets(entry, found));
  }
  return found;
};

const findManifest = (folder) => {
  for (let current = folder; ; current = dirname(current)) {
    const manifest = join(current, 'package.json');
    if (existsSync(manifest)) {
      return manifest;
    }
    if (dirname(current) === current) {
      return null;
    }
  }
};

const readTargets = (manifest) => {
  try {
    const { exports } = JSON.parse(readFileSync(manifest, 'utf8'));
    return concreteTargets(exports, []).map((target) => resolve(dirname(manifest), target));
  } catch {
    return [];
  }
};

export const fileSystemLifetimeMs = 5000;

const remembered = (cache, key, read) => {
  const now = Date.now();
  const known = cache.get(key);
  if (known && now - known.at < fileSystemLifetimeMs) {
    return known.value;
  }
  const value = read(key);
  cache.set(key, { value, at: now });
  return value;
};

const manifestOfFolder = new Map();

const targetsOfManifest = new Map();

export const isPublishedFile = (filename) => {
  const file = resolve(filename);
  const manifest = remembered(manifestOfFolder, dirname(file), findManifest);
  return manifest !== null && remembered(targetsOfManifest, manifest, readTargets).includes(file);
};

const identifierName = (node) => (node?.type === 'Identifier' ? [node.name] : []);

const isNamed = (node, name) => node.type === 'Identifier' && node.name === name;

const propertyIs = (node, name) => (node.computed ? node.property.type === 'Literal' && node.property.value === name : isNamed(node.property, name));

const isModuleExports = (node) => node.type === 'MemberExpression' && isNamed(node.object, 'module') && propertyIs(node, 'exports');

const isAssignment = (node) => node.type === 'AssignmentExpression' && node.operator === '=';

const isExports = (node) => isNamed(node, 'exports') || isModuleExports(node);

const isExported = (left) => isExports(left) || (left.type === 'MemberExpression' && isExports(left.object));

const namesIn = (value) => (value.type === 'ObjectExpression'
  ? value.properties.flatMap((property) => (property.type === 'Property' ? identifierName(property.value) : []))
  : identifierName(value));

const commonJsNames = (program) => {
  const names = [];
  const valueOf = (node) => {
    if (!node || !isAssignment(node)) {
      return node;
    }
    const value = valueOf(node.right);
    if (isExported(node.left)) {
      names.push(...namesIn(value));
    }
    return value;
  };
  for (const statement of program.body) {
    valueOf(statement.type === 'ExpressionStatement' ? statement.expression : null);
    (statement.type === 'VariableDeclaration' ? statement.declarations : []).forEach(({ init }) => valueOf(init));
  }
  return names;
};

const namesExportedBy = (statement) => {
  switch (statement.type) {
    case 'ExportNamedDeclaration':
      return statement.declaration || statement.source ? [] : statement.specifiers.map((specifier) => specifier.local.name);
    case 'ExportDefaultDeclaration':
      return identifierName(statement.declaration);
    case 'TSExportAssignment':
      return identifierName(statement.expression);
    default:
      return [];
  }
};

const exportedNames = (program, declared) => new Set([
  ...program.body.flatMap(namesExportedBy),
  ...(declared('module') || declared('exports') ? [] : commonJsNames(program)),
]);

const bindingNames = (pattern) => {
  switch (pattern?.type) {
    case 'Identifier':
      return [pattern.name];
    case 'ObjectPattern':
      return pattern.properties.flatMap((property) => bindingNames(property.type === 'RestElement' ? property : property.value));
    case 'ArrayPattern':
      return pattern.elements.flatMap(bindingNames);
    case 'AssignmentPattern':
      return bindingNames(pattern.left);
    case 'RestElement':
      return bindingNames(pattern.argument);
    default:
      return [];
  }
};

const declaredNames = (node) => (node.type === 'VariableDeclaration'
  ? node.declarations.flatMap((declarator) => bindingNames(declarator.id))
  : [node.id?.name]);

const isPrivate = (node) => node.accessibility === 'private' || node.key?.type === 'PrivateIdentifier';

const isAmbient = (namespace) => {
  for (let current = namespace; current; current = current.parent) {
    if (current.type === 'TSModuleDeclaration' && current.declare) {
      return true;
    }
  }
  return false;
};

export const surface = (program, scope) => {
  const declared = (name) => (scope?.set.get(name)?.defs.length ?? 0) > 0;
  let names;
  const exported = (declaredBy) => {
    names ??= exportedNames(program, declared);
    return declaredBy.some((name) => names.has(name));
  };

  const owner = (node) => {
    for (let current = node.parent; current; current = current.parent) {
      if (isDeclaration(current)) {
        return current;
      }
      if (!containers.has(current.type)) {
        return null;
      }
    }
    return null;
  };

  const inScope = (node, declaredBy) => {
    const parent = node.parent;
    if (exportStatements.has(parent.type)) {
      return isPublished(parent);
    }
    if (parent.type === 'TSModuleBlock') {
      return isAmbient(parent.parent) && isPublished(parent.parent);
    }
    return parent.type === 'Program' && exported(declaredBy);
  };

  const isPublished = (node) => {
    if (exportStatements.has(node.type)) {
      return node.parent.type === 'Program' || (node.parent.type === 'TSModuleBlock' && isPublished(node.parent.parent));
    }
    if (members.has(node.type)) {
      const declaration = owner(node);
      return !isPrivate(node) && declaration !== null && isPublished(declaration);
    }
    if (node.type === 'VariableDeclarator') {
      return inScope(node.parent, bindingNames(node.id));
    }
    return inScope(node, declaredNames(node));
  };

  return { isDeclaration, isPublished };
};
