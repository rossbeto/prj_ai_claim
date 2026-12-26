import { Injectable, signal } from '@angular/core';

const KEY = 'claims-assist.adjuster';

/** No authentication in the demo: the adjuster types a name, kept in localStorage and sent with each decision. */
@Injectable({ providedIn: 'root' })
export class AdjusterStore {
  private readonly nameSignal = signal(read());
  readonly name = this.nameSignal.asReadonly();

  set(name: string): void {
    this.nameSignal.set(name);
    try {
      localStorage.setItem(KEY, name);
    } catch {
      // storage can be unavailable (private mode); the name still works for this tab
    }
  }
}

function read(): string {
  try {
    return localStorage.getItem(KEY) ?? 'Demo Adjuster';
  } catch {
    return 'Demo Adjuster';
  }
}
