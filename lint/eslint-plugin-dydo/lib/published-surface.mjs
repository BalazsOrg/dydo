import { existsSync, readFileSync, statSync } from 'node:fs';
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

const nearestManifest = (folder) => {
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

const manifests = new Map();

const publishedTargets = (manifest) => {
  try {
    const { mtimeMs, size } = statSync(manifest);
    const known = manifests.get(manifest);
    if (known?.mtimeMs === mtimeMs && known.size === size) {
      return known.targets;
    }
    const { exports } = JSON.parse(readFileSync(manifest, 'utf8'));
    const targets = concreteTargets(exports, []).map((target) => resolve(dirname(manifest), target));
    manifests.set(manifest, { mtimeMs, size, targets });
    return targets;
  } catch {
    manifests.delete(manifest);
    return [];
  }
};

export const isPublishedFile = (filename) => {
  const file = resolve(filename);
  const manifest = nearestManifest(dirname(file));
  if (!manifest) {
    return false;
  }
  return publishedTargets(manifest).includes(file);
};

const exportedNames = (program) => {
  const names = new Set();
  for (const statement of program.body) {
    if (statement.type === 'ExportNamedDeclaration' && !statement.declaration && !statement.source) {
      statement.specifiers.forEach((specifier) => names.add(specifier.local.name));
    } else if (statement.type === 'ExportDefaultDeclaration' && statement.declaration.type === 'Identifier') {
      names.add(statement.declaration.name);
    } else if (statement.type === 'TSExportAssignment' && statement.expression.type === 'Identifier') {
      names.add(statement.expression.name);
    }
  }
  return names;
};

const declaredNames = (node) => (node.type === 'VariableDeclaration'
  ? node.declarations.map((declarator) => declarator.id.name)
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

export const surface = (program) => {
  let names;
  const exported = (declaredBy) => {
    names ??= exportedNames(program);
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
      return inScope(node.parent, [node.id.name]);
    }
    return inScope(node, declaredNames(node));
  };

  return { isDeclaration, isPublished };
};
