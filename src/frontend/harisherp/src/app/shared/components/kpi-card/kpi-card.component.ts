import { Component, Input } from '@angular/core';

@Component({
  selector: 'app-kpi-card',
  standalone: true,
  template: `
    <div class="stat" [class.stat-warn]="tone === 'warn'" [class.stat-ok]="tone === 'ok'" [class.stat-bad]="tone === 'bad'">
      <div class="label">{{ label }}</div>
      <div class="value">{{ value }}</div>
      @if (hint) { <div class="hint">{{ hint }}</div> }
    </div>`
})
export class KpiCardComponent {
  @Input() label = '';
  @Input() value: string | number = '';
  @Input() hint = '';
  @Input() tone: 'default' | 'warn' | 'ok' | 'bad' = 'default';
}
