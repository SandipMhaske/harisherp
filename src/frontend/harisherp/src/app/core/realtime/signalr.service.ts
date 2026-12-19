import { Injectable } from '@angular/core';
import * as signalR from '@microsoft/signalr';
import { AuthService } from '../auth/auth.service';

@Injectable({ providedIn: 'root' })
export class SignalrService {
  private connection: signalR.HubConnection | null = null;
  private started: Promise<void> | null = null;

  constructor(private auth: AuthService) {}

  private ensure(): signalR.HubConnection {
    if (!this.connection) {
      this.connection = new signalR.HubConnectionBuilder()
        .withUrl('/hubs/erp', { withCredentials: true })
        .withAutomaticReconnect()
        .build();
    }
    return this.connection;
  }

  start(): void {
    const connection = this.ensure();
    if (!this.auth.isAuthenticated() || connection.state !== signalR.HubConnectionState.Disconnected) return;
    this.started = connection.start().catch(err => console.error('SignalR error', err));
  }

  on(event: string, cb: (...args: any[]) => void): void {
    this.ensure().on(event, cb);
  }

  off(event: string, cb: (...args: any[]) => void): void {
    this.connection?.off(event, cb);
  }

  private async join(group: 'Desk' | 'Salesman'): Promise<void> {
    this.start();
    if (!this.auth.isAuthenticated()) return;
    await this.started;
    if (this.connection?.state === signalR.HubConnectionState.Connected)
      await this.connection.invoke(`Join${group}`);
  }

  async joinDesk(): Promise<void> { await this.join('Desk'); }
  async joinSalesman(): Promise<void> { await this.join('Salesman'); }
}
