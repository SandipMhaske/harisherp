import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ClientsService } from '../clients.service';
import { ReferenceService, StateRef } from '../../../core/reference/reference.service';

@Component({
  selector: 'app-client-form',
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  templateUrl: './client-form.component.html'
})
export class ClientFormComponent implements OnInit {
  name = ''; phone = ''; gstin = ''; state = ''; city = '';
  group = 'Other';
  groups = ['Retailer', 'Wholesaler', 'Dealer', 'Distributor', 'Direct Customer', 'Other'];
  states: StateRef[] = [];
  error = '';
  saving = false;
  constructor(private svc: ClientsService, private router: Router, private refs: ReferenceService) {}
  ngOnInit(): void { this.refs.states().subscribe({ next: r => this.states = r, error: () => { /* state list optional */ } }); }
  submit(): void {
    this.error = '';
    const name = this.name.trim();
    if (!name) { this.error = 'Customer name is required.'; return; }
    this.saving = true;
    this.svc.create({ name, phone: this.phone.trim(), gstin: this.gstin.trim(), state: this.state, city: this.city.trim(), group: this.group }).subscribe({
      next: () => { this.saving = false; this.router.navigate(['/clients']); },
      error: (e: any) => { this.saving = false; this.error = e?.error?.error || e?.message || 'Could not save customer.'; }
    });
  }
}
