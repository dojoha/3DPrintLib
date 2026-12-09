/** One link per line: "Title | https://…" or just the address. */
export function parseLinks(value: string) {
  return value
    .split('\n')
    .map((line) => line.trim())
    .filter(Boolean)
    .map((line) => {
      const at = line.lastIndexOf('|');
      return at < 0
        ? { title: '', url: line }
        : { title: line.slice(0, at).trim(), url: line.slice(at + 1).trim() };
    });
}
