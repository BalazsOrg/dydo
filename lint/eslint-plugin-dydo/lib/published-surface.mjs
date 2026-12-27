import { existsSync, readFileSync } from 'node:fs';
import { dirname, join, resolve } from 'node:path';

const declarations = new Set([
  'FunctionDeclaration', 'ClassDeclaration', 'VariableDeclaration', 'VariableDeclarator', 'ExportDefaultDeclaration',
  'TSDeclareFunction', 'TSInterfaceDeclaration', 'TSTypeAliasDeclaration', 'TSEnumDeclaration', 'TSModuleDeclaration', 'TSExportAssignment',
  'MethodDefinition', 'PropertyDefinition', 'AccessorProperty', 'TSAbstractMethodDefinition', 'TSAbstractPropertyDefinition',
  'TSAbstractAccessorProperty', 'TSIndexSignature', 'TSPropertySignature', 'TSMethodSignature', 'TSCallSignatureDeclaration',
  'TSConstructSignatureDeclaration', 'TSEnumMember',
]);

const functions = new Set(['FunctionDeclaration', 'FunctionExpression', 'ArrowFunctionExpression']);

export const isDeclaration = (node) => declarations.has(node.type)
  || (node.type === 'ExportNamedDeclaration' && node.declaration !== null)
  || (node.type === 'ExpressionStatement' && node.expression.type === 'AssignmentExpression');

const isInFunction = ({ parent }) => Boolean(parent) && (functions.has(parent.type) || isInFunction(parent));

export const mayCarryDoc = (node) => node.accessibility !== 'private' && node.key?.type !== 'PrivateIdentifier' && !isInFunction(node);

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
