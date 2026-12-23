import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { HealthService } from './health';

describe('HealthService', () => {
  let service: HealthService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(HealthService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reports ok and the version when /healthz answers ok', () => {
    service.check();
    expect(service.state()).toBe('checking');

    http.expectOne('/healthz').flush({ status: 'ok', version: 'dev' });

    expect(service.state()).toBe('ok');
    expect(service.version()).toBe('dev');
  });

  it('reports down when the request fails', () => {
    service.check();

    http.expectOne('/healthz').flush('boom', { status: 503, statusText: 'Service Unavailable' });

    expect(service.state()).toBe('down');
  });
});
