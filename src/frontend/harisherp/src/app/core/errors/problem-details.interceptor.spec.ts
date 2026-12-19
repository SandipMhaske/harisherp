import { TestBed } from '@angular/core/testing';
import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { problemDetailsInterceptor } from './problem-details.interceptor';

describe('problemDetailsInterceptor', () => {
  let http: HttpClient;
  let controller: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([problemDetailsInterceptor])), provideHttpClientTesting()]
    });
    http = TestBed.inject(HttpClient);
    controller = TestBed.inject(HttpTestingController);
  });

  afterEach(() => controller.verify());

  it('normalizes ProblemDetails into the message shape used by components', () => {
    let captured: unknown;
    http.get('/api/test').subscribe({ error: error => captured = error });

    controller.expectOne('/api/test').flush(
      { title: 'Invalid request', detail: 'Amount must be positive', correlationId: 'trace-1' },
      { status: 400, statusText: 'Bad Request' }
    );

    const error = captured as { error: { error: string } };
    expect(error.error.error).toContain('Amount must be positive');
    expect(error.error.error).toContain('trace-1');
  });
});
