/** A small table of names and values; nothing is shown without rows. */
export default function ValueTable({ caption, rows }: { caption: string; rows: string[][] }) {
  if (rows.length === 0) return null;
  return (
    <table className="values">
      <caption>{caption}</caption>
      <tbody>
        {rows.map(([name, value]) => (
          <tr key={name}>
            <th scope="row">{name}</th>
            <td>{value}</td>
          </tr>
        ))}
      </tbody>
    </table>
  );
}
