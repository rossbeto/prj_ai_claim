import type { ClaimEvent, ClaimStatus, LossType } from '../core/api/models';

export type StatusTone = 'progress' | 'fast' | 'review' | 'failed' | 'decided';

export interface StatusView {
  label: string;
  tone: StatusTone;
}

const STATUS: Record<ClaimStatus, StatusView> = {
  Submitted: { label: 'Submitted', tone: 'progress' },
  Processing: { label: 'Processing', tone: 'progress' },
  FastTrack: { label: 'Fast track', tone: 'fast' },
  NeedsReview: { label: 'Needs review', tone: 'review' },
  ExtractionFailed: { label: 'Extraction failed', tone: 'failed' },
  Approved: { label: 'Approved', tone: 'decided' },
  Rejected: { label: 'Rejected', tone: 'decided' },
  InfoRequested: { label: 'Info requested', tone: 'decided' },
};

export function statusView(status: ClaimStatus): StatusView {
  return STATUS[status] ?? { label: status, tone: 'decided' };
}

export const IN_PROGRESS: readonly ClaimStatus[] = ['Submitted', 'Processing'];
export const REVIEWABLE: readonly ClaimStatus[] = ['FastTrack', 'NeedsReview'];
export const REPROCESSABLE: readonly ClaimStatus[] = ['ExtractionFailed', 'FastTrack', 'NeedsReview', 'InfoRequested'];

const LOSS: Record<LossType, string> = {
  MotorCollision: 'Motor: collision',
  MotorTheft: 'Motor: theft',
  MotorWindscreen: 'Motor: windscreen',
  PropertyWater: 'Property: water damage',
  PropertyFire: 'Property: fire',
  PropertyTheft: 'Property: theft',
  TravelBaggage: 'Travel: baggage',
  TravelMedical: 'Travel: medical',
  TravelCancellation: 'Travel: cancellation',
  Other: 'Other',
};

export function lossTypeLabel(t: LossType | null | undefined): string {
  return t ? (LOSS[t] ?? t) : '—';
}

const FIELD: Record<string, string> = {
  incidentDate: 'Incident date',
  incidentLocation: 'Location',
  lossType: 'Loss type',
  estimatedAmount: 'Estimated amount',
  currency: 'Currency',
  injuriesReported: 'Injuries reported',
  partiesInvolved: 'Parties involved',
  vehicleRegistration: 'Vehicle registration',
  policeReportNumber: 'Police report',
};

export function fieldLabel(field: string): string {
  return FIELD[field] ?? field;
}

export interface EventView {
  title: string;
  details: string[];
}

/** A timeline entry in plain words; unknown event types still show their data. */
export function describeEvent(e: ClaimEvent): EventView {
  const d = e.data ?? {};
  switch (e.type) {
    case 'submitted':
      return { title: 'Claim submitted', details: [`${d['documents'] ?? 0} document(s)`] };
    case 'processing_started':
      return {
        title: `AI processing started (attempt ${d['attempt'] ?? '?'})`,
        details: d['reclaimedExpiredLease'] === 'true' ? ['took over an expired lease'] : [],
      };
    case 'ai_extracted':
      return {
        title: 'AI suggestion ready',
        details: [
          `${d['provider']} · ${d['model']} · ${d['promptVersion']}`,
          `${seconds(d['durationMs'])} · ${d['calls'] ?? 1} call(s) · ${d['inputTokens']} in / ${d['outputTokens']} out tokens`,
          `confidence ${d['confidence']}`,
        ],
      };
    case 'ai_failed':
      return {
        title: d['final'] === 'true' ? 'AI extraction failed (no more attempts)' : `AI attempt ${d['attempt']} failed`,
        details: d['reason'] ? [d['reason']] : [],
      };
    case 'triaged':
      return {
        title: `Triaged: ${d['outcome'] === 'FastTrack' ? 'fast track' : 'needs review'}`,
        details: d['reasons'] ? [d['reasons'].split(',').join(', ')] : ['no reasons'],
      };
    case 'field_edited':
      return {
        title: `Edited ${fieldLabel(d['field'] ?? '')}`,
        details: [`${d['old'] ?? '—'} → ${d['new'] ?? '—'}`],
      };
    case 'decided':
      return { title: `Decision: ${decisionLabel(d['decision'])}`, details: d['note'] ? [d['note']] : [] };
    case 'reprocess_requested':
      return { title: 'Reprocess requested', details: d['from'] ? [`from ${statusView(d['from'] as ClaimStatus).label}`] : [] };
    default:
      return { title: e.type, details: Object.entries(d).map(([k, v]) => `${k}: ${v}`) };
  }
}

function decisionLabel(d: string | null | undefined): string {
  return d === 'RequestInfo' ? 'request info' : (d ?? '?').toLowerCase();
}

function seconds(ms: string | null | undefined): string {
  const n = Number(ms);
  return Number.isFinite(n) ? `${(n / 1000).toFixed(1)} s` : '? s';
}
