import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { MatAutocompleteModule } from '@angular/material/autocomplete';
import { MatButtonModule } from '@angular/material/button';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatIconModule } from '@angular/material/icon';
import { MatInputModule } from '@angular/material/input';
import { MatMenuModule } from '@angular/material/menu';
import { MatProgressBarModule } from '@angular/material/progress-bar';
import { MatSnackBar } from '@angular/material/snack-bar';
import { Router } from '@angular/router';
import { catchError, debounceTime, distinctUntilChanged, of, startWith, switchMap } from 'rxjs';
import { ClaimsApi } from '../../../core/api/claims-api';
import type { Policy } from '../../../core/api/models';
import { SAMPLES, SampleLoader } from '../../../core/samples';
import { fileSize, money } from '../../../shared/format';
import { lossTypeLabel } from '../../../shared/labels';
import { fileProblems, MAX_FILES } from './files';

export const NARRATIVE_MIN = 20;
export const NARRATIVE_MAX = 8000;

@Component({
  selector: 'app-claim-new',
  imports: [
    ReactiveFormsModule,
    DatePipe,
    MatFormFieldModule,
    MatInputModule,
    MatAutocompleteModule,
    MatButtonModule,
    MatIconModule,
    MatMenuModule,
    MatProgressBarModule,
  ],
  templateUrl: './claim-new.html',
  styleUrl: './claim-new.scss',
})
export class ClaimNew {
  private readonly api = inject(ClaimsApi);
  private readonly samples = inject(SampleLoader);
  private readonly router = inject(Router);
  private readonly snackBar = inject(MatSnackBar);

  protected readonly form = new FormGroup({
    policyNumber: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
    narrative: new FormControl('', {
      nonNullable: true,
      validators: [Validators.required, Validators.minLength(NARRATIVE_MIN), Validators.maxLength(NARRATIVE_MAX)],
    }),
  });
  protected readonly files = signal<File[]>([]);
  protected readonly fileProblems = computed(() => fileProblems(this.files()));
  protected readonly submitting = signal(false);
  protected readonly loadingSample = signal(false);
  protected readonly sampleList = SAMPLES;
  protected readonly maxFiles = MAX_FILES;
  protected readonly narrativeMax = NARRATIVE_MAX;
  protected readonly fileSize = fileSize;
  protected readonly money = money;
  protected readonly lossTypeLabel = lossTypeLabel;

  private readonly policyText = toSignal(this.form.controls.policyNumber.valueChanges, { initialValue: '' });
  protected readonly narrativeLength = toSignal(this.form.controls.narrative.valueChanges, { initialValue: '' });

  protected readonly policies = toSignal(
    this.form.controls.policyNumber.valueChanges.pipe(
      startWith(''),
      debounceTime(250),
      distinctUntilChanged(),
      switchMap((text) => this.api.findPolicies(text.trim()).pipe(catchError(() => of([] as Policy[])))),
      takeUntilDestroyed(),
    ),
    { initialValue: [] as Policy[] },
  );

  /** The policy whose number is typed exactly (case ignored). */
  protected readonly selectedPolicy = computed(() => {
    const text = this.policyText().trim().toUpperCase();
    return this.policies().find((p) => p.policyNumber.toUpperCase() === text) ?? null;
  });

  protected onFiles(event: Event): void {
    const input = event.target as HTMLInputElement;
    this.files.update((current) => [...current, ...Array.from(input.files ?? [])]);
    input.value = '';
  }

  protected removeFile(index: number): void {
    this.files.update((current) => current.filter((_, i) => i !== index));
  }

  protected async fillSample(name: string): Promise<void> {
    this.loadingSample.set(true);
    try {
      const sample = await this.samples.load(name);
      this.form.setValue({ policyNumber: sample.policyNumber, narrative: sample.narrative });
      this.files.set(sample.files);
    } catch {
      this.snackBar.open(`Could not load the sample "${name}".`, 'Close', { duration: 6000 });
    } finally {
      this.loadingSample.set(false);
    }
  }

  protected submit(): void {
    if (this.form.invalid || this.fileProblems().length || this.submitting()) {
      this.form.markAllAsTouched();
      return;
    }
    this.submitting.set(true);
    const { policyNumber, narrative } = this.form.getRawValue();
    this.api.submit({ policyNumber: policyNumber.trim(), narrative, files: this.files() }).subscribe({
      next: (result) => {
        this.snackBar.open(`Claim ${result.claimNumber} submitted; the AI is reading it.`, 'OK', { duration: 5000 });
        void this.router.navigate(['/claims', result.id]);
      },
      error: () => this.submitting.set(false),
    });
  }
}
