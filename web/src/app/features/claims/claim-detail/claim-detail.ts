import { DatePipe, DecimalPipe, NgTemplateOutlet } from '@angular/common';
import { HttpErrorResponse, HttpResponse } from '@angular/common/http';
import { Component, ElementRef, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatButtonModule } from '@angular/material/button';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSelectModule } from '@angular/material/select';
import { MatSnackBar } from '@angular/material/snack-bar';
import { MatTooltipModule } from '@angular/material/tooltip';
import { RouterLink } from '@angular/router';
import { EMPTY, Subject, catchError, exhaustMap, interval, merge, startWith, switchMap, takeWhile } from 'rxjs';
import { AdjusterStore } from '../../../core/adjuster';
import { ClaimsApi } from '../../../core/api/claims-api';
import { LOSS_TYPES, type AiRunSummary, type ClaimDetail, type LossType, type ReviewDecision, type ReviewFields } from '../../../core/api/models';
import { SystemInfoStore } from '../../../core/system-info';
import { money } from '../../../shared/format';
import { fieldsWithoutEvidence, highlight, type Quote, type Segment } from '../../../shared/highlight';
import { IN_PROGRESS, REPROCESSABLE, REVIEWABLE, describeEvent, fieldLabel, lossTypeLabel } from '../../../shared/labels';
import { MoneyPipe } from '../../../shared/money.pipe';
import { ReasonList } from '../../../shared/reason-list';
import { StatusChip } from '../../../shared/status-chip';

export const POLL_MS = 2000;
/** Longer texts are cut on screen (the download has everything). */
export const MAX_DISPLAY_CHARS = 100_000;

export interface SourceView {
  key: string;
  title: string;
  downloadUrl: string | null;
  segments: Segment[];
  truncated: boolean;
}

@Component({
  selector: 'app-claim-detail',
  imports: [
    RouterLink,
    DatePipe,
    DecimalPipe,
    NgTemplateOutlet,
    ReactiveFormsModule,
    MatButtonModule,
    MatCheckboxModule,
    MatFormFieldModule,
    MatIconModule,
    MatInputModule,
    MatProgressBarModule,
    MatSelectModule,
    MatTooltipModule,
    MoneyPipe,
    ReasonList,
    StatusChip,
  ],
  templateUrl: './claim-detail.html',
  styleUrl: './claim-detail.scss',
})
export class ClaimDetailPage {
  private readonly api = inject(ClaimsApi);
  private readonly snackBar = inject(MatSnackBar);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  protected readonly system = inject(SystemInfoStore);
  protected readonly adjuster = inject(AdjusterStore);

  /** Route parameter `:id` (router input binding). */
  readonly id = input.required<string>();

  protected readonly claim = signal<ClaimDetail | null>(null);
  protected readonly notFound = signal(false);
  protected readonly conflict = signal(false);
  protected readonly busy = signal(false);
  protected readonly now = signal(Date.now());
  private readonly etag = signal<string | null>(null);
  private formVersion: number | null = null;
  private readonly reload$ = new Subject<void>();

  protected readonly lossTypes = LOSS_TYPES;
  protected readonly lossTypeLabel = lossTypeLabel;
  protected readonly fieldLabel = fieldLabel;
  protected readonly describeEvent = describeEvent;
  protected readonly money = money;

  protected readonly form = new FormGroup({
    incidentDate: new FormControl<string>('', { nonNullable: true }),
    incidentLocation: new FormControl<string>('', { nonNullable: true, validators: [Validators.maxLength(200)] }),
    lossType: new FormControl<LossType | null>(null, { validators: [Validators.required] }),
    estimatedAmount: new FormControl<number | null>(null, { validators: [Validators.min(0)] }),
    currency: new FormControl<string>('', { nonNullable: true, validators: [Validators.pattern(/^[A-Za-z]{3}$/)] }),
    injuriesReported: new FormControl<boolean>(false, { nonNullable: true }),
    note: new FormControl<string>('', { nonNullable: true, validators: [Validators.maxLength(2000)] }),
  });

  protected readonly inProgress = computed(() => {
    const c = this.claim();
    return !!c && IN_PROGRESS.includes(c.status);
  });
  protected readonly reviewable = computed(() => {
    const c = this.claim();
    return !!c && REVIEWABLE.includes(c.status);
  });
  protected readonly canReprocess = computed(() => {
    const c = this.claim();
    return !!c && REPROCESSABLE.includes(c.status);
  });
  protected readonly decided = computed(() => !!this.claim()?.decidedBy);

  protected readonly quotes = computed<Quote[]>(() => this.claim()?.suggestion?.evidence ?? []);

  protected readonly sources = computed<SourceView[]>(() => {
    const c = this.claim();
    if (!c) return [];
    const quotes = this.quotes();
    const view = (key: string, title: string, text: string, downloadUrl: string | null): SourceView => ({
      key,
      title,
      downloadUrl,
      segments: highlight(text.slice(0, MAX_DISPLAY_CHARS), quotes),
      truncated: text.length > MAX_DISPLAY_CHARS,
    });
    return [
      view('narrative', 'Narrative', c.narrative, null),
      ...c.documents.map((d) => view(d.id, d.fileName, d.text, this.api.documentUrl(c.id, d.id))),
    ];
  });

