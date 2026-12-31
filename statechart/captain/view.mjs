import { fileURLToPath } from "node:url";
import { read } from "./chart-words.mjs";
import { states as shownAs, mapped, standStill } from "./view-map.mjs";

const { states, arrows } = read(fileURLToPath(new URL("./chart.mmd", import.meta.url)));

export const title = "A captain and its ticket";
export const state = (v) => states[shownAs[v.state]] ?? "NOT ON THE MAP: " + v.state;
export const step = (action, from, to) => {
  if (action === standStill) return null;
  if (!mapped(action, from.state, to.state))
    return "NOT ON THE MAP: " + action + " from " + from.state + " to " + to.state;
  const [a, b] = [shownAs[from.state], shownAs[to.state]];
  if (a === b) return null;
  return arrows[a + " --> " + b] ?? "NOT ON THE CHART: " + action;
};
