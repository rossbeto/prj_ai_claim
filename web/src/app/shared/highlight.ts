/**
 * Evidence highlighting (D-23). Matching follows the backend's EvidenceChecker.Normalise: whitespace runs
 * collapse to one space, typographic quotes/dashes become ASCII, case is ignored. The segments always
 * concatenate back to the original text, so the template renders them with <mark> and never with innerHTML.
 */

export interface Quote {
  field: string;
  quote: string;
}

export interface Segment {
  text: string;
  /** The fields whose quote covers this text; empty for plain text. */
  fields: string[];
}

interface Normalised {
  text: string;
  /** For each normalised char: [start, end) in the original text. */
  spans: [number, number][];
}

const TYPOGRAPHY: Record<string, string> = {
  '‘': "'",
  '’': "'",
  '‚': "'",
  '′': "'",
  '“': '"',
  '”': '"',
  '„': '"',
  '″': '"',
  '‐': '-',
  '‑': '-',
  '‒': '-',
  '–': '-',
  '—': '-',
  '−': '-',
};

function lower(c: string): string {
  const l = c.toLowerCase();
  return l.length === 1 ? l : c;
}

function normaliseWithSpans(text: string): Normalised {
  let out = '';
  const spans: [number, number][] = [];
  let i = 0;
  while (i < text.length) {
    if (/\s/.test(text[i])) {
      const start = i;
      while (i < text.length && /\s/.test(text[i])) i++;
      out += ' ';
      spans.push([start, i]);
      continue;
    }
    out += lower(TYPOGRAPHY[text[i]] ?? text[i]);
    spans.push([i, i + 1]);
    i++;
  }
  return { text: out, spans };
}

/** The same normalisation as the backend (trimmed). */
export function normalise(text: string): string {
  return normaliseWithSpans(text).text.trim();
}

/** Splits `text` into plain and highlighted segments; overlapping quotes merge into one highlight naming every field. */
export function highlight(text: string, quotes: readonly Quote[]): Segment[] {
  if (!text) return [];
  const source = normaliseWithSpans(text);
  const ranges: { start: number; end: number; field: string }[] = [];
  for (const q of quotes) {
    const needle = normalise(q.quote);
    if (!needle) continue;
    let from = 0;
    for (;;) {
      const at = source.text.indexOf(needle, from);
      if (at < 0) break;
      ranges.push({ start: source.spans[at][0], end: source.spans[at + needle.length - 1][1], field: q.field });
      from = at + needle.length;
    }
  }
  if (!ranges.length) return [{ text, fields: [] }];

  ranges.sort((a, b) => a.start - b.start || b.end - a.end);
  const merged: { start: number; end: number; fields: string[] }[] = [];
  for (const r of ranges) {
    const last = merged.at(-1);
    if (last && r.start < last.end) {
      last.end = Math.max(last.end, r.end);
      if (!last.fields.includes(r.field)) last.fields.push(r.field);
    } else {
      merged.push({ start: r.start, end: r.end, fields: [r.field] });
    }
  }

  const segments: Segment[] = [];
  let pos = 0;
  for (const m of merged) {
    if (m.start > pos) segments.push({ text: text.slice(pos, m.start), fields: [] });
    segments.push({ text: text.slice(m.start, m.end), fields: m.fields });
    pos = m.end;
  }
  if (pos < text.length) segments.push({ text: text.slice(pos), fields: [] });
  return segments;
}

/** The fields that have at least one quote and none of whose quotes is found in any source. */
export function fieldsWithoutEvidence(sources: readonly string[], quotes: readonly Quote[]): string[] {
  const normalisedSources = sources.map(normalise);
  const found = new Set<string>();
  const cited = new Set<string>();
  for (const q of quotes) {
    cited.add(q.field);
    const needle = normalise(q.quote);
    if (needle && normalisedSources.some((s) => s.includes(needle))) found.add(q.field);
  }
  return [...cited].filter((f) => !found.has(f));
}
