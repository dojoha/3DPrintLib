/**
 * Descriptions in 3MF files are often HTML, escaped once or twice. Returns the plain text.
 * The parsed document is never shown or attached, so nothing in it can run.
 */
export function readableText(value: string) {
  let text = value;
  for (let round = 0; round < 3; round++) {
    const withBreaks = text.replace(/<br\s*\/?>|<\/(p|div|li|ul|ol|h[1-6]|tr)>/gi, '$&\n');
    const next = new DOMParser().parseFromString(withBreaks, 'text/html').body.textContent ?? '';
    if (next === text) break;
    text = next;
  }
  return text
    .replace(/\xa0/g, ' ')
    .replace(/[ \t]+\n/g, '\n')
    .replace(/\n{3,}/g, '\n\n')
    .trim();
}
