import { Component, input } from '@angular/core';
import { MatIconModule } from '@angular/material/icon';
import type { TriageReason } from '../core/api/models';

@Component({
  selector: 'app-reason-list',
  imports: [MatIconModule],
  template: `
    @if (reasons().length) {
      <ul class="reasons" data-testid="reasons">
        @for (r of reasons(); track r.code) {
          <li [attr.data-code]="r.code">
            <mat-icon aria-hidden="true">flag</mat-icon>
            <span class="message">{{ r.message }}</span>
            <code class="code">{{ r.code }}</code>
          </li>
        }
      </ul>
    } @else {
      <p class="none" data-testid="reasons-none">No reasons: every rule passed.</p>
    }
  `,
  styles: `
    .reasons { list-style: none; margin: 0; padding: 0; display: grid; gap: 0.4rem; }
    li { display: grid; grid-template-columns: auto 1fr; column-gap: 0.5rem; align-items: start; }
    mat-icon { color: #b26a00; font-size: 20px; width: 20px; height: 20px; grid-row: span 2; }
    .code { font-size: 0.75rem; color: var(--mat-sys-on-surface-variant); }
    .none { margin: 0; color: #0b5d1e; }
  `,
})
export class ReasonList {
  readonly reasons = input.required<readonly TriageReason[]>();
}
