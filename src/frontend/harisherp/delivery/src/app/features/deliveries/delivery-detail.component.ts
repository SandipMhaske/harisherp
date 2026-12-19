import { Component, OnDestroy, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { DeliveryApiService } from '../delivery-api.service';

@Component({
  selector: 'app-delivery-detail', standalone: true, imports: [CommonModule, FormsModule, RouterLink],
  template: `
  <div class="page" *ngIf="d; else loading">
    <div class="page-head"><h1>{{d.clientName || 'Delivery'}}</h1><p>{{d.invoiceNumber || d.id}}</p></div>
    <div *ngIf="msg" class="msg ok">{{msg}}</div>
    <div *ngIf="err" class="msg error">{{err}}</div>
    <div class="card">
      <div class="row" style="display:block">
        <div class="row-sub">Status</div><div class="row-title"><span class="badge" [class.ok]="d.status==='delivered'||d.status==='closed'" [class.bad]="d.status==='failed'||d.status==='returned'" [class.warn]="!['delivered','closed','failed','returned'].includes(d.status)">{{d.status}}</span></div>
        <div class="row-sub" style="margin-top:8px">Address</div><div>{{d.deliveryAddress || '-'}}</div>
        <div class="row-sub" style="margin-top:8px">Phone</div><div><a *ngIf="d.clientPhone" [href]="'tel:'+d.clientPhone">{{d.clientPhone}}</a><span *ngIf="!d.clientPhone">-</span></div>
        <div class="row-sub" style="margin-top:8px">Amount</div><div>Rs {{d.totalAmount | number:'1.2-2'}}</div>
      </div>
    </div>

    <div class="card">
      <div class="card-head"><h2>Update status</h2></div>
      <div class="actions" style="flex-wrap:wrap">
        <button class="btn" (click)="setStatus('picked-up')">Picked up</button>
        <button class="btn" (click)="setStatus('out-for-delivery')">Out for delivery</button>
        <button class="btn" (click)="setStatus('arrived')">Arrived</button>
        <button class="btn warn" (click)="setStatus('failed')">Failed</button>
      </div>
      <div class="field" style="margin-top:10px"><label>Failure reason (if failed)</label><input [(ngModel)]="failureReason" placeholder="Reason" /></div>
    </div>

    <div class="card">
      <div class="card-head"><h2>Proof / complete</h2></div>
      <div class="form-grid">
        <div class="field"><label>Recipient name</label><input [(ngModel)]="recipientName" /></div>
        <div class="field"><label>Collected amount</label><input type="number" [(ngModel)]="collectedAmount" /></div>
        <div class="field"><label>Payment mode</label><select [(ngModel)]="paymentMode"><option value="">Select</option><option>cash</option><option>upi</option><option>card</option><option>bank</option><option>prepaid</option></select></div>
        <div class="field"><label>Proof note</label><input [(ngModel)]="proofNote" /></div>
      </div>
      <div class="field" style="margin-top:10px">
        <label>POD photo</label>
        <input type="file" accept="image/*" capture="environment" (change)="onProofSelected($event)" />
        <div *ngIf="proofUrl" style="margin-top:8px"><img [src]="proofUrl" alt="Proof of delivery" style="max-width:100%;border-radius:8px" /></div>
        <div class="row-sub" *ngIf="!proofUrl">Attach a photo of the signed receipt or delivered goods.</div>
      </div>
      <div class="field" style="margin-top:10px">
        <label>Customer signature</label>
        <canvas id="pod-signature" width="600" height="180"
                style="width:100%;max-width:600px;height:auto;background:#fff;border:1px dashed #cbd5e1;border-radius:8px;touch-action:none"></canvas>
        <div class="actions" style="margin-top:8px;flex-wrap:wrap">
          <button class="btn" type="button" (click)="clearSignature()">Clear</button>
          <button class="btn" type="button" (click)="saveSignature()">Save signature</button>
        </div>
        <div *ngIf="signatureUrl" style="margin-top:8px">
          <img [src]="signatureUrl" alt="Saved customer signature" style="max-width:100%;border-radius:8px;background:#fff" />
        </div>
        <div class="row-sub">Sign on the pad, then save. The signature is stored separately from the POD photo.</div>
      </div>
      <div class="actions" style="margin-top:10px;flex-wrap:wrap">
        <button class="btn" (click)="generateOtp()">Generate OTP</button>
        <input [(ngModel)]="otp" placeholder="Enter OTP" style="max-width:140px" />
        <button class="btn" (click)="verifyOtp()">Verify OTP</button>
      </div>
      <div class="row-sub" *ngIf="generatedOtp" style="margin-top:8px">Manual OTP (SMS not sent/configured): <b>{{generatedOtp}}</b></div>
      <div class="actions" style="margin-top:12px;flex-wrap:wrap">
        <button class="btn" type="button" (click)="toggleTracking()">{{ tracking ? 'Stop live tracking' : 'Start live tracking' }}</button>
        <span class="row-sub" *ngIf="tracking">Sharing location: {{ lastPing || '' }}</span>
      </div>
      <div class="actions" style="margin-top:12px">
        <button class="btn primary" (click)="complete()">Mark delivered</button>
      </div>
    </div>
    <a routerLink="/deliveries" class="btn">Back</a>
  </div>
  <ng-template #loading><div class="page"><div class="empty">Loading...</div></div></ng-template>`
})
export class DeliveryDetailComponent implements OnInit, OnDestroy {
  d: any; err=''; msg=''; failureReason=''; recipientName=''; collectedAmount=0; paymentMode=''; proofNote=''; otp=''; generatedOtp='';
  proofUrl = '';
  private proofObjectUrl = '';
  signatureUrl = '';
  private signatureObjectUrl = '';
  private sigCtx: CanvasRenderingContext2D | null = null;
  private sigInk = false;
  tracking = false;
  lastPing = '';
  private watchId: number | null = null;
  constructor(private route: ActivatedRoute, private api: DeliveryApiService) {}
  ngOnInit() { this.load(); }
  ngOnDestroy() { this.stopTracking(); }
  load() { const id = this.route.snapshot.paramMap.get('id')!; this.api.getDelivery(id).subscribe({ next: (r:any) => { this.d=r; this.collectedAmount=r.collectedAmount||r.totalAmount||0; this.paymentMode=r.paymentMode||''; this.recipientName=r.recipientName||''; this.proofNote=r.proofNote||''; this.failureReason=r.failureReason||''; this.loadProof(); this.loadSignature(); setTimeout(() => this.initSignature(), 0); }, error: (e:any) => this.err=e?.error?.error||e?.message||'Failed to load.' }); }
  private loadProof() {
    this.api.getProof(this.d.id).subscribe({
      next: (a:any) => { if (!a?.id) { this.clearProof(); return; } this.api.proofFile(a.id).subscribe({ next: (b:Blob) => this.setProofUrl(URL.createObjectURL(b)), error: () => { this.err = 'Could not load proof photo.'; } }); },
      error: () => { this.err = 'Could not load proof photo.'; }
    });
  }
  private setProofUrl(url: string) {
    if (this.proofObjectUrl) URL.revokeObjectURL(this.proofObjectUrl);
    this.proofObjectUrl = url;
    this.proofUrl = url;
  }
  private clearProof() { if (this.proofObjectUrl) URL.revokeObjectURL(this.proofObjectUrl); this.proofObjectUrl = ''; this.proofUrl = ''; }
  onProofSelected(event: Event) {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    if (!file) return;
    this.err=''; this.msg='';
    this.api.uploadProof(this.d.id, file).subscribe({
      next: () => { this.msg='Proof photo uploaded.'; this.loadProof(); input.value=''; },
      error: (e:any) => this.err=e?.error?.error||e?.message||'Upload failed.'
    });
  }
  private loadSignature() {
    this.api.getSignature(this.d.id).subscribe({
      next: (a:any) => { if (!a?.id) { this.clearSignatureUrl(); return; } this.api.proofFile(a.id).subscribe({ next: (b:Blob) => this.setSignatureUrl(URL.createObjectURL(b)), error: () => { this.err = 'Could not load signature.'; } }); },
      error: () => { this.err = 'Could not load signature.'; }
    });
  }
  private setSignatureUrl(url: string) {
    if (this.signatureObjectUrl) URL.revokeObjectURL(this.signatureObjectUrl);
    this.signatureObjectUrl = url;
    this.signatureUrl = url;
  }
  private clearSignatureUrl() { if (this.signatureObjectUrl) URL.revokeObjectURL(this.signatureObjectUrl); this.signatureObjectUrl = ''; this.signatureUrl = ''; }
  private initSignature() {
    const canvas = document.getElementById('pod-signature') as HTMLCanvasElement | null;
    if (!canvas) return;
    const ctx = canvas.getContext('2d');
    if (!ctx) return;
    ctx.lineWidth = 3; ctx.lineCap = 'round'; ctx.strokeStyle = '#0f172a';
    this.sigCtx = ctx;
    this.sigInk = false;
    let drawing = false;
    const point = (e: PointerEvent) => {
      const r = canvas.getBoundingClientRect();
      return { x: (e.clientX - r.left) * (canvas.width / r.width), y: (e.clientY - r.top) * (canvas.height / r.height) };
    };
    canvas.onpointerdown = (e) => {
      drawing = true; this.sigInk = true;
      canvas.setPointerCapture(e.pointerId);
      const p = point(e); ctx.beginPath(); ctx.moveTo(p.x, p.y); ctx.lineTo(p.x, p.y); ctx.stroke();
    };
    canvas.onpointermove = (e) => { if (!drawing) return; const p = point(e); ctx.lineTo(p.x, p.y); ctx.stroke(); };
    canvas.onpointerup = () => { drawing = false; };
    canvas.onpointercancel = () => { drawing = false; };
    canvas.onpointerleave = () => { drawing = false; };
  }
  clearSignature() {
    const canvas = document.getElementById('pod-signature') as HTMLCanvasElement | null;
    if (canvas && this.sigCtx) this.sigCtx.clearRect(0, 0, canvas.width, canvas.height);
    this.sigInk = false;
  }
  saveSignature() {
    const canvas = document.getElementById('pod-signature') as HTMLCanvasElement | null;
    if (!canvas || !this.sigInk) { this.err='Sign on the pad first.'; return; }
    this.err=''; this.msg='';
    canvas.toBlob(blob => {
      if (!blob) { this.err='Could not read the signature.'; return; }
      this.api.uploadSignature(this.d.id, new File([blob], 'pod-signature.png', { type: 'image/png' })).subscribe({
        next: () => { this.msg='Signature saved.'; this.loadSignature(); },
        error: (e:any) => this.err=e?.error?.error||e?.message||'Signature upload failed.'
      });
    }, 'image/png');
  }
  setStatus(status: string) { this.err=''; this.msg=''; this.api.updateDelivery(this.d.id, { status, failureReason: this.failureReason || null }).subscribe({ next: (r:any) => { this.d=r; this.msg='Status updated.'; }, error: (e:any) => this.err=e?.error?.error||e?.message||'Update failed.' }); }
  generateOtp() {
    this.err=''; this.generatedOtp='';
    this.api.generateOtp(this.d.id).subscribe({
      next: (r:any) => {
        this.generatedOtp = r.otp || '';
        this.msg = r.delivery === 'sms' ? 'OTP sent by SMS.' : (r.delivery === 'sms-failed' ? ('SMS failed - share code manually: ' + r.otp) : ('OTP (no SMS configured): ' + r.otp));
      },
      error: (e:any) => this.err=e?.error?.error||e?.message||'OTP failed.'
    });
  }
  verifyOtp() { this.err=''; this.api.verifyOtp(this.d.id, this.otp).subscribe({ next: () => { this.msg='OTP verified.'; this.d.otpVerified=true; }, error: (e:any) => this.err=e?.error?.error||e?.message||'OTP verify failed.' }); }
  complete() {
    this.err=''; this.msg='';
    const body: any = { status:'delivered', recipientName:this.recipientName, proofNote:this.proofNote, paymentMode:this.paymentMode, collectedAmount:Number(this.collectedAmount||0), paymentOutcome: Number(this.collectedAmount||0) >= Number(this.d.totalAmount||0) ? 'paid' : 'partial' };
    if (navigator.geolocation) {
      navigator.geolocation.getCurrentPosition(pos => { body.deliveryLat = pos.coords.latitude; body.deliveryLng = pos.coords.longitude; this.save(body); }, () => this.save(body), { enableHighAccuracy: true, timeout: 5000 });
    } else this.save(body);
  }
  save(body: any) { this.api.updateDelivery(this.d.id, body).subscribe({ next: (r:any) => { this.d=r; this.msg='Delivery completed.'; }, error: (e:any) => this.err=e?.error?.error||e?.message||'Complete failed.' }); }

  toggleTracking() { this.tracking ? this.stopTracking() : this.startTracking(); }
  private startTracking() {
    if (!navigator.geolocation) { this.err = 'Geolocation not supported on this device.'; return; }
    this.err = ''; this.msg = '';
    this.watchId = navigator.geolocation.watchPosition(pos => {
      this.tracking = true;
      this.api.reportLocation(this.d.id, pos.coords.latitude, pos.coords.longitude).subscribe({
        next: () => this.lastPing = new Date().toLocaleTimeString(),
        error: () => { /* best effort; next ping retries */ }
      });
    }, e => { this.err = e?.message || 'Location unavailable.'; this.stopTracking(); }, { enableHighAccuracy: true, maximumAge: 10000, timeout: 15000 });
    this.tracking = true;
  }
  private stopTracking() {
    if (this.watchId !== null && navigator.geolocation) navigator.geolocation.clearWatch(this.watchId);
    this.watchId = null; this.tracking = false;
  }
}
