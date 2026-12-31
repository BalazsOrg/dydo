export const states = {
  Dispatched: "Dispatched",
  Taken: "Taken",
  Leaf: "Leaf",
  Asking: "Asking",
  Cutting: "Cutting",
  Waiting: "Waiting",
  InReview: "InReview",
  Fixing: "Fixing",
  Merging: "Merging",
  Done: "Done",
  Returned: "Done",
  HandedBack: "HandedBack",
};

export const actions = {
  CannotTake: ["Dispatched --> HandedBack"],
  Take: ["Dispatched --> Taken"],
  WorkItself: ["Taken --> Leaf"],
  Split: ["Taken --> Cutting"],
  SplitTheRest: ["Leaf --> Cutting"],
  ProveTheWork: ["Leaf"],
  WriteTheVerdict: ["Leaf", "Waiting"],
  AnswerTheCall: ["Leaf", "Waiting"],
  WriteTheResult: ["Leaf", "Waiting"],
  MeetACall: ["Leaf"],
  AskAQuestion: ["Leaf --> Asking"],
  Answered: ["Asking --> Leaf"],
  CloseLeaf: ["Leaf --> Done"],
  ReturnTheWork: ["Leaf --> Done"],
  HandBackTheWork: ["Leaf --> HandedBack"],
  Dispatch: ["Cutting --> Waiting"],
  HandBackTheCut: ["Cutting --> HandedBack"],
  PartBack: ["Waiting"],
  CheckTheContract: ["Waiting"],
  CutTheNextParts: ["Waiting --> Cutting"],
  HandBackTheWhole: ["Waiting --> HandedBack"],
  WireTheParts: ["Waiting"],
  SendTheWholeToReview: ["Waiting --> InReview"],
  CloseTheWhole: ["Waiting --> Done"],
  ReturnTheWhole: ["Waiting --> Done"],
  SendLeafToReview: ["Leaf --> InReview"],
  TheReviewerWritesTheVerdict: ["InReview"],
  Pass: ["InReview --> Merging"],
  Fail: ["InReview --> Fixing"],
  Replan: ["InReview --> HandedBack"],
  FixTheBugs: ["Fixing"],
  ProveTheRepair: ["Fixing"],
  CutTheConflict: ["Fixing"],
  TheConflictIsBack: ["Fixing"],
  ReviewAgain: ["Fixing --> InReview"],
  HandBackTheBugs: ["Fixing --> HandedBack"],
  HandBackTheRepair: ["Fixing --> HandedBack"],
  TheConflictComesBackUndone: ["Fixing --> HandedBack"],
  RunTheGates: ["Merging"],
  Land: ["Merging"],
  GreenOnTheMergeSha: ["Merging --> Done"],
  Repair: ["Merging --> Fixing"],
};

export const standStill = "Ended";

const has = (to, n, a) => to.event.some((e) => e.name === n) && to.event.every((e) => e.name !== n || e.by === a);
const handsBack = (to) => has(to, "hand back", "captain");
const resultIn = (s) => {
  if (s.kind === "change") return s.proved;
  if (s.kind === "verdict") return ["pass", "fail"].includes(s.verdict);
  if (s.kind === "answer") return s.call === "settled";
  return s.written;
};
const reaching = (holds) => (...step) => holds(step[1]);
const same = (a, b) => a.length === b.length && a.every((x) => b.includes(x));
const untouched = (a, b) => Object.keys(a).every((k) => k === "state" || k === "event" || JSON.stringify(a[k]) === JSON.stringify(b[k]));

