import { HttpClient } from '@angular/common/http';
import { Injectable, inject, signal } from '@angular/core';

export interface HealthResponse {
  status: string;
  version: string;
}

export type ApiState = 'checking' | 'ok' | 'down';

/** Calls the API's liveness endpoint (through the dev proxy or the same origin in the image). */
@Injectable({ providedIn: 'root' })
export class HealthService {
  private readonly http = inject(HttpClient);
  private readonly stateSignal = signal<ApiState>('checking');
  private readonly versionSignal = signal<string | null>(null);

  readonly state = this.stateSignal.asReadonly();
  readonly version = this.versionSignal.asReadonly();

  check(): void {
    this.stateSignal.set('checking');
    this.http.get<HealthResponse>('/healthz').subscribe({
      next: (body) => {
        this.stateSignal.set(body.status === 'ok' ? 'ok' : 'down');
        this.versionSignal.set(body.version);
      },
      error: () => this.stateSignal.set('down'),
    });
  }
}
