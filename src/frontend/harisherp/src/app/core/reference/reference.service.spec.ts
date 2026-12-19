import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { AuthService } from '../auth/auth.service';
import { ReferenceCacheService } from './reference-cache.service';
import { ReferenceService } from './reference.service';

describe('ReferenceService', () => {
  let service: ReferenceService;
  let http: HttpTestingController;
  let cache: ReferenceCacheService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: AuthService, useValue: { tenantKey: 'tenant-a' } }
      ]
    });
    service = TestBed.inject(ReferenceService);
    cache = TestBed.inject(ReferenceCacheService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('caches a list per resource until the cache is invalidated', () => {
    service.states().subscribe();
    service.states().subscribe();
    http.expectOne('/api/reference/states?countryCode=IN').flush([{ name: 'Maharashtra' }]);

    cache.invalidate();
    service.states().subscribe();
    http.expectOne('/api/reference/states?countryCode=IN').flush([]);
  });

  it('passes the lookup domain through and keys different resources separately', () => {
    service.lookups('return-reason').subscribe();
    http.expectOne('/api/reference/lookups?domain=return-reason').flush([]);
    service.units().subscribe();
    http.expectOne('/api/reference/units').flush([]);
  });
});
