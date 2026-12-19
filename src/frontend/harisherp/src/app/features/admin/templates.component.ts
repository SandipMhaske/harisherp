import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';

@Component({
  selector: 'app-templates',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './templates.component.html'
})
export class TemplatesComponent implements OnInit {
  rows: any[] = []; name=''; content=''; isDefault=false; message=''; error='';
  constructor(private http: HttpClient) {}
  ngOnInit(): void { this.load(); }
  load(): void { this.http.get<any[]>('/api/templates').subscribe({ next: r => this.rows = r, error: () => this.error='Could not load.' }); }
  create(): void {
    this.message=''; this.error='';
    const name = this.name.trim();
    if (!name) { this.error='Template name is required.'; return; }
    this.http.post<any>('/api/templates', { name, content: this.content, isDefault: this.isDefault }).subscribe({
      next: () => { this.name=''; this.content=''; this.isDefault=false; this.message='Added.'; this.load(); }, error: (e: any) => this.error = e?.error?.error || 'Could not add template.' });
  }
  remove(t: any): void { if (!confirm(`Delete ${t.name}?`)) return; this.http.delete(`/api/templates/${t.id}`).subscribe({ next: () => { this.message='Deleted.'; this.load(); }, error: () => this.error='Could not delete.' }); }
}
