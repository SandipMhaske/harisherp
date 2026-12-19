import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';
import { Observable } from 'rxjs';

export interface NotificationItem {
  id: string;
  kind: string;
  title: string;
  body: string;
  url: string;
  sentAtUtc: string;
}

export interface PushSubscriptionItem {
  id: string;
  endpoint: string;
  userAgent: string;
  createdAtUtc: string;
}

@Injectable({ providedIn: 'root' })
export class NotificationsService {
  private readonly api = '/api/notifications';
  constructor(private http: HttpClient) {}

  get supported(): boolean {
    return 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window;
  }

  list(): Observable<NotificationItem[]> {
    return this.http.get<NotificationItem[]>(this.api);
  }

  ntfyStatus(): Observable<{ configured: boolean }> {
    return this.http.get<{ configured: boolean }>(`${this.api}/ntfy-status`);
  }

  vapidPublicKey(): Observable<{ publicKey: string }> {
    return this.http.get<{ publicKey: string }>(`${this.api}/vapid-public-key`);
  }

  subscriptions(): Observable<PushSubscriptionItem[]> {
    return this.http.get<PushSubscriptionItem[]>(`${this.api}/subscriptions`);
  }

  registerSubscription(body: { endpoint: string; keys: { p256dh: string; auth: string } }): Observable<PushSubscriptionItem> {
    return this.http.post<PushSubscriptionItem>(`${this.api}/subscriptions`, body);
  }

  removeSubscription(id: string): Observable<void> {
    return this.http.delete<void>(`${this.api}/subscriptions/${id}`);
  }

  sendTest(): Observable<{ sent: number; gone: number }> {
    return this.http.post<{ sent: number; gone: number }>(`${this.api}/test`, {});
  }

  runRules(): Observable<{ created: NotificationItem[] }> {
    return this.http.post<{ created: NotificationItem[] }>(`${this.api}/run`, {});
  }
}

/** PushManager wants raw bytes, but the server shares the VAPID key as base64url. */
export function urlBase64ToUint8Array(value: string): Uint8Array<ArrayBuffer> {
  const padding = '='.repeat((4 - (value.length % 4)) % 4);
  const base64 = (value + padding).replace(/-/g, '+').replace(/_/g, '/');
  const raw = atob(base64);
  const bytes = new Uint8Array(new ArrayBuffer(raw.length));
  for (let i = 0; i < raw.length; i++) bytes[i] = raw.charCodeAt(i);
  return bytes;
}
