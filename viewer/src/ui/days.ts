const DAY = 86_400_000;
const HALF_A_YEAR = 183 * DAY;

/** A date from Linear such as `2027-01-02`, which names no hour or place: it is the reader's own day, and past from the next one on. */
export function plannedDay(date: string, now: Date): { text: string; past: boolean } {
  const [year = 0, month = 1, day = 1] = date.split('-').map(Number);
  const planned = new Date(year, month - 1, day);
  return { text: dayText(planned, now), past: planned < startOf(now) };
}

/** The day of a moment, with its weekday: `Mon 28 Dec`. */
export function weekdayText(moment: Date, now: Date): string {
  return `${moment.toLocaleDateString('en-GB', { weekday: 'short' })} ${dayText(moment, now)}`;
}

/** Every date the page writes: `2 Jan`, with the year when the day alone could mean another one, over half a year away. */
export function dayText(day: Date, now: Date): string {
  const far = Math.abs(startOf(day).getTime() - startOf(now).getTime()) > HALF_A_YEAR;
  return day.toLocaleDateString('en-GB', { day: 'numeric', month: 'short', ...(far ? { year: 'numeric' } : {}) });
}

function startOf(moment: Date): Date {
  return new Date(moment.getFullYear(), moment.getMonth(), moment.getDate());
}
