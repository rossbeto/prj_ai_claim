import { HttpClient, HttpContext, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { HANDLED_STATUSES } from './error-interceptor';
import type {
  ClaimDetail,
  ClaimQuery,
  ClaimSummary,
  NewClaim,
  Page,
  Policy,
  ReviewRequest,
  SubmitResult,
  SystemInfo,
} from './models';

/** The only place that knows the API's URLs. */
@Injectable({ providedIn: 'root' })
export class ClaimsApi {
  private readonly http = inject(HttpClient);

  systemInfo() {
    return this.http.get<SystemInfo>('/api/system/info');
  }

  findPolicies(search: string) {
    return this.http.get<Policy[]>('/api/policies', { params: { search } });
  }

  list(q: ClaimQuery = {}) {
    let params = new HttpParams();
    if (q.statuses?.length) params = params.set('status', q.statuses.join(','));
    if (q.page) params = params.set('page', q.page);
    if (q.pageSize) params = params.set('pageSize', q.pageSize);
    return this.http.get<Page<ClaimSummary>>('/api/claims', { params });
  }

  /** The full response, so the caller keeps the ETag for the review. */
  get(id: string) {
    return this.http.get<ClaimDetail>(`/api/claims/${id}`, { observe: 'response' });
  }

  submit(claim: NewClaim) {
    const data = new FormData();
    data.append('policyNumber', claim.policyNumber);
    data.append('narrative', claim.narrative);
    for (const file of claim.files) data.append('files', file, file.name);
    return this.http.post<SubmitResult>('/api/claims', data);
  }

  /** 409 and 412 are the caller's to explain ("this claim changed"), so the interceptor stays quiet for them. */
  review(id: string, etag: string, body: ReviewRequest) {
    return this.http.post<ClaimDetail>(`/api/claims/${id}/review`, body, {
      headers: { 'If-Match': etag },
      observe: 'response',
      context: new HttpContext().set(HANDLED_STATUSES, [409, 412]),
    });
  }

  reprocess(id: string, actor: string) {
    return this.http.post<ClaimDetail>(`/api/claims/${id}/reprocess`, { actor }, { observe: 'response' });
  }

  documentUrl(claimId: string, documentId: string) {
    return `/api/claims/${claimId}/documents/${documentId}`;
  }
}
