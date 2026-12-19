import { CommonModule } from '@angular/common';
import { Component, EventEmitter, Input, OnInit, Output } from '@angular/core';
import { AttachmentsService } from './attachments.service';

export const ATTACHMENT_MAX_BYTES = 5 * 1024 * 1024;

/** Paperclip for one invoice or expense: attach, open, replace or remove its single file. */
@Component({
  selector: 'app-attachments',
  standalone: true,
  imports: [CommonModule],
  template: `
    @if (attachment) {
      <button type="button" class="link" (click)="open()" [title]="'Open ' + attachment.fileName">📎 {{ attachment.fileName }}</button>
      <button type="button" class="link" (click)="picker.click()">Replace</button>
      <button type="button" class="link" (click)="remove()">Remove</button>
    } @else {
      <button type="button" class="link" (click)="picker.click()">📎 Attach</button>
    }
    <input #picker type="file" hidden accept="image/jpeg,image/png,image/webp,application/pdf" (change)="pick($event)" />
    @if (error) { <span class="muted">{{ error }}</span> }
  `,
  styles: [':host { display: inline-flex; gap: 8px; align-items: center; flex-wrap: wrap; }']
})
export class AttachmentsComponent implements OnInit {
  @Input({ required: true }) ownerType!: 'invoice' | 'expense';
  @Input({ required: true }) ownerId!: string;
  @Output() changed = new EventEmitter<void>();

  attachment: any = null;
  error = '';

  constructor(private svc: AttachmentsService) {}

  ngOnInit(): void {
    this.svc.get(this.ownerType, this.ownerId).subscribe({
      next: a => this.attachment = a,
      error: () => { /* the attach button still works */ }
    });
  }

  pick(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file) return;
    this.error = '';
    if (file.size > ATTACHMENT_MAX_BYTES) { this.error = 'File must be 5 MB or smaller.'; return; }
    this.svc.upload(this.ownerType, this.ownerId, file).subscribe({
      next: a => { this.attachment = a; this.changed.emit(); },
      error: (e: any) => this.error = e?.error?.error || 'Could not upload the file.'
    });
  }

  open(): void {
    if (!this.attachment) return;
    this.svc.download(this.attachment.id).subscribe({
      next: (blob: Blob) => {
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = this.attachment.fileName;
        a.click();
        URL.revokeObjectURL(url);
      },
      error: () => this.error = 'Could not open the file.'
    });
  }

  remove(): void {
    if (!this.attachment || !confirm(`Remove "${this.attachment.fileName}"?`)) return;
    this.svc.remove(this.attachment.id).subscribe({
      next: () => { this.attachment = null; this.changed.emit(); },
      error: () => this.error = 'Could not remove the file.'
    });
  }
}
