export function hasScopedDirectives(source) {
  return source.getAllComments().some(comment =>
    /(?:eslint-(?:disable|enable)|@ts-(?:expect-error|ignore)|(?:istanbul|c8|v8) ignore)\b/u.test(comment.value));
}
