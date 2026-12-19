import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import { SettingsService } from '../settings.service';
import { NotificationItem, NotificationsService, PushSubscriptionItem, urlBase64ToUint8Array } from '../../../core/notifications/notifications.service';
import {
  disconnect, downloadFileText, ensureToken, initGoogleDrive, isConnected, listJSONBackups
} from '../../../core/google-drive';

@Component({
  selector: 'app-settings',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  templateUrl: './settings.component.html'
})
export class SettingsComponent implements OnInit {
  profile: any = null;
  salesman: any = null;
  newPin = '';
  currentPin = '';
  salesmanMessage = '';
  trash: any[] = [];
  trashMessage = '';
  notificationsSupported = false;
  notificationMessage = '';
  pushBusy = false;
  pushEnabled = false;
  ntfyConfigured = false;
  alerts: NotificationItem[] = [];
  driveEnabled = true;
  driveClientId = '';
  driveFolder = 'HarishERP Invoices';
  driveMessage = '';
  error = '';
  message = '';
  driveConnected = false;
  driveBackups: Array<{ id: string; name: string; modifiedTime?: string; size?: string }> = [];
  driveRestoreBusy = false;
  private subscriptionId: string | null = null;
  private subscriptionEndpoint = '';
  constructor(private svc: SettingsService, private notifications: NotificationsService) {}
  ngOnInit(): void {
    this.svc.getProfile().subscribe(p => this.profile = p);
    this.loadSalesman();
    this.loadTrash();
    this.notificationsSupported = this.notifications.supported;
    this.loadNotifications();
    this.loadGoogleDrive();
  }
  save(): void {
    if (!this.profile) return;
    this.message = ''; this.error = '';
    this.svc.saveProfile(this.profile).subscribe({
      next: p => { this.profile = p; this.message = 'Settings saved.'; },
      error: (e: any) => this.error = e?.error?.error || e?.message || 'Could not save settings.'
    });
  }

  private loadGoogleDrive(): void {
    this.driveConnected = isConnected();
    this.svc.getMeta('googleDriveEnabled').subscribe({ next: r => this.driveEnabled = r?.value !== 'false', error: () => { this.driveMessage = 'Could not load Google Drive settings.'; } });
    this.svc.getMeta('googleDriveClientId').subscribe({ next: r => this.driveClientId = r?.value ?? '', error: () => { this.driveMessage = 'Could not load Google Drive settings.'; } });
    this.svc.getMeta('googleDriveFolder').subscribe({ next: r => this.driveFolder = r?.value || 'HarishERP Invoices', error: () => { this.driveMessage = 'Could not load Google Drive settings.'; } });
  }

  saveDriveSettings(): void {
    this.driveMessage = 'Saving…';
    Promise.all([
      firstValueFrom(this.svc.setMeta('googleDriveEnabled', this.driveEnabled ? 'true' : 'false')),
      firstValueFrom(this.svc.setMeta('googleDriveClientId', this.driveClientId.trim())),
      firstValueFrom(this.svc.setMeta('googleDriveFolder', this.driveFolder.trim() || 'HarishERP Invoices'))
    ]).then(() => this.driveMessage = 'Google Drive settings saved.')
      .catch(() => this.driveMessage = 'Could not save Google Drive settings.');
  }

  async connectDrive(): Promise<void> {
    if (!this.driveClientId.trim()) {
      this.driveMessage = 'Paste your Google OAuth Client ID first.';
      return;
    }
    this.driveMessage = 'Opening Google sign-in…';
    try {
      const result = await initGoogleDrive(this.driveClientId.trim());
      this.driveConnected = isConnected();
      this.driveMessage = result.success ? 'Connected to Google Drive.' : result.error || 'Google sign-in failed.';
    } catch {
      this.driveMessage = 'Could not load Google sign-in.';
    }
  }

  disconnectDrive(): void {
    disconnect();
    this.driveConnected = false;
    this.driveBackups = [];
    this.driveMessage = 'Disconnected from Google Drive.';
  }

