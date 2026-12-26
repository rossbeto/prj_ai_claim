import { DecimalPipe } from '@angular/common';
import { Component, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { MatButtonModule } from '@angular/material/button';
import { MatButtonToggleModule } from '@angular/material/button-toggle';
import { MatIconModule } from '@angular/material/icon';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatTableModule } from '@angular/material/table';
import { Router, RouterLink } from '@angular/router';
import { catchError, of, switchMap, timer } from 'rxjs';
import { ClaimsApi } from '../../../core/api/claims-api';
import type { ClaimSummary, Page } from '../../../core/api/models';
import { relativeTime } from '../../../shared/format';
import { StatusChip } from '../../../shared/status-chip';
import { QUEUE_VIEWS, queueView } from './views';

const POLL_MS = 5000;

@Component({
  selector: 'app-claim-list',
  imports: [RouterLink, DecimalPipe, MatTableModule, MatButtonToggleModule, MatButtonModule, MatIconModule, MatProgressBarModule, StatusChip],
  templateUrl: './claim-list.html',
  styleUrl: './claim-list.scss',
})
export class ClaimList {
  private readonly api = inject(ClaimsApi);
  private readonly router = inject(Router);

  /** `?view=` query parameter (router input binding). */
  readonly view = input<string>();

  protected readonly views = QUEUE_VIEWS;
  protected readonly current = computed(() => queueView(this.view()));
  protected readonly page = signal<Page<ClaimSummary> | null>(null);
  protected readonly loading = signal(true);
  protected readonly now = signal(new Date());
  protected readonly columns = ['claimNumber', 'policyNumber', 'product', 'reportedAt', 'status', 'topReason', 'confidence'];
  protected readonly relativeTime = relativeTime;

  constructor() {
    toObservable(this.current)
      .pipe(
        switchMap((view) => {
          this.loading.set(true);
          this.page.set(null);
          return timer(0, POLL_MS).pipe(
            switchMap(() => this.api.list({ statuses: view.statuses, pageSize: 50 }).pipe(catchError(() => of(null)))),
          );
        }),
        takeUntilDestroyed(),
      )
      .subscribe((page) => {
        if (page) this.page.set(page);
        this.now.set(new Date());
        this.loading.set(false);
      });
  }

  protected select(key: string): void {
    void this.router.navigate([], { queryParams: { view: key === QUEUE_VIEWS[0].key ? null : key } });
  }
}
