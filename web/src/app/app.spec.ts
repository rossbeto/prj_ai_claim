import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { App } from './app';
import type { SystemInfo } from './core/api/models';

const info = (provider: string, model: string): SystemInfo => ({
  version: 'dev',
  environment: 'Development',
  workerEnabled: true,
  ai: { provider, model, local: true, promptVersion: 'claims-extract.v1', schemaVersion: 'claims-extraction.v1' },
  triage: { minConfidence: 0.7, fastTrackMaxAmount: 5000, lateReportingDays: 30 },
});

describe('App shell', () => {
  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [App],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
  });

  async function render(body: SystemInfo) {
    const fixture = TestBed.createComponent(App);
    fixture.detectChanges();
    TestBed.inject(HttpTestingController).expectOne('/api/system/info').flush(body);
    await fixture.whenStable();
    return fixture.nativeElement.querySelector('[data-testid="ai-badge"]') as HTMLElement;
  }

  it('shows the AI provider, model and prompt version in the badge', async () => {
    const badge = await render(info('ollama', 'qwen3:4b'));
    expect(badge.textContent).toContain('AI: ollama · qwen3:4b · claims-extract.v1');
    expect(badge.classList).not.toContain('fake');
  });

  it('marks the fake provider in the warning colour', async () => {
    const badge = await render(info('fake', 'fake-rules-v1'));
    expect(badge.textContent).toContain('AI: fake · fake-rules-v1');
    expect(badge.classList).toContain('fake');
  });
});