  async findDriveBackups(): Promise<void> {
    this.driveRestoreBusy = true;
    this.driveMessage = '';
    try {
      if (!this.driveClientId.trim()) throw new Error('Add your Google OAuth Client ID first.');
      if (!(await ensureToken(this.driveClientId.trim()))) throw new Error('Google Drive sign-in was cancelled.');
      this.driveConnected = isConnected();
      this.driveBackups = await listJSONBackups(this.driveFolder.trim() || 'HarishERP Invoices');
      this.driveMessage = this.driveBackups.length
        ? `${this.driveBackups.length} backup file(s) found.`
        : 'No JSON backups found in this Drive folder.';
    } catch (err: any) {
      this.driveMessage = err?.message || 'Could not list Google Drive backups.';
    } finally {
      this.driveRestoreBusy = false;
    }
  }

  async downloadDriveBackup(file: { id: string; name: string }): Promise<void> {
    this.driveRestoreBusy = true;
    this.driveMessage = '';
    try {
      const text = await downloadFileText(file.id);
      const url = URL.createObjectURL(new Blob([text], { type: 'application/json' }));
      const a = document.createElement('a');
      a.href = url;
      a.download = file.name;
      a.click();
      URL.revokeObjectURL(url);
      this.driveMessage = `Downloaded ${file.name}. Restore SQL .bak files with deployment\\scripts\\verify-backup.ps1; imported JSON data uses migration\\JsonImporter.`;
    } catch (err: any) {
      this.driveMessage = err?.message || 'Could not download this Drive backup.';
    } finally {
      this.driveRestoreBusy = false;
    }
  }

  async enableNotifications(): Promise<void> {
    this.notificationMessage = '';
    if (!this.notificationsSupported) {
      this.notificationMessage = 'This browser does not support push notifications.';
      return;
    }
    this.pushBusy = true;
    try {
      const permission = await Notification.requestPermission();
      if (permission !== 'granted') {
        this.notificationMessage = 'Notification permission was not granted.';
        return;
      }
      const { publicKey } = await firstValueFrom(this.notifications.vapidPublicKey());
      if (!publicKey) {
        this.notificationMessage = 'Push is not configured on the server yet (VAPID keys missing).';
        return;
      }
      const registration = await navigator.serviceWorker.ready;
      const existing = await registration.pushManager.getSubscription();
      const subscription = existing ?? await registration.pushManager.subscribe({
        userVisibleOnly: true,
        applicationServerKey: urlBase64ToUint8Array(publicKey)
      });
      const json = subscription.toJSON();
      const p256dh = json.keys?.['p256dh'] ?? '';
      const auth = json.keys?.['auth'] ?? '';
      if (!json.endpoint || !p256dh || !auth) {
        this.notificationMessage = 'This browser returned an incomplete push subscription.';
        return;
      }
      this.subscriptionId = (await firstValueFrom(this.notifications.registerSubscription({
        endpoint: json.endpoint,
        keys: { p256dh, auth }
      }))).id;
      this.subscriptionEndpoint = json.endpoint;
      this.pushEnabled = true;
      this.notificationMessage = 'Notifications are enabled on this device.';
      this.loadNotifications();
    } catch (err: any) {
      this.notificationMessage = err?.error?.error || 'Could not enable notifications on this device.';
    } finally {
      this.pushBusy = false;
    }
  }

  sendTestNotification(): void {
    this.notificationMessage = '';
    this.pushBusy = true;
    this.notifications.sendTest().subscribe({
      next: result => {
        this.pushBusy = false;
        this.notificationMessage = result.sent > 0
          ? `Test notification sent to ${result.sent} device${result.sent === 1 ? '' : 's'}.`
          : 'No device accepted the test notification.';
      },
      error: err => {
        this.pushBusy = false;
        this.notificationMessage = err?.status === 503
          ? 'No push channel is configured on the server (VAPID keys or ntfy topic missing).'
          : err?.error?.error || 'Could not send the test notification.';
      }
    });
  }

