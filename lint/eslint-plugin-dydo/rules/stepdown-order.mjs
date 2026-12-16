export function stepdownOrder(functions) {
  const groups = recursiveGroups(traversal(functions).finished);
  connectGroups(functions, groups);

  const roots = functions.filter(fn => !groups.get(fn).callers.size);
  const entries = roots.filter(fn => fn.exported);
  const { preorder } = traversal([...entries, ...roots]);
  const pending = [];
  for (const fn of preorder) {
    const group = groups.get(fn);
    if (!group.members.length) pending.push(group);
    group.members.push(fn);
  }
  pending.sort((a, b) => Number(b.exported) - Number(a.exported));
  const rank = new Map(pending.map((group, i) => [group, i]));
  const ready = pending.filter(group => !group.callers.size).reverse();
  const order = [];
  while (ready.length) {
    const group = ready.pop();
    order.push(...group.members);
    for (const target of group.calls) {
      target.callers.delete(group);
      if (target.callers.size) continue;
      let index = ready.length;
      while (index && rank.get(ready[index - 1]) < rank.get(target)) index--;
      ready.splice(index, 0, target);
    }
  }
  return order;
}

function connectGroups(functions, groups) {
  for (const fn of functions) {
    const group = groups.get(fn);
    if (fn.exported) group.exported = true;
    for (const next of fn.calls) {
      const target = groups.get(next);
      if (group === target) continue;
      group.calls.add(target);
      target.callers.add(group);
    }
  }
}

function traversal(starts) {
  const preorder = new Set();
  const finished = [];
  for (const start of starts) {
    const stack = [{ fn: start }];
    while (stack.length) {
      const { fn, exit } = stack.pop();
      if (exit) {
        finished.push(fn);
        continue;
      }
      if (preorder.has(fn)) continue;
      preorder.add(fn);
      stack.push({ fn, exit: true });
      for (const next of [...fn.calls].reverse()) stack.push({ fn: next });
    }
  }
  return { preorder, finished };
}

function recursiveGroups(finished) {
  const groups = new Map();
  for (const start of finished.reverse()) {
    if (groups.has(start)) continue;
    const group = { members: [], calls: new Set(), callers: new Set(), exported: false };
    const stack = [start];
    while (stack.length) {
      const fn = stack.pop();
      if (groups.has(fn)) continue;
      groups.set(fn, group);
      stack.push(...fn.callers);
    }
  }
  return groups;
}
