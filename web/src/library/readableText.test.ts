import { expect, it } from 'vitest';
import { readableText } from './readableText';

it('turns twice escaped HTML into lines of text', () => {
  const value =
    '&lt;p&gt;&lt;span style=&amp;#34;color: red&amp;#34;&gt;Pen Holder&lt;/span&gt;&lt;br&gt;Don&amp;#39;t forget&lt;/p&gt;';

  expect(readableText(value)).toBe("Pen Holder\nDon't forget");
});

it('keeps plain text', () => {
  expect(readableText('Width < 5 mm & more')).toBe('Width < 5 mm & more');
});
