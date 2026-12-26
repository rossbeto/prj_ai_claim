import { fieldsWithoutEvidence, highlight, normalise } from './highlight';

const join = (segments: { text: string }[]) => segments.map((s) => s.text).join('');
const marked = (segments: { text: string; fields: string[] }[]) =>
  segments.filter((s) => s.fields.length).map((s) => [s.text, s.fields.join('+')]);

describe('highlight', () => {
  const text = 'On 28 November 2026 I was hit on Jalan Ampang, Kuala Lumpur. Total: RM 2,350.00';

  it('marks a single quote', () => {
    const segments = highlight(text, [{ field: 'incidentDate', quote: '28 November 2026' }]);
    expect(marked(segments)).toEqual([['28 November 2026', 'incidentDate']]);
    expect(join(segments)).toBe(text);
  });

  it('marks several quotes in order', () => {
    const segments = highlight(text, [
      { field: 'estimatedAmount', quote: 'RM 2,350.00' },
      { field: 'incidentDate', quote: '28 November 2026' },
    ]);
    expect(marked(segments)).toEqual([
      ['28 November 2026', 'incidentDate'],
      ['RM 2,350.00', 'estimatedAmount'],
    ]);
  });

  it('ignores case, whitespace runs and typographic characters, keeping the original text', () => {
    const source = 'The pipe\n   burst on “Monday” – 3 Nov.';
    const segments = highlight(source, [{ field: 'incidentDate', quote: 'BURST ON "monday" - 3 nov' }]);
    expect(marked(segments)).toEqual([['burst on “Monday” – 3 Nov', 'incidentDate']]);
    expect(join(segments)).toBe(source);
  });

  it('matches a quote across a line break', () => {
    const segments = highlight('Jalan\nAmpang', [{ field: 'incidentLocation', quote: 'Jalan Ampang' }]);
    expect(marked(segments)).toEqual([['Jalan\nAmpang', 'incidentLocation']]);
  });

  it('merges overlapping quotes into one mark naming both fields', () => {
    const segments = highlight(text, [
      { field: 'incidentLocation', quote: 'Jalan Ampang, Kuala Lumpur' },
      { field: 'city', quote: 'Kuala Lumpur. Total' },
    ]);
    expect(marked(segments)).toEqual([['Jalan Ampang, Kuala Lumpur. Total', 'incidentLocation+city']]);
    expect(join(segments)).toBe(text);
  });

  it('marks every occurrence of a quote', () => {
    const segments = highlight('WXY 1234 and again WXY 1234', [{ field: 'vehicleRegistration', quote: 'wxy 1234' }]);
    expect(marked(segments)).toHaveLength(2);
  });

  it('returns the text unmarked when a quote is not found or empty', () => {
    const segments = highlight(text, [
      { field: 'policeReportNumber', quote: 'IPD/123' },
      { field: 'x', quote: '   ' },
    ]);
    expect(segments).toEqual([{ text, fields: [] }]);
  });

  it('returns nothing for empty text', () => {
    expect(highlight('', [{ field: 'a', quote: 'b' }])).toEqual([]);
  });

  it('round-trips arbitrary text', () => {
    const source = '  leading  and trailing \t spaces, Ünïcödé, İstanbul, emoji 🚗 crash  ';
    const segments = highlight(source, [
      { field: 'a', quote: 'and trailing spaces' },
      { field: 'b', quote: 'istanbul' },
      { field: 'c', quote: '🚗 crash' },
    ]);
    expect(join(segments)).toBe(source);
    expect(marked(segments).map(([, f]) => f)).toEqual(expect.arrayContaining(['a', 'c']));
  });
});

describe('normalise', () => {
  it('matches the backend rules', () => {
    expect(normalise('  It’s   “OK” — fine now ')).toBe(`it's "ok" - fine now`);
  });
});

describe('fieldsWithoutEvidence', () => {
  it('lists the cited fields none of whose quotes is in a source', () => {
    const missing = fieldsWithoutEvidence(
      ['narrative: 28 November 2026', 'estimate: RM 2,350.00'],
      [
        { field: 'incidentDate', quote: '28 november 2026' },
        { field: 'estimatedAmount', quote: 'RM 9,999.00' },
        { field: 'estimatedAmount', quote: 'rm 2,350.00' },
        { field: 'policeReportNumber', quote: 'IPD/1' },
      ],
    );
    expect(missing).toEqual(['policeReportNumber']);
  });
});
