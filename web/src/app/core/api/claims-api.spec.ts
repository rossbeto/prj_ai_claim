import { HttpErrorResponse, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MatSnackBar } from '@angular/material/snack-bar';
import { ClaimsApi } from './claims-api';
import { errorInterceptor, problemMessage } from './error-interceptor';

describe('ClaimsApi', () => {
  let api: ClaimsApi;
  let http: HttpTestingController;
  const snackBar = { open: vi.fn() };

  beforeEach(() => {
    snackBar.open.mockReset();
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(withInterceptors([errorInterceptor])),
        provideHttpClientTesting(),
        { provide: MatSnackBar, useValue: snackBar },
      ],
    });
    api = TestBed.inject(ClaimsApi);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('lists claims with the statuses comma-separated', () => {
    api.list({ statuses: ['Submitted', 'Processing'], pageSize: 50 }).subscribe();
    const req = http.expectOne((r) => r.url === '/api/claims');
    expect(req.request.params.get('status')).toBe('Submitted,Processing');
    expect(req.request.params.get('pageSize')).toBe('50');
    req.flush({ items: [], page: 1, pageSize: 50, total: 0 });
  });

  it('lists every claim without a status parameter', () => {
    api.list({ statuses: [] }).subscribe();
    const req = http.expectOne('/api/claims');
    expect(req.request.params.has('status')).toBe(false);
    req.flush({ items: [], page: 1, pageSize: 20, total: 0 });
  });

  it('searches policies', () => {
    api.findPolicies('POL-M').subscribe();
    http.expectOne('/api/policies?search=POL-M').flush([]);
  });

  it('keeps the ETag of a claim', () => {
    let etag: string | null = null;
    api.get('c1').subscribe((r) => (etag = r.headers.get('ETag')));
    http.expectOne('/api/claims/c1').flush({ id: 'c1' }, { headers: { ETag: '"42"' } });
    expect(etag).toBe('"42"');
  });

  it('submits the claim as multipart form data', () => {
    const pdf = new File(['%PDF-1.4'], 'estimate.pdf', { type: 'application/pdf' });
    api.submit({ policyNumber: 'POL-MOTOR-0001', narrative: 'A car hit mine at the lights.', files: [pdf] }).subscribe();
    const req = http.expectOne('/api/claims');
    expect(req.request.method).toBe('POST');
    const body = req.request.body as FormData;
    expect(body.get('policyNumber')).toBe('POL-MOTOR-0001');
    expect(body.get('narrative')).toBe('A car hit mine at the lights.');
    expect((body.getAll('files') as File[]).map((f) => f.name)).toEqual(['estimate.pdf']);
    req.flush({ id: 'c1', claimNumber: 'CLM-2026-000001', status: 'Submitted' });
  });

  it('sends If-Match with a review', () => {
    api.review('c1', '"42"', { decision: 'Approve', adjuster: 'Ana', note: null, fields: null }).subscribe();
    const req = http.expectOne('/api/claims/c1/review');
    expect(req.request.method).toBe('POST');
    expect(req.request.headers.get('If-Match')).toBe('"42"');
    expect(req.request.body.decision).toBe('Approve');
    req.flush({});
  });

  it('leaves a review conflict to the caller (no snackbar), but reports other errors', () => {
    api.review('c1', '"1"', { decision: 'Approve', adjuster: 'Ana', note: null, fields: null }).subscribe({ error: () => undefined });
    http.expectOne('/api/claims/c1/review').flush({ title: 'Conflict' }, { status: 409, statusText: 'Conflict' });
    expect(snackBar.open).not.toHaveBeenCalled();

    api.reprocess('c1', 'Ana').subscribe({ error: () => undefined });
    http
      .expectOne('/api/claims/c1/reprocess')
      .flush({ title: 'Invalid transition', detail: 'cannot reprocess from Approved' }, { status: 409, statusText: 'Conflict' });
    expect(snackBar.open).toHaveBeenCalledWith('Invalid transition — cannot reprocess from Approved', 'Close', expect.anything());
  });
});

describe('problemMessage', () => {
  it('joins title, detail and field errors', () => {
    const error = new HttpErrorResponse({
      status: 400,
      error: { title: 'Invalid claim', errors: { narrative: ['required'] } },
    });
    expect(problemMessage(error)).toBe('Invalid claim — narrative: required');
  });

  it('explains a network failure', () => {
    expect(problemMessage(new HttpErrorResponse({ status: 0 }))).toBe('The API is not reachable.');
  });
});
