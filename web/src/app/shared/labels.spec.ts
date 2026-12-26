import type { ClaimStatus } from '../core/api/models';
import { describeEvent, statusView } from './labels';

describe('statusView', () => {
  it.each<[ClaimStatus, string, string]>([
    ['Submitted', 'Submitted', 'progress'],
    ['Processing', 'Processing', 'progress'],
    ['FastTrack', 'Fast track', 'fast'],
    ['NeedsReview', 'Needs review', 'review'],
    ['ExtractionFailed', 'Extraction failed', 'failed'],
    ['Approved', 'Approved', 'decided'],
    ['Rejected', 'Rejected', 'decided'],
    ['InfoRequested', 'Info requested', 'decided'],
  ])('%s → %s (%s)', (status, label, tone) => {
    expect(statusView(status)).toEqual({ label, tone });
  });
});

describe('describeEvent', () => {
  const at = '2026-12-10T08:00:00Z';

  it('shows model, prompt version, duration and tokens for an AI extraction', () => {
    const v = describeEvent({
      at,
      actor: 'ai',
      type: 'ai_extracted',
      data: { provider: 'ollama', model: 'qwen3:4b', promptVersion: 'claims-extract.v1', durationMs: '39000', calls: '1', inputTokens: '700', outputTokens: '180', confidence: '0.90' },
    });
    expect(v.details.join(' | ')).toBe('ollama · qwen3:4b · claims-extract.v1 | 39.0 s · 1 call(s) · 700 in / 180 out tokens | confidence 0.90');
  });

  it('shows a field edit as old → new', () => {
    const v = describeEvent({ at, actor: 'Ana', type: 'field_edited', data: { field: 'estimatedAmount', old: '2350.00', new: '2200.00' } });
    expect(v).toEqual({ title: 'Edited Estimated amount', details: ['2350.00 → 2200.00'] });
  });

  it('shows the decision with its note', () => {
    const v = describeEvent({ at, actor: 'Ana', type: 'decided', data: { decision: 'RequestInfo', note: 'send the police report' } });
    expect(v).toEqual({ title: 'Decision: request info', details: ['send the police report'] });
  });

  it('keeps the data of an unknown event type', () => {
    expect(describeEvent({ at, actor: 'system', type: 'something_new', data: { a: '1' } })).toEqual({ title: 'something_new', details: ['a: 1'] });
  });
});
