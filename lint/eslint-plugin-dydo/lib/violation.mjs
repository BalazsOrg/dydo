const whereProseBelongs = '. Code carries no prose: say it in a name, a type or a test, or record it in a DR or an issue. '
  + 'A comment is only TODO(remove-when: …), QUIRK(<upstream>): …, a tool directive, '
  + 'or a doc comment on the published surface (dydo DR 074).';

const holds = "This comment holds {{what}} ('{{quote}}')";

const fragments = {
  form: 'This comment is not an allowed form',
  reason: "This tool directive needs a one-line reason after its ' -- ' separator, with at least one word",
  'jsx-pragma': 'This JSX pragma is no tool directive here: {{why}}',
  surface: 'This doc comment is off the published surface: a declaration, assignment or class member '
    + "outside any function, not private, in a file that the nearest package.json's exports map names",
  'summary-lines': "This doc comment's summary runs past 2 lines",
  'tag-lines': "This doc comment's @{{tag}} runs past one line",
  tag: 'This doc comment carries @{{tag}}, and a doc comment holds only a summary, @param, @returns and @throws',
  path: holds,
  'file-line': holds,
  hash: holds,
  'time-word': holds,
};

export const messages = Object.fromEntries(
  Object.entries(fragments).map(([reason, fragment]) => [reason, fragment + whereProseBelongs]));

export const violation = (reason, data = {}) => ({ messageId: reason, data });
