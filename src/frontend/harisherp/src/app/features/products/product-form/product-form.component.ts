import { Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ProductsService } from '../products.service';

@Component({
  selector: 'app-product-form',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  templateUrl: './product-form.component.html'
})
export class ProductFormComponent {
  name = ''; hsn = ''; rate = 0; taxPercent = 18; stock = 0; unit = 'Nos';
  expiryTracking = 'none'; shelfLifeDays = 0; warningDays = 30; minSaleableDays = 0;
  hsnHint = '';
  error = '';
  saving = false;
  constructor(private svc: ProductsService, private router: Router) {}
  suggestRate(): void {
    const code = this.hsn.trim();
    if (!code) { this.hsnHint = ''; return; }
    this.svc.hsnRate(code).subscribe({
      next: r => {
        if (r?.rate == null) { this.hsnHint = ''; return; }
        this.taxPercent = r.rate;
        this.hsnHint = `${r.matchedCode}: ${r.label} - ${r.rate}%`;
      },
      error: () => this.hsnHint = ''
    });
  }
  submit(): void {
    this.error = '';
    const name = this.name.trim();
    if (!name) { this.error = 'Item name is required.'; return; }
    if (Number(this.rate) < 0 || Number(this.taxPercent) < 0 || Number(this.stock) < 0) { this.error = 'Rate, tax, and stock cannot be negative.'; return; }
    if (Number(this.shelfLifeDays) < 0 || Number(this.warningDays) < 0 || Number(this.minSaleableDays) < 0) { this.error = 'Expiry days cannot be negative.'; return; }
    this.saving = true;
    this.svc.create({
      name, hsn: this.hsn.trim(), rate: Number(this.rate), taxPercent: Number(this.taxPercent), stock: Number(this.stock), unit: this.unit.trim() || 'Nos',
      expiryTracking: this.expiryTracking, shelfLifeDays: Number(this.shelfLifeDays),
      warningDays: Number(this.warningDays), minSaleableDays: Number(this.minSaleableDays)
    }).subscribe({
      next: () => { this.saving = false; this.router.navigate(['/products']); },
      error: (e: any) => { this.saving = false; this.error = e?.error?.error || e?.message || 'Could not save item.'; }
    });
  }
}