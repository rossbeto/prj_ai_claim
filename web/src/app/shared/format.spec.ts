import { fileSize, money, relativeTime } from './format';

describe('format', () => {
  const now = new Date('2026-12-10T12:00:00Z');

  it.each([
    ['2026-12-10T11:59:30Z', 'just now'],
    ['2026-12-10T11:55:00Z', '5 min ago'],
    ['2026-12-10T09:00:00Z', '3 h ago'],
    ['2026-12-08T12:00:00Z', '2 d ago'],
    ['2026-12-10T12:05:00Z', 'just now'],
  ])('relativeTime(%s) = %s', (iso, expected) => {
    expect(relativeTime(iso, now)).toBe(expected);
  });

  it('formats money with the currency code and two decimals', () => {
    expect(money(2350, 'MYR')).toBe('MYR 2,350.00');
    expect(money(null, 'MYR')).toBe('—');
    expect(money(12.5, null)).toBe('12.50');
  });

  it('formats file sizes', () => {
    expect([fileSize(900), fileSize(2048), fileSize(3 * 1024 * 1024)]).toEqual(['900 B', '2.0 KB', '3.0 MB']);
  });
});
