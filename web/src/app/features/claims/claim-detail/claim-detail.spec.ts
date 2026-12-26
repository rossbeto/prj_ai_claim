import { HttpErrorResponse, HttpHeaders, HttpResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { ClaimsApi } from '../../../core/api/claims-api';
import type { ClaimDetail } from '../../../core/api/models';
import { ClaimDetailPage } from './claim-detail';

function fixtureClaim(overrides: Partial<ClaimDetail> = {}): ClaimDetail {
  return {
    id: 'c1',
    claimNumber: 'CLM-2026-000002',
    status: 'NeedsReview',
    reportedAt: '2026-12-10T08:00:00Z',
    narrative: 'On 2 December 2026 a van hit my car on Jalan Tun Razak. My neck hurts.',
    policy: {
      id: 'p1',
      policyNumber: 'POL-MOTOR-0001',
      holderName: 'Test Holder',
      product: 'Motor',
      periodStart: '2026-01-01',
      periodEnd: '2026-12-31',
      coverageLimit: 50000,
      deductible: 500,
      currency: 'MYR',
      coveredLossTypes: ['MotorCollision'],
      status: 'Active',
    },
    documents: [
      { id: 'd1', fileName: 'estimate.pdf', contentType: 'application/pdf', size: 900, pages: 1, textChars: 30, text: 'Total estimate: RM 8,900.00' },
    ],
    suggestion: {
      incidentDate: '2026-12-02',
      incidentLocation: 'Jalan Tun Razak',
      lossType: 'MotorCollision',
      estimatedAmount: 8900,
      currency: 'MYR',
      summary: 'A van hit the car.',
      injuriesReported: true,
      partiesInvolved: [],
      vehicleRegistration: null,
      policeReportNumber: 'IPD/9/2026',
      missingInformation: [],
      fraudIndicators: [],
      evidence: [
        { field: 'incidentDate', quote: '2 December 2026' },
        { field: 'estimatedAmount', quote: 'RM 8,900.00' },
        { field: 'policeReportNumber', quote: 'report IPD/9/2026' },
      ],
      confidence: 0.85,
    },
    triage: {
      outcome: 'NeedsReview',
      reasons: [
        { code: 'AMOUNT_OVER_FAST_TRACK', message: 'estimated MYR 8,900.00 is over the fast-track limit 5,000.00' },
        { code: 'INJURY_REPORTED', message: 'injuries are reported' },
      ],
    },
    final: null,
    processingAttempts: 1,
    lastError: null,
    decidedBy: null,
    decidedAt: null,
    decisionNote: null,
    events: [{ at: '2026-12-10T08:00:00Z', actor: 'system', type: 'submitted', data: { documents: '1' } }],
    aiRuns: [],
    version: 7,
    ...overrides,
  };
}

const response = (claim: ClaimDetail) => new HttpResponse({ body: claim, headers: new HttpHeaders({ ETag: `"${claim.version}"` }) });

describe('ClaimDetailPage', () => {
  let api: { get: ReturnType<typeof vi.fn>; review: ReturnType<typeof vi.fn>; reprocess: ReturnType<typeof vi.fn>; documentUrl: (c: string, d: string) => string };

  beforeEach(async () => {
    api = {
      get: vi.fn(() => of(response(fixtureClaim()))),
      review: vi.fn(),
      reprocess: vi.fn(),
      documentUrl: (c, d) => `/api/claims/${c}/documents/${d}`,
    };
    localStorage.setItem('claims-assist.adjuster', 'Ana Adjuster');
    await TestBed.configureTestingModule({
      imports: [ClaimDetailPage],
      providers: [provideRouter([]), { provide: ClaimsApi, useValue: api }],
    }).compileComponents();
  });

  async function render() {
    const fixture = TestBed.createComponent(ClaimDetailPage);
    fixture.componentRef.setInput('id', 'c1');
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const q = (id: string) => el.querySelector(`[data-testid="${id}"]`) as HTMLElement;
    return { fixture, el, q };
  }

  it('renders the triage reasons and highlights the evidence in the sources', async () => {
    const { el, q } = await render();

    expect(q('triage-outcome').textContent).toContain('needs review');
    const codes = [...el.querySelectorAll('[data-testid="reasons"] li')].map((li) => li.getAttribute('data-code'));
    expect(codes).toEqual(['AMOUNT_OVER_FAST_TRACK', 'INJURY_REPORTED']);

    const marks = [...el.querySelectorAll('mark[data-testid="evidence-mark"]')].map((m) => [m.textContent, m.getAttribute('data-fields')]);
    expect(marks).toEqual([
      ['2 December 2026', 'incidentDate'],
      ['RM 8,900.00', 'estimatedAmount'],
    ]);
    // The narrative is rendered as text: the original string round-trips.
    expect(q('source-narrative').querySelector('.text')?.textContent).toBe(fixtureClaim().narrative);
    // A quote that is in no source is flagged.
    expect(q('evidence-missing-policeReportNumber')).toBeTruthy();
    expect(q('evidence-incidentDate')).toBeTruthy();
  });

  it('disables Approve while the form is invalid', async () => {
    const { fixture, q } = await render();
    const approve = q('approve') as HTMLButtonElement;
    expect(approve.disabled).toBe(false);

    const currency = q('field-currency') as HTMLInputElement;
    currency.value = 'RINGGIT';
    currency.dispatchEvent(new Event('input'));
    await fixture.whenStable();

    expect(approve.disabled).toBe(true);
  });

  it('needs a note to reject', async () => {
    const { fixture, q } = await render();
    expect((q('reject') as HTMLButtonElement).disabled).toBe(true);

    const note = q('field-note') as HTMLTextAreaElement;
    note.value = 'Not covered: racing event.';
    note.dispatchEvent(new Event('input'));
    await fixture.whenStable();

    expect((q('reject') as HTMLButtonElement).disabled).toBe(false);
  });

  it('sends the ETag and the edited fields when approving', async () => {
    api.review.mockReturnValue(of(response(fixtureClaim({ status: 'Approved', decidedBy: 'Ana Adjuster', version: 8 }))));
    const { fixture, q } = await render();

    const amount = q('field-estimatedAmount') as HTMLInputElement;
    amount.value = '8500';
    amount.dispatchEvent(new Event('input'));
    (q('approve') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(api.review).toHaveBeenCalledWith('c1', '"7"', expect.objectContaining({ decision: 'Approve', adjuster: 'Ana Adjuster' }));
    expect(api.review.mock.calls[0][2].fields).toEqual(expect.objectContaining({ estimatedAmount: 8500, currency: 'MYR', injuriesReported: true }));
    expect(q('decision').textContent).toContain('Ana Adjuster');
  });

  it('explains a conflict and reloads the claim', async () => {
    api.review.mockReturnValue(throwError(() => new HttpErrorResponse({ status: 409, error: { title: 'Conflict' } })));
    const { fixture, q } = await render();
    expect(api.get).toHaveBeenCalledTimes(1);

    (q('approve') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(q('conflict').textContent).toContain('This claim changed since you opened it');
    expect(api.get).toHaveBeenCalledTimes(2);
  });

  it('shows progress while the AI is reading the claim', async () => {
    api.get.mockReturnValue(of(response(fixtureClaim({ status: 'Processing', suggestion: null, triage: null }))));
    const { q } = await render();
    expect(q('processing').textContent).toContain('Reading the claim with');
    expect(q('review-form')).toBeNull();
  });
});
