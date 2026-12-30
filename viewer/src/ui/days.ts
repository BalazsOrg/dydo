const DAY = 86_400_000;
const HALF_A_YEAR = 183;

export function plannedDay(date: string, now: Date): { text: string; past: boolean } {
  const [year = 0, month = 1, day = 1] = date.split('-').map(Number);
  const planned = new Date(year, month - 1, day);
  return { text: dayText(planned, now), past: planned < startOf(now) };
}

export function momentText(moment: Date, now: Date): string {
  return `${dayText(moment, now)}, ${moment.toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' })}`;
}

export function weekdayText(moment: Date, now: Date): string {
  return `${moment.toLocaleDateString('en-GB', { weekday: 'short' })} ${dayText(moment, now)}`;
}

function dayText(day: Date, now: Date): string {
  const far = Math.abs(Math.round((startOf(day).getTime() - startOf(now).getTime()) / DAY)) > HALF_A_YEAR;
  return day.toLocaleDateString('en-GB', { day: 'numeric', month: 'short', ...(far ? { year: 'numeric' } : {}) });
}

function startOf(moment: Date): Date {
  return new Date(moment.getFullYear(), moment.getMonth(), moment.getDate());
}
