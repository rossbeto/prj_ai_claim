import { Injectable, computed, inject, signal } from '@angular/core';
import { ClaimsApi } from './api/claims-api';
import type { SystemInfo } from './api/models';

/** The API's version and AI mode, loaded once at start-up (rule 6: the AI mode is always on screen). */
@Injectable({ providedIn: 'root' })
export class SystemInfoStore {
  private readonly api = inject(ClaimsApi);
  private readonly infoSignal = signal<SystemInfo | null>(null);
  private readonly failedSignal = signal(false);

  readonly info = this.infoSignal.asReadonly();
  readonly failed = this.failedSignal.asReadonly();
  readonly isFake = computed(() => this.infoSignal()?.ai.provider === 'fake');
  readonly model = computed(() => this.infoSignal()?.ai.model ?? 'the AI model');

  load(): void {
    this.failedSignal.set(false);
    this.api.systemInfo().subscribe({
      next: (info) => this.infoSignal.set(info),
      error: () => this.failedSignal.set(true),
    });
  }
}
