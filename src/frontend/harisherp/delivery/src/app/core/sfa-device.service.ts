import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class DeliveryDeviceService {
  private key = 'Delivery_device_id';
  get id(): string {
    let v = localStorage.getItem(this.key);
    if (!v) { v = (crypto.randomUUID ? crypto.randomUUID() : 'dev-' + Date.now() + '-' + Math.random().toString(36).slice(2)); localStorage.setItem(this.key, v); }
    return v;
  }
  get name(): string { return navigator.userAgent.slice(0, 80); }
}

