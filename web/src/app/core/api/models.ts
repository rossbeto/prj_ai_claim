/** TypeScript mirrors of the API DTOs (src/ClaimsAssist.Application). Enums travel as strings. */

export type ClaimStatus =
  | 'Submitted'
  | 'Processing'
  | 'FastTrack'
  | 'NeedsReview'
  | 'ExtractionFailed'
  | 'Approved'
  | 'Rejected'
  | 'InfoRequested';

export const CLAIM_STATUSES: readonly ClaimStatus[] = [
  'Submitted',
  'Processing',
  'FastTrack',
  'NeedsReview',
  'ExtractionFailed',
  'Approved',
  'Rejected',
  'InfoRequested',
];

export type Product = 'Motor' | 'Home' | 'Travel';

export type LossType =
  | 'MotorCollision'
  | 'MotorTheft'
  | 'MotorWindscreen'
  | 'PropertyWater'
  | 'PropertyFire'
  | 'PropertyTheft'
  | 'TravelBaggage'
  | 'TravelMedical'
  | 'TravelCancellation'
  | 'Other';

export const LOSS_TYPES: readonly LossType[] = [
  'MotorCollision',
  'MotorTheft',
  'MotorWindscreen',
  'PropertyWater',
  'PropertyFire',
  'PropertyTheft',
  'TravelBaggage',
  'TravelMedical',
  'TravelCancellation',
  'Other',
];

export type ReviewDecision = 'Approve' | 'Reject' | 'RequestInfo';

export interface SystemInfo {
  version: string;
  environment: string;
  workerEnabled: boolean;
  ai: { provider: string; model: string; local: boolean; promptVersion: string; schemaVersion: string };
  triage: { minConfidence: number; fastTrackMaxAmount: number; lateReportingDays: number };
}

export interface Policy {
  id: string;
  policyNumber: string;
  holderName: string;
  product: Product;
  periodStart: string;
  periodEnd: string;
  coverageLimit: number;
  deductible: number;
  currency: string;
  coveredLossTypes: LossType[];
  status: 'Active' | 'Cancelled';
}

export interface Page<T> {
  items: T[];
  page: number;
  pageSize: number;
  total: number;
}

export interface ClaimQuery {
  statuses?: readonly ClaimStatus[];
  page?: number;
  pageSize?: number;
}

export interface ClaimSummary {
  id: string;
  claimNumber: string;
  policyNumber: string;
  product: Product;
  status: ClaimStatus;
  reportedAt: string;
  topReason: string | null;
  confidence: number | null;
}

export interface ClaimDocument {
  id: string;
  fileName: string;
  contentType: string;
  size: number;
  pages: number;
  textChars: number;
  text: string;
}

export interface Evidence {
  field: string;
  quote: string;
}

export interface ClaimSuggestion {
  incidentDate: string | null;
  incidentLocation: string | null;
  lossType: LossType;
  estimatedAmount: number | null;
  currency: string | null;
  summary: string;
  injuriesReported: boolean;
  partiesInvolved: string[];
  vehicleRegistration: string | null;
  policeReportNumber: string | null;
  missingInformation: string[];
  fraudIndicators: string[];
  evidence: Evidence[];
  confidence: number;
}

export interface TriageReason {
  code: string;
  message: string;
}

export interface TriageResult {
  outcome: 'FastTrack' | 'NeedsReview';
  reasons: TriageReason[];
}

export interface FinalClaimFields {
  incidentDate: string | null;
  incidentLocation: string | null;
  lossType: LossType | null;
  estimatedAmount: number | null;
  currency: string | null;
  injuriesReported: boolean | null;
}

export interface ClaimEvent {
  at: string;
  actor: string;
  type: string;
  data: Record<string, string | null>;
}

export interface AiRunSummary {
  attempt: number;
  call: number;
  provider: string;
  model: string;
  promptVersion: string;
  startedAt: string;
  durationMs: number;
  outcome: string;
  validationErrors: string[];
  evidenceMisses: string[];
  inputTokens: number;
  outputTokens: number;
}

export interface ClaimDetail {
  id: string;
  claimNumber: string;
  status: ClaimStatus;
  reportedAt: string;
  narrative: string;
  policy: Policy;
  documents: ClaimDocument[];
  suggestion: ClaimSuggestion | null;
  triage: TriageResult | null;
  final: FinalClaimFields | null;
  processingAttempts: number;
  lastError: string | null;
  decidedBy: string | null;
  decidedAt: string | null;
  decisionNote: string | null;
  events: ClaimEvent[];
  aiRuns: AiRunSummary[];
  version: number;
}

export interface NewClaim {
  policyNumber: string;
  narrative: string;
  files: readonly File[];
}

export interface SubmitResult {
  id: string;
  claimNumber: string;
  status: ClaimStatus;
}

/** A null keeps the AI's value. */
export interface ReviewFields {
  incidentDate: string | null;
  incidentLocation: string | null;
  lossType: LossType | null;
  estimatedAmount: number | null;
  currency: string | null;
  injuriesReported: boolean | null;
}

export interface ReviewRequest {
  decision: ReviewDecision;
  adjuster: string;
  note: string | null;
  fields: ReviewFields | null;
}

/** RFC 9457 problem details as the API writes them. */
export interface Problem {
  type?: string;
  title?: string;
  status?: number;
  detail?: string;
  errors?: Record<string, string[]>;
}
