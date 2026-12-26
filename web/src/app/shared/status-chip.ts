import { Component, computed, input } from '@angular/core';
import type { ClaimStatus } from '../core/api/models';
import { statusView } from './labels';

@Component({
  selector: 'app-status-chip',
  template: `<span class="chip" [class]="'chip ' + view().tone" data-testid="status-chip">{{ view().label }}</span>`,
  styles: `
    .chip {
      display: inline-block;
      padding: 0.15rem 0.6rem;
      border-radius: 1rem;
      font: var(--mat-sys-label-medium);
      white-space: nowrap;
    }
    .progress { background: #d8e6ff; color: #0b3d91; }
    .fast { background: #d7f5dd; color: #0b5d1e; }
    .review { background: #ffe9b8; color: #6b4700; }
    .failed { background: #ffdad6; color: #93000a; }
    .decided { background: #e4e4e7; color: #3f3f46; }
  `,
})
export class StatusChip {
  readonly status = input.required<ClaimStatus>();
  protected readonly view = computed(() => statusView(this.status()));
}
