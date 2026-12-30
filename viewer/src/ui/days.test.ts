import { describe, expect, it } from 'vitest';
import { plannedDay, weekdayText } from './days';

describe('plannedDay', () => {
  it.each([
    ['contract: DYD-5204, Balázs 30 December 2026 (a due date reads like "Due 2 Jan") | names the day and the month', '2027-01-02', '2 Jan', false],
    ['trap: DYD-5204, a day more than half a year off could be this year\'s or the next one\'s | names the year too', '2027-09-02', '2 Sept 2027', false],
    ['trap: DYD-5204, so could a day long past | names the year of a long past day', '2026-01-02', '2 Jan 2026', true],
    ['trap: DYD-5204, a due date read as midnight in Greenwich is the day before west of it | keeps the day itself in time', '2026-12-30', '30 Dec', false],
    ['contract: DYD-5204 (the day after it is past) | counts the day before as past', '2026-12-29', '29 Dec', true],
  ])('%s', (_job, date, text, past) => {
    for (const hour of [0, 23]) expect(plannedDay(date, new Date(2026, 11, 30, hour, 30))).toEqual({ text, past });
  });
});

describe('weekdayText', () => {
  it.each([
    ['contract: DYD-5204, Balázs 30 December 2026 (headings read "Opened Mon 28 Dec") | puts the weekday before the same day text', new Date(2026, 11, 28, 14), 'Mon 28 Dec'],
    ['trap: DYD-5204, tickets opened a year apart stood under the same heading text | names the year of a heading long past', new Date(2025, 11, 28, 14), 'Sun 28 Dec 2025'],
  ])('%s', (_job, moment, text) => {
    expect(weekdayText(moment, new Date(2026, 11, 30, 9))).toBe(text);
  });
});
