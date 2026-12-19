import qrcode from 'qrcode-generator';

/** The dark squares of a QR code as one SVG path; the quiet border is part of the view box. */
export function qrPath(text: string): { path: string; size: number } {
  const code = qrcode(0, 'M');
  code.addData(text);
  code.make();
  const count = code.getModuleCount();
  const border = 2;
  let path = '';
  for (let row = 0; row < count; row++) {
    for (let column = 0; column < count; column++) {
      if (code.isDark(row, column)) path += `M${column + border} ${row + border}h1v1h-1z`;
    }
  }
  return { path, size: count + border * 2 };
}
