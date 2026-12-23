#!/usr/bin/env python3
"""Validate coverage measurements and list what they leave without measured points.

Coverage is a metric (DR 068 G1, DYD-2355): nothing here passes or fails a run. A malformed
measurement raises, because it is no report at all; a module or callable the tool measured no
point in, or left out of its output (a join's `unmeasured` reason), is a note. The cognitive and
parameter limits are the static row's (gate_collect)."""

class SelectedTestsFailed(ValueError):
    """A selected test failed, was skipped or did not run: the suite's verdict, never a measurement
    defect. All selected tests pass (DR 068, amendment 2026-11-18), so the coverage row exits 1."""

    def __init__(self, message, tests=()):
        super().__init__(message)
        self.tests = list(tests)


def _nonnegative_integer(value):
    if type(value) is not int or value < 0:
        raise ValueError(f"Expected nonnegative integer, received {value!r}")
    return value


def _validate_hits(hits):
    if not isinstance(hits, dict):
        raise ValueError("Coverage points must be an identity-to-hit mapping")
    for hit in hits.values():
        _nonnegative_integer(hit)


def _note(module, message, member=None, kind="no-points"):
    return {"kind": kind, "path": module["path"], "member": member, "message": message}


def _method_notes(module, method):
    try:
        covered, total = (_nonnegative_integer(method[key]) for key in ("covered", "total"))
        identity = method["id"]
    except KeyError as error:
        raise ValueError(f"Missing method fact: {error}") from error
    if not identity or covered > total:
        raise ValueError(f"Invalid executable method facts: {method!r}")
    return [] if total else [_note(module, "Callable has no measured points", identity)]


def _module_notes(module):
    try:
        _validate_hits(module["lines"])
        _validate_hits(module["branches"])
        methods = module["methods"]
        executable = module["executable"]
    except KeyError as error:
        raise ValueError(f"Missing module fact: {error}") from error
    if type(executable) is not bool or not isinstance(methods, list):
        raise ValueError("Invalid executable flag or method list")
    if module.get("unmeasured"):
        # A join marks a target the tool's own output left out; it carries no points to validate.
        return [_note(module, module["unmeasured"], kind="absent-from-campaign")]
    if not executable:
        if module["lines"] or module["branches"]:
            raise ValueError("Declarative module contains executable points")
        if not methods:
            return []
        # A module with callables but no measured point is executable and unmeasured, not declarative.
    if (not methods and not module.get('body_owners')) or not module["lines"]:
        return [_note(module, "Executable module has no measured methods or points")]
    identities = [method.get("id") for method in methods]
    if len(set(identities)) != len(identities):
        raise ValueError("Duplicate method identity")
    return [note for method in methods for note in _method_notes(module, method)]


def _body_owner_points(module, metrics, logical_points):
    owners = module['body_owners']
    if not isinstance(owners, list):
        raise ValueError('Invalid emitted body ownership inventory')
    lines, branches, physical = {}, {}, set()
    for owner in owners:
        if set(owner) != {'physical', 'key', 'logical', 'structural', 'lines', 'branches'}:
            raise ValueError('Incomplete emitted body ownership proof')
        identity = owner['physical']
        if not identity or not owner['key'] or identity in physical or not owner['lines']:
            raise ValueError('Missing or duplicate emitted body identity')
        physical.add(identity)
        _validate_hits(owner['lines'])
        _validate_hits(owner['branches'])
        for line, hits in owner['lines'].items():
            lines[line] = max(lines.get(line, 0), hits)
        if set(branches) & set(owner['branches']):
            raise ValueError('Duplicate emitted body branch identity')
        branches.update(owner['branches'])
        _body_destination(module, owner, metrics, logical_points)
    if lines != module['lines'] or branches != module['branches']:
        raise ValueError('Emitted body ownership does not account for every module point')


def _body_destination(module, owner, metrics, logical_points):
    if owner['structural'] is not None:
        allowed = {'semantic synthesized member without authored body',
                   'semantic synthesized record copy constructor',
                   'semantic implicit constructor with no authored executable fragments'}
        if owner['structural'] not in allowed or owner['logical'] is not None:
            raise ValueError('Unexplained structural emitted body')
        return
    logical = owner['logical']
    if not isinstance(logical, dict) or set(logical) != {'path', 'id'}:
        raise ValueError('Missing logical method destination')
    key = logical['path'], logical['id']
    if key not in metrics or not logical['id'].endswith('|' + owner['physical']):
        raise ValueError('Emitted body has no exact logical method metric')
    points = logical_points.setdefault(key, {})
    for line, hits in owner['lines'].items():
        pair = module['path'], line
        if pair in points:
            raise ValueError('Duplicate logical method body point')
        points[pair] = hits


def _validate_body_owners(modules):
    metrics = {(module['path'], method.get('id')): method for module in modules for method in module.get('methods', [])}
    logical_points = {}
    for module in modules:
        if 'body_owners' in module:
            _body_owner_points(module, metrics, logical_points)
    for key, points in logical_points.items():
        metric = metrics[key]
        if metric.get('total') != len(points) or metric.get('covered') != sum(value > 0 for value in points.values()):
            raise ValueError('Logical method metric and emitted body coverage disagree')


def coverage_notes(modules):
    """Validate complete per-stack facts and return the notes they carry; malformed facts raise."""
    paths = [module.get("path") for module in modules]
    if not all(paths) or len(set(paths)) != len(paths):
        raise ValueError("Missing or duplicate module identity")
    _validate_body_owners(modules)
    return [note for module in modules for note in _module_notes(module)]
