import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient } from '@angular/common/http';

@Component({
  selector: 'app-print-presets',
  standalone: true,
  imports: [CommonModule],
  template: `
    <div class="page">
      <div class="page-head"><h2>Print presets</h2><span class="muted">GET /api/print-settings/presets</span></div>
      @if (error) { <p class="message error">{{ error }}</p> }
      <div class="card"><pre style="overflow:auto;max-height:70vh">{{ data | json }}</pre></div>
    </div>`
})
export class PrintPresetsComponent implements OnInit {
  data: any = null; error = '';
  constructor(private http: HttpClient) {}
  ngOnInit(): void { this.http.get<any>('/api/print-settings/presets').subscribe({ next: d => this.data = d, error: () => this.error = 'Could not load presets.' }); }
}
