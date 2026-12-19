import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable, shareReplay } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { ReferenceCacheService } from './reference-cache.service';

export interface CountryRef { code: string; iso3: string; name: string; dialCode: string; currencyCode: string; isActive: boolean; }
export interface StateRef { countryCode: string; code: string; gstStateCode: string; name: string; kind: string; isActive: boolean; }
export interface CurrencyRef { code: string; name: string; symbol: string; decimalPrecision: number; isActive: boolean; }
export interface UnitRef { id: string; code: string; name: string; kind: string; isActive: boolean; isTenantOwned: boolean; }
export interface PaymentMethodRef { id: string; code: string; name: string; isActive: boolean; isTenantOwned: boolean; }
export interface LookupRef { id: string; domain: string; code: string; name: string; sortOrder: number; isTenantOwned: boolean; }
export interface PaymentTermRef { id: string; code: string; name: string; days: number | null; kind: string; isActive: boolean; isTenantOwned: boolean; }
export interface TaxTypeRef { code: string; name: string; kind: string; countryCode: string; isActive: boolean; }

/**
 * Single client entry point for reference data. Lists are cached per signed tenant and per
 * resource, so screens can ask for what they need without an APP_INITIALIZER or a bundled JSON copy.
 * Server-side validation remains the authority; these lists only populate dropdowns.
 */
@Injectable({ providedIn: 'root' })
export class ReferenceService {
  private store = new Map<string, Observable<any[]>>();
  private storeVersion = -1;

  constructor(private http: HttpClient, private auth: AuthService, private cache: ReferenceCacheService) {}

  countries(): Observable<CountryRef[]> { return this.get<CountryRef>('/api/reference/countries'); }
  states(countryCode = 'IN'): Observable<StateRef[]> {
    return this.get<StateRef>(`/api/reference/states?countryCode=${encodeURIComponent(countryCode)}`);
  }
  currencies(): Observable<CurrencyRef[]> { return this.get<CurrencyRef>('/api/reference/currencies'); }
  units(): Observable<UnitRef[]> { return this.get<UnitRef>('/api/reference/units'); }
  paymentMethods(): Observable<PaymentMethodRef[]> { return this.get<PaymentMethodRef>('/api/reference/payment-methods'); }
  lookups(domain?: string): Observable<LookupRef[]> {
    return this.get<LookupRef>('/api/reference/lookups' + (domain ? `?domain=${encodeURIComponent(domain)}` : ''));
  }
  paymentTerms(): Observable<PaymentTermRef[]> { return this.get<PaymentTermRef>('/api/reference-package/payment-terms'); }
  taxTypes(): Observable<TaxTypeRef[]> { return this.get<TaxTypeRef>('/api/reference-package/tax-types'); }

  /** Drop cached lists, e.g. after an admin edits reference data on another screen. */
  clear(): void {
    this.store.clear();
    this.cache.invalidate();
  }

  private get<T>(path: string): Observable<T[]> {
    if (this.storeVersion !== this.cache.key) {
      this.store.clear();
      this.storeVersion = this.cache.key;
    }
    const key = `${this.auth.tenantKey}|${path}`;
    let request = this.store.get(key) as Observable<T[]> | undefined;
    if (!request) {
      request = this.http.get<T[]>(path).pipe(shareReplay(1));
      this.store.set(key, request);
    }
    return request;
  }
}
