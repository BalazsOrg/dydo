import { basename, dirname, isAbsolute, relative, resolve } from 'node:path';

export const splitCommandLine = (line) => {
  const args = [];
  let current = '';
  let quoted = false;
  let started = false;
  for (const character of line) {
    if (character === '"') {
      quoted = !quoted;
      started = true;
    } else if (character === ' ' && !quoted) {
      if (started) {
        args.push(current);
      }
      current = '';
      started = false;
    } else {
      current += character;
      started = true;
    }
  }
  if (started) {
    args.push(current);
  }
  return args;
};

export const compilerInvocation = (log, projectDirectory) => {
  const line = log.split(/\r?\n/).findLast((text) => /\bcsc(?:\.exe|\.dll)?\s+\/noconfig\b/.test(text));
  if (!line) {
    throw new Error('the build log holds no compiler command line');
  }
  const args = splitCommandLine(line.slice(line.search(/\/noconfig\b/)));
  const option = (name) => args.filter((arg) => arg.startsWith(`/${name}:`)).map((arg) => arg.slice(name.length + 2));
  const at = (path) => (isAbsolute(path) ? path : resolve(projectDirectory, path));
  const isOption = (arg) => /^\/[a-z][a-z0-9]*(?:[+-]?$|:)/i.test(arg);
  return {
    sources: args.filter((arg) => !isOption(arg) && arg.endsWith('.cs')).map(at),
    configs: option('analyzerconfig').map(at),
    noWarn: new Set(option('nowarn').flatMap((list) => list.split(/[,;]/)).map((id) => id.trim()).filter(Boolean)),
  };
};

const globToRegex = (glob) => {
  let pattern = '';
  for (let index = 0; index < glob.length; index++) {
    const character = glob[index];
    if (character === '*' && glob[index + 1] === '*') {
      pattern += '.*';
      index++;
    } else if (character === '*') {
      pattern += '[^/]*';
    } else if (character === '?') {
      pattern += '[^/]';
    } else if (character === '{') {
      const close = glob.indexOf('}', index);
      pattern += `(?:${glob.slice(index + 1, close).split(',').map((part) => part.replace(/[.+^$()|\\]/g, '\\$&')).join('|')})`;
      index = close;
    } else if (character === '[') {
      const close = glob.indexOf(']', index);
      pattern += glob.slice(index, close + 1);
      index = close;
    } else {
      pattern += character.replace(/[.+^$()|\\]/g, '\\$&');
    }
  }
  return new RegExp(`^${pattern}$`);
};

export const parseConfig = (text, path) => {
  const sections = [];
  const top = new Map();
  let current = null;
  for (const raw of text.split(/\r?\n/)) {
    const line = raw.trim();
    if (line === '' || line.startsWith('#') || line.startsWith(';')) {
      continue;
    }
    const header = /^\[(.*)\]$/.exec(line);
    if (header) {
      current = { glob: header[1], settings: new Map() };
      sections.push(current);
      continue;
    }
    const pair = /^([^=:]+)[=:](.*)$/.exec(line);
    if (pair) {
      (current ? current.settings : top).set(pair[1].trim().toLowerCase(), pair[2].trim().toLowerCase());
    }
  }
  const global = top.get('is_global') === 'true' || basename(path).endsWith('.globalconfig');
  return { path, directory: dirname(path), global, root: top.get('root') === 'true', top, sections };
};

const sectionMatches = (config, file) => {
  const path = relative(config.directory, file).split('\\').join('/');
  if (path.startsWith('..')) {
    return () => false;
  }
  return (glob) => {
    const anchored = glob.includes('/') ? glob.replace(/^\//, '') : `**/${glob}`;
    return globToRegex(anchored).test(path) || (!glob.includes('/') && globToRegex(glob).test(path));
  };
};

export const settingsFor = (configs, file) => {
  const editor = configs.filter((config) => !config.global && file.startsWith(`${config.directory}/`))
    .sort((a, b) => a.directory.length - b.directory.length);
  const rootIndex = editor.findLastIndex((config) => config.root);
  const values = new Map();
  for (const config of rootIndex >= 0 ? editor.slice(rootIndex) : editor) {
    const matches = sectionMatches(config, file);
    config.sections.filter((section) => matches(section.glob)).forEach((section) => section.settings.forEach((value, key) => values.set(key, value)));
  }
  const global = new Map();
  configs.filter((config) => config.global).forEach((config) => config.top.forEach((value, key) => global.set(key, value)));
  return { editor: values, global };
};

const off = new Set(['none', 'silent', 'hidden']);

export const isEnabled = ({ editor, global }, rule, noWarn) => {
  const keys = [
    `dotnet_diagnostic.${rule.id.toLowerCase()}.severity`,
    `dotnet_analyzer_diagnostic.category-${rule.category.toLowerCase()}.severity`,
    'dotnet_analyzer_diagnostic.severity',
  ];
  const severity = keys.map((key) => editor.get(key) ?? global.get(key)).find((value) => value !== undefined);
  if (noWarn.has(rule.id)) {
    return false;
  }
  if (severity === undefined || severity === 'default') {
    return rule.enabledByDefault;
  }
  return !off.has(severity);
};

export const enabledRuleIds = (log, sarif, projectDirectory, read) => {
  const { sources, configs, noWarn } = compilerInvocation(log, projectDirectory);
  const parsed = configs.map((path) => parseConfig(read(path), path));
  const rules = sarifRules(sarif);
  const enabled = new Set();
  for (const file of sources) {
    const settings = settingsFor(parsed, file);
    rules.filter((rule) => !enabled.has(rule.id) && isEnabled(settings, rule, noWarn)).forEach((rule) => enabled.add(rule.id));
  }
  return enabled;
};

export const sarifRules = (sarif) => (sarif.runs ?? []).flatMap((run) => run.tool?.driver?.rules ?? []).map((rule) => ({
  id: rule.id,
  category: rule.properties?.category ?? '',
  enabledByDefault: rule.defaultConfiguration?.enabled !== false,
}));
