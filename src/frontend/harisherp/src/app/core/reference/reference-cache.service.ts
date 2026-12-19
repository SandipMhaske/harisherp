import { Injectable } from '@angular/core';

/**
 * Version token shared by AuthService and ReferenceService. Bumping it invalidates every
 * cached reference list, so a login, logout or tenant switch cannot reuse another session's data.
 */
@Injectable({ providedIn: 'root' })
export class ReferenceCacheService {
  private version = 0;
  get key(): number { return this.version; }
  invalidate(): void { this.version++; }
}