  async disableNotifications(): Promise<void> {
    this.notificationMessage = '';
    this.pushBusy = true;
    try {
      if (this.subscriptionId) {
        await firstValueFrom(this.notifications.removeSubscription(this.subscriptionId));
        this.subscriptionId = null;
      }
      const registration = await navigator.serviceWorker.ready;
      const subscription = await registration.pushManager.getSubscription();
      if (subscription) await subscription.unsubscribe();
      this.pushEnabled = false;
      this.subscriptionEndpoint = '';
      this.notificationMessage = 'Notifications are disabled on this device.';
    } catch {
      this.notificationMessage = 'Could not disable notifications on this device.';
    } finally {
      this.pushBusy = false;
    }
  }

  saveSalesman(removePin = false): void {
    if (!this.salesman) return;
    this.salesmanMessage = '';
    const pin = removePin ? '' : this.newPin.trim();
    if (!removePin && pin && !/^\d{4,10}$/.test(pin)) {
      this.salesmanMessage = 'PIN must be 4-10 digits.';
      return;
    }
    if (this.salesman?.pinSet && !this.currentPin) {
      this.salesmanMessage = 'Enter the current PIN to change these settings.';
      return;
    }
    const body: any = {
      lanEnabled: !!this.salesman.lanEnabled,
      businessName: this.salesman.businessName || ''
    };
    if (removePin || pin) body.pin = pin;
    if (this.currentPin) body.currentPin = this.currentPin;
    this.svc.saveSalesmanConfig(body).subscribe({
      next: () => {
        this.newPin = '';
        this.currentPin = '';
        this.salesmanMessage = 'Salesman settings saved.';
        this.loadSalesman();
      },
      error: err => this.salesmanMessage = err?.error?.error || err?.error?.code || 'Could not save salesman settings.'
    });
  }

  restoreBill(id: string): void {
    this.trashMessage = '';
    this.svc.restoreTrashedBill(id).subscribe({
      next: () => { this.trashMessage = 'Invoice restored.'; this.loadTrash(); },
      error: err => this.trashMessage = err?.error?.error || 'Could not restore invoice.'
    });
  }

  purgeBill(id: string): void {
    if (!confirm('Permanently delete this invoice? This cannot be undone.')) return;
    this.trashMessage = '';
    this.svc.purgeTrashedBill(id).subscribe({
      next: () => { this.trashMessage = 'Invoice deleted forever.'; this.loadTrash(); },
      error: err => this.trashMessage = err?.error?.error || 'Could not delete invoice.'
    });
  }

  private loadSalesman(): void {
    this.svc.getSalesmanConfig().subscribe({
      next: c => this.salesman = c,
      error: () => this.salesmanMessage = 'Could not load salesman settings.'
    });
  }

  private loadTrash(): void {
    this.svc.getTrash().subscribe({
      next: rows => this.trash = rows,
      error: () => this.trashMessage = 'Could not load trash.'
    });
  }

  private async loadNotifications(): Promise<void> {
    this.notifications.list().subscribe({
      next: rows => this.alerts = rows,
      error: () => { /* feed is optional */ }
    });
    this.notifications.ntfyStatus().subscribe({
      next: r => this.ntfyConfigured = !!r?.configured,
      error: () => { /* ntfy is optional */ }
    });
    if (!this.notificationsSupported) return;
    try {
      const registration = await navigator.serviceWorker.ready;
      const current = await registration.pushManager.getSubscription();
      this.subscriptionEndpoint = current?.endpoint ?? '';
    } catch {
      return;
    }
    this.notifications.subscriptions().subscribe({
      next: (rows: PushSubscriptionItem[]) => {
        const known = rows.find(r => r.endpoint === this.subscriptionEndpoint);
        this.subscriptionId = known?.id ?? null;
        this.pushEnabled = !!known;
      },
      error: () => { /* permission or server not ready */ }
    });
  }
}