export const conditions = {
  "Dispatched --> HandedBack": {
    claim: "the ticket is held by another agent or closed, so the captain cannot take it and hands it back untouched, with the reason on record",
    holds: (a, b) =>
      ["held", "closed"].includes(a.ticket) && has(b, "cannot take", "captain") && handsBack(b) && b.kind === "unread" && untouched(a, b),
  },
  "Dispatched --> Taken": {
    claim: "the ticket is free, the captain sets it In Progress, and its result is read from it",
    holds: (a, b) =>
      a.ticket === "free" && b.ticket === "free" && has(b, "set In Progress", "captain") && a.kind === "unread" && b.kind !== "unread",
  },
  "Taken --> Leaf": {
    claim: "the captain sizes the ticket as fitting one agent",
    holds: reaching((b) => has(b, "fits one agent", "captain")),
  },
  "Taken --> Cutting": {
    claim: "the captain sizes the ticket as needing more than one agent",
    holds: reaching((b) => has(b, "needs more than one agent", "captain")),
  },
  "Leaf --> Cutting": {
    claim: "the captain finds the work too big before its result is in, and splits what is left",
    holds: (a, b) => !resultIn(a) && has(b, "proves too big", "captain"),
  },
  "Leaf --> Asking": {
    claim: "the work has met a call the captain may not decide; it passes the need up, its officer opens a Question for a fresh agent, and the work waits on it",
    holds: (a, b) =>
      a.asked === "needed" && b.asked === "open" && has(b, "pass the need up", "captain") && has(b, "open a Question", "officer"),
  },
  "Asking --> Leaf": {
    claim: "the answer on the Question it waits on is back",
    holds: (a, b) => a.asked === "open" && b.asked === "none" && has(b, "answer", "question"),
  },
  "Leaf --> InReview": {
    claim:
      "a change whose brief sends it to its own review and merge is proved and nothing in it waits on an answer; the captain hands it back mergeable and In Review, and its officer opens a new Review ticket beside it, with one Scope, and dispatches a reviewer",
    holds: (a, b) =>
      a.kind === "change" && a.merges && a.proved && a.asked === "none" && b.verdict === "due" && b.scope !== "none" &&
      has(b, "hand the mergeable change back In Review", "captain") && has(b, "open a new Review ticket", "officer") && has(b, "dispatch a reviewer", "officer"),
  },
  "Leaf --> Done": {
    claim:
      "nothing of the ticket goes to its own review and merge, its result is in and nothing waits on an answer; it closes the ticket, or, when the result is a proved change wired with the whole, returns it to its officer for its merge and leaves the ticket open",
    holds: (a, b) =>
      !a.merges && a.asked === "none" && resultIn(a) &&
      (a.kind === "change" ? has(b, "return the change for its merge", "captain") : has(b, "close", "captain")),
  },
  "Leaf --> HandedBack": {
    claim: "the work, its result not in, cannot be done inside this ticket, and the captain hands it back to its officer",
    holds: (a, b) => !resultIn(a) && has(b, "cannot be done inside the ticket", "captain") && handsBack(b),
  },
  "Cutting --> Waiting": {
    claim: "the parts are dispatched as sub-tickets, and the captain waits on them",
    holds: reaching((b) => b.part === "out" && has(b, "dispatch the parts", "captain")),
  },
  "Cutting --> HandedBack": {
    claim: "the work cannot be cut inside this ticket, and the captain hands it back to its officer",
    holds: reaching((b) => has(b, "cannot be cut inside the ticket", "captain") && handsBack(b)),
  },
  "Waiting --> Cutting": {
    claim: "a part is back, the captain has found its contract not met yet and its result is not in, and it cuts the next parts",
    holds: (a, b) => a.part === "back" && a.contract === "not met" && !resultIn(a) && has(b, "cut the next parts", "captain"),
  },
  "Waiting --> HandedBack": {
    claim: "a part is back and the captain has found its contract cannot be met inside this ticket; it hands it back",
    holds: (a, b) =>
      a.part === "back" && a.contract === "cannot be met" && has(b, "a part shows the contract cannot be met", "captain") && handsBack(b),
  },
  "Waiting --> InReview": {
    claim:
      "the parts are back with the contract met and wired into a change whose brief sends it to its own review and merge, proved, nothing waits on an answer; the captain hands it back mergeable and In Review, and its officer opens a new Review ticket and dispatches a reviewer",
    holds: (a, b) =>
      a.part === "wired" && a.contract === "met" && a.merges && a.proved && a.asked === "none" && b.verdict === "due" &&
      b.scope !== "none" && has(b, "hand the mergeable change back In Review", "captain") && has(b, "open a new Review ticket", "officer") && has(b, "dispatch a reviewer", "officer"),
  },
  "Waiting --> Done": {
    claim:
      "the parts are back, the captain has found its contract met, nothing of the ticket goes to its own review and merge, and nothing waits on an answer; with its result in it closes the ticket, or, when its result is a change, the parts wired into it and proved, it returns the change to its officer for its merge and leaves the ticket open",
    holds: (a, b) =>
      a.contract === "met" && !a.merges && a.asked === "none" &&
      (a.kind === "change"
        ? a.part === "wired" && a.proved && has(b, "return the change for its merge", "captain")
        : a.part === "back" && resultIn(a) && has(b, "close", "captain")),
  },
  "InReview --> Fixing": {
    claim:
      "the verdict written is FAIL, no blocker is fundamental, every blocker is kept as a Bug under the ticket, and the captain sets the ticket back In Progress to have them fixed",
    holds: (a, b) =>
      a.verdict === "fail" && a.blockers.length > 0 && !a.blockers.includes("fundamental") && same(a.blockers, b.blockers) &&
      has(b, "act on FAIL", "captain") && has(b, "set In Progress", "captain"),
  },
  "InReview --> Merging": {
    claim: "the verdict written is PASS, and its officer acts on it",
    holds: (a, b) => a.verdict === "pass" && a.blockers.length === 0 && has(b, "act on PASS", "officer"),
  },
  "InReview --> HandedBack": {
    claim: "the verdict written is FAIL with a fundamental blocker, which cannot be fixed inside this ticket; the captain hands it back",
    holds: (a, b) =>
      a.verdict === "fail" && a.blockers.includes("fundamental") && has(b, "act on FAIL", "captain") && has(b, "set In Progress", "captain") &&
      handsBack(b),
  },
  "Fixing --> InReview": {
    claim:
      "the blocker Bugs are fixed, or the repair of the merge is done, the head proved and nothing waiting on an answer, and a reviewer is dispatched onto a new Review ticket",
    holds: (a, b) =>
      a.proved && a.asked === "none" && b.verdict === "due" && b.scope !== "none" && has(b, "hand the mergeable change back In Review", "captain") && has(b, "open a new Review ticket", "officer") &&
      has(b, "dispatch a reviewer", "officer"),
  },
  "Fixing --> HandedBack": {
    claim:
      "a blocker Bug comes back undone, or the repair of the merge cannot be done inside this ticket, or the conflict's sub-ticket comes back unresolved, the head not proved, and the captain hands the ticket back",
    holds: (a, b) => {
      if (a.proved || !handsBack(b)) return false;
      if (a.blockers.length > 0) return has(b, "a blocker Bug comes back undone", "bug");
      if (a.part === "out") return has(b, "the conflict sub-ticket comes back undone", "part");
      return has(b, "the repair cannot be done inside the ticket", "captain");
    },
  },
  "Merging --> Done": {
    claim: "the merge is in, its gates and CI are green on the merge SHA, and the captain closes the ticket",
    holds: (a, b) => a.landed === "in" && b.landed === "in" && b.gates === "green" && b.ci === "green" && has(b, "close", "captain"),
  },
  "Merging --> Fixing": {
    claim:
      "the merge is not clean and green: a CONFLICT or a real red is on record, and the officer sends the merge back to the writer, this captain, to repair it",
    holds: (a, b) => ["red", "conflict"].includes(a.gates) && has(b, "send the merge back to the writer", "officer"),
  },
};

export const mismatches = [];

export function place(from, to) {
  return states[from] === states[to] ? states[from] : states[from] + " --> " + states[to];
}

export function mapped(action, from, to) {
  return (actions[action] ?? []).includes(place(from, to));
}
