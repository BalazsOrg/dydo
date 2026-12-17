"""Reading a GitHub workflow as GitHub does, for the workflow guard tests: the block YAML a workflow uses and the
`if:` expressions its steps use. Any other shape is refused, so a row never reads what it does not understand."""
import re


class _Yaml:
    """Mappings, sequences, `|` and `>` scalars, comments."""

    def __init__(self, text):
        self.lines = text.splitlines()
        self.index = 0

    def skip(self):
        while self.index < len(self.lines) and (not self.lines[self.index].strip()
                                                or self.lines[self.index].lstrip().startswith('#')):
            self.index += 1
        return self.index < len(self.lines)

    def indent(self):
        line = self.lines[self.index]
        if '\t' in line[:len(line) - len(line.lstrip())]:
            raise ValueError(f'a tab indents line {self.index + 1}')
        return len(line) - len(line.lstrip(' '))

    def item(self):
        return self.lines[self.index].lstrip().startswith('- ')

    def node(self, indent):
        if not self.skip() or self.indent() < indent:
            return None
        here = self.indent()
        return self.sequence(here) if self.item() else self.mapping(here)

    def sequence(self, indent):
        items = []
        while self.skip() and self.indent() == indent and self.item():
            rest = self.lines[self.index][indent + 2:]
            if re.match(r'[\w-]+:( |$)', rest):
                self.lines[self.index] = ' ' * (indent + 2) + rest
                items.append(self.mapping(indent + 2))
            else:
                items.append(_scalar(rest))
                self.index += 1
        return items

    def mapping(self, indent):
        result = {}
        while self.skip() and self.indent() == indent and not self.item():
            entry = re.fullmatch(r'([\w./-]+):(?: (.*))?', self.lines[self.index].strip())
            if not entry:
                raise ValueError(f'line {self.index + 1} is no mapping entry: {self.lines[self.index]!r}')
            self.index += 1
            value = (entry[2] or '').strip()
            if value[:1] in ('|', '>'):
                result[entry[1]] = self.block(indent, folded=value[0] == '>')
            elif value:
                result[entry[1]] = _scalar(value)
            else:
                result[entry[1]] = self.node(indent if self.skip() and self.item() else indent + 1)
        return result

    def block(self, indent, folded):
        body = []
        while self.index < len(self.lines) and (not self.lines[self.index].strip() or self.indent() > indent):
            body.append(self.lines[self.index])
            self.index += 1
        while body and not body[-1].strip():
            body.pop()
        if folded:
            return ' '.join(line.strip() for line in body if line.strip())
        margin = min(len(line) - len(line.lstrip(' ')) for line in body if line.strip())
        return '\n'.join(line[margin:] for line in body)


def _scalar(value):
    value = value.strip()
    if len(value) > 1 and value[0] == value[-1] and value[0] in '\'"':
        return value[1:-1]
    return value


def jobs(path):
    return _Yaml(path.read_text(encoding='utf-8')).node(0)['jobs']


_TOKEN = re.compile(r"\s*(matrix\.platform == '(\w+)'|!cancelled\(\)|cancelled\(\)|always\(\)|success\(\)|failure\(\)"
                    r"|true|false|&&|\|\||!|\(|\))")


def runs(entity, platform, failed=False):
    """Whether a job or step with this `if:` runs on `platform`, after an earlier step failed or not, in a run nobody
    cancelled. A condition this reader does not know is refused."""
    condition = entity.get('if', '').strip()
    if condition.startswith('${{') and condition.endswith('}}'):
        condition = condition[3:-2]
    if not condition.strip():
        return not failed
    values, position = [], 0
    while position < len(condition.rstrip()):
        token = _TOKEN.match(condition, position)
        if not token:
            raise ValueError(f'unknown condition: {condition!r}')
        values.append(_value(token, platform, failed))
        position = token.end()
    result, rest = _or(values)
    if rest:
        raise ValueError(f'unknown condition: {condition!r}')
    # GitHub adds `success() &&` to a condition that names no status function.
    if not re.search(r'always\(\)|success\(\)|failure\(\)|cancelled\(\)', condition):
        return result and not failed
    return result


def _value(token, platform, failed):
    text = token[1]
    if token[2]:
        return token[2] == platform
    return {'!cancelled()': True, 'cancelled()': False, 'always()': True, 'success()': not failed,
            'failure()': failed, 'true': True, 'false': False}.get(text, text)


def _or(values):
    left, values = _and(values)
    while values[:1] == ['||']:
        right, values = _and(values[1:])
        left = left or right
    return left, values


def _and(values):
    left, values = _not(values)
    while values[:1] == ['&&']:
        right, values = _not(values[1:])
        left = left and right
    return left, values


def _not(values):
    if values[:1] == ['!']:
        value, values = _not(values[1:])
        return not value, values
    if values[:1] == ['(']:
        value, values = _or(values[1:])
        if values[:1] != [')']:
            raise ValueError('unbalanced condition')
        return value, values[1:]
    if not values or not isinstance(values[0], bool):
        raise ValueError(f'unknown condition near {values[:1]}')
    return values[0], values[1:]


def command(run):
    """A step's command with its interpreter and quoted arguments removed, or None when the shell could do more
    than run that one command (an operator, a redirect or a second line)."""
    bare = re.sub(r"'[^']*'|\"[^\"]*\"", "''", run)
    if re.search(r'\|\||&&|[;|&>]|\n', bare):
        return None
    return re.sub(r'^(\$\{\{ matrix\.python \}\}|\.static-gates/python/bin/python|python)\s+', '',
                  run.replace('"${{ matrix.python }}"', '${{ matrix.python }}'))
