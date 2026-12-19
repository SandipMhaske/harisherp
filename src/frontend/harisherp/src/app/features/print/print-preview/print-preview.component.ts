import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';

@Component({
  selector: 'app-print-preview',
  standalone: true,
  imports: [CommonModule, RouterLink],
  templateUrl: './print-preview.component.html'
})
export class PrintPreviewComponent implements OnInit {
  // Invoice print is the only document renderer; reuse it instead of duplicating one here.
  constructor(private route: ActivatedRoute, private router: Router) {}

  ngOnInit(): void {
    const id = this.route.snapshot.queryParamMap.get('id');
    if (id) void this.router.navigate(['/invoices/print'], { queryParams: { id } });
  }
}
