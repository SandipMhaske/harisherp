import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient } from '@angular/common/http';

@Component({
  selector: 'app-system-admin',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './system-admin.component.html'
})
export class SystemAdminComponent implements OnInit {
  version: any = null; config: any = null; control: any = null; backupResult: any = null; error = ''; message = '';
  constructor(private http: HttpClient) {}
  ngOnInit(): void {
    this.http.get<any>('/api/version').subscribe({ next: r => this.version = r, error: () => { this.error = 'Could not load version info.'; } });
    this.http.get<any>('/api/config/effective').subscribe({ next: r => this.config = r, error: (e: any) => this.config = { error: e?.error?.error || 'unavailable', code: e?.error?.code } });
    this.http.get<any>('/api/control-panel/status').subscribe({ next: r => this.control = r, error: () => { this.error = 'Could not load control panel status.'; } });
  }
  backup(): void { this.message=''; this.error=''; this.http.post<any>('/api/control-panel/backup', {}).subscribe({ next: r => { this.backupResult=r; this.message='Backup requested.'; }, error: (e: any) => { this.backupResult=e?.error; this.error = e?.error?.message || e?.error?.error || `Backup not implemented (${e.status}).`; } }); }
}