  /** Fields with a quote that is in none of the sources (likely made up): shown with a warning. */
  protected readonly unsupported = computed(() => {
    const c = this.claim();
    if (!c) return new Set<string>();
    return new Set(fieldsWithoutEvidence([c.narrative, ...c.documents.map((d) => d.text)], this.quotes()));
  });

  protected readonly cited = computed(() => new Set(this.quotes().map((q) => q.field)));

  protected readonly elapsedSeconds = computed(() => {
    const c = this.claim();
    if (!c) return 0;
    const started = [...c.events].reverse().find((e) => e.type === 'processing_started' || e.type === 'reprocess_requested');
    const from = new Date(started?.at ?? c.reportedAt).getTime();
    return Math.max(0, Math.round((this.now() - from) / 1000));
  });

  protected readonly belowThreshold = computed(() => {
    const confidence = this.claim()?.suggestion?.confidence;
    const min = this.system.info()?.triage.minConfidence;
    return confidence !== undefined && min !== undefined && confidence < min;
  });

  constructor() {
    merge(toObservable(this.id), this.reload$)
      .pipe(
        switchMap(() =>
          interval(POLL_MS).pipe(
            startWith(-1),
            exhaustMap(() =>
              this.api.get(this.id()).pipe(
                catchError((error: unknown) => {
                  if (error instanceof HttpErrorResponse && error.status === 404) this.notFound.set(true);
                  return EMPTY;
                }),
              ),
            ),
            takeWhile((response) => IN_PROGRESS.includes(response.body!.status), true),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((response) => this.apply(response));
  }

  protected quotesFor(field: string): string {
    return this.quotes()
      .filter((q) => q.field === field)
      .map((q) => `“${q.quote}”`)
      .join(' · ');
  }

  /** Scrolls to the first highlighted quote of a field and flashes it. */
  protected showEvidence(field: string): void {
    const mark = this.host.nativeElement.querySelector<HTMLElement>(`mark[data-fields~="${field}"]`);
    if (!mark) return;
    mark.scrollIntoView?.({ behavior: 'smooth', block: 'center' });
    mark.classList.remove('flash');
    void mark.offsetWidth; // restart the animation
    mark.classList.add('flash');
  }

  protected runProblems(r: AiRunSummary): string {
    const problems = [...r.validationErrors, ...r.evidenceMisses.map((f) => `no quote found for ${fieldLabel(f)}`)];
    return problems.join('; ') || '—';
  }

  protected noteMissing(): boolean {
    return !this.form.controls.note.value.trim();
  }

  protected decide(decision: ReviewDecision): void {
    const c = this.claim();
    const etag = this.etag();
    if (!c || !etag || this.form.invalid || this.busy()) return;
    if (decision !== 'Approve' && this.noteMissing()) return;
    this.busy.set(true);
    this.conflict.set(false);
    const v = this.form.getRawValue();
    const fields: ReviewFields = {
      incidentDate: v.incidentDate || null,
      incidentLocation: v.incidentLocation.trim() || null,
      lossType: v.lossType,
      estimatedAmount: v.estimatedAmount,
      currency: v.currency.trim().toUpperCase() || null,
      injuriesReported: v.injuriesReported,
    };
    this.api
      .review(c.id, etag, { decision, adjuster: this.adjuster.name().trim(), note: v.note.trim() || null, fields })
      .subscribe({
        next: (response) => {
          this.busy.set(false);
          this.apply(response);
          this.snackBar.open(`${c.claimNumber}: ${decision === 'RequestInfo' ? 'information requested' : decision.toLowerCase() + 'd'}.`, 'OK', {
            duration: 4000,
          });
        },
        error: (error: unknown) => {
          this.busy.set(false);
          if (error instanceof HttpErrorResponse && (error.status === 409 || error.status === 412)) {
            this.conflict.set(true);
            this.formVersion = null; // the reload refills the form from the current claim
            this.reload$.next();
          }
        },
      });
  }

  protected reprocess(): void {
    const c = this.claim();
    if (!c || this.busy()) return;
    this.busy.set(true);
    this.conflict.set(false);
    this.api.reprocess(c.id, this.adjuster.name().trim() || 'adjuster').subscribe({
      next: (response) => {
        this.busy.set(false);
        this.apply(response);
        this.reload$.next();
      },
      error: () => this.busy.set(false),
    });
  }

  private apply(response: HttpResponse<ClaimDetail>): void {
    const c = response.body;
    if (!c) return;
    this.claim.set(c);
    this.etag.set(response.headers.get('ETag'));
    this.now.set(Date.now());
    if (REVIEWABLE.includes(c.status) && this.formVersion !== c.version) this.resetForm(c);
  }

  private resetForm(c: ClaimDetail): void {
    const s = c.suggestion;
    this.form.reset({
      incidentDate: s?.incidentDate ?? '',
      incidentLocation: s?.incidentLocation ?? '',
      lossType: s?.lossType ?? null,
      estimatedAmount: s?.estimatedAmount ?? null,
      currency: s?.currency ?? '',
      injuriesReported: s?.injuriesReported ?? false,
      note: '',
    });
    this.formVersion = c.version;
  }
}
