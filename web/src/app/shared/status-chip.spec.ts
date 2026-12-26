import { TestBed } from '@angular/core/testing';
import { StatusChip } from './status-chip';

describe('StatusChip', () => {
  it.each([
    ['FastTrack', 'Fast track', 'fast'],
    ['NeedsReview', 'Needs review', 'review'],
    ['ExtractionFailed', 'Extraction failed', 'failed'],
    ['Processing', 'Processing', 'progress'],
    ['Approved', 'Approved', 'decided'],
  ])('renders %s as "%s" with the %s colour', async (status, label, tone) => {
    const fixture = TestBed.createComponent(StatusChip);
    fixture.componentRef.setInput('status', status);
    await fixture.whenStable();
    const chip = fixture.nativeElement.querySelector('[data-testid="status-chip"]') as HTMLElement;
    expect(chip.textContent?.trim()).toBe(label);
    expect(chip.classList).toContain(tone);
  });
});
