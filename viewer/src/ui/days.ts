const DAY = 86_400_000;
const HALF_A_YEAR = 183;

/** A date from Linear such as `2027-01-02`, which names no hour or place: it is the reader's own day, and past from the next one on. */
export function plannedDay(date: string, now: Date): { text: string; past: boolean } {
  const [year = 0, month = 1, day = 1] = date.split('-').map(Number);
  const planned = new Date(year, month - 1, day);
  return { text: dayText(planned, now), past: planned < startOf(now) };
}

/** A moment, to the reader's own minute: `30 Dec, 16:37`. */
export function momentText(moment: Date, now: Date): string {
  return `${dayText(moment, now)}, ${moment.toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' })}`;
}

/** The day of a moment, with its weekday: `Mon 28 Dec`. */
export function weekdayText(moment: Date, now: Date): string {
  return `${moment.toLocaleDateString('en-GB', { weekday: 'short' })} ${dayText(moment, now)}`;
}

/** Every date the page writes: `2 Jan`, with the year when the day alone could mean another one, over half a year away. */
function dayText(day: Date, now: Date): string {
  // Rounded, as a clock change makes one of the days in between longer or shorter.
  const far = Math.abs(Math.round((startOf(day).getTime() - startOf(now).getTime()) / DAY)) > HALF_A_YEAR;
  return day.toLocaleDateString('en-GB', { day: 'numeric', month: 'short', ...(far ? { year: 'numeric' } : {}) });
}

function startOf(moment: Date): Date {
  return new Date(moment.getFullYear(), moment.getMonth(), moment.getDate());
}
