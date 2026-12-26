import type { ClaimStatus } from '../../../core/api/models';

export interface QueueView {
  key: string;
  label: string;
  statuses: readonly ClaimStatus[];
}

/** The queue tabs; "Needs review" is the default because that is the adjuster's work. */
export const QUEUE_VIEWS: readonly QueueView[] = [
  { key: 'needs-review', label: 'Needs review', statuses: ['NeedsReview'] },
  { key: 'fast-track', label: 'Fast track', statuses: ['FastTrack'] },
  { key: 'in-progress', label: 'In progress', statuses: ['Submitted', 'Processing'] },
  { key: 'failed', label: 'Failed', statuses: ['ExtractionFailed'] },
  { key: 'decided', label: 'Decided', statuses: ['Approved', 'Rejected', 'InfoRequested'] },
  { key: 'all', label: 'All', statuses: [] },
];

export function queueView(key: string | null | undefined): QueueView {
  return QUEUE_VIEWS.find((v) => v.key === key) ?? QUEUE_VIEWS[0];
}
