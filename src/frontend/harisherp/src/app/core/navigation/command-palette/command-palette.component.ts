import { CommonModule } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, ElementRef, HostListener, OnDestroy, ViewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { Subject, forkJoin, of } from 'rxjs';
import { catchError, debounceTime, map, switchMap, takeUntil } from 'rxjs/operators';
import { AuthService } from '../../auth/auth.service';
import { NavGroup, visibleNavGroups } from '../nav.config';
import { CommandItem, searchPages } from './command-search';

@Component({
  selector: 'app-command-palette',
  standalone: true,
  imports: [CommonModule, FormsModule],
  templateUrl: './command-palette.component.html',
  styleUrl: './command-palette.component.css'
})
export class CommandPaletteComponent implements OnDestroy {
  @ViewChild('box') box?: ElementRef<HTMLInputElement>;

  open = false;
  query = '';
  active = 0;
  pageResults: CommandItem[] = [];
  entityResults: CommandItem[] = [];

  private readonly groups: NavGroup[];
  private readonly typed$ = new Subject<string>();
  private readonly destroy$ = new Subject<void>();

  constructor(private router: Router, private http: HttpClient, auth: AuthService) {
    this.groups = visibleNavGroups(auth.role);
    this.typed$.pipe(
      debounceTime(200),
      switchMap(q => q.trim().length < 2 ? of([]) : this.lookup(q)),
      takeUntil(this.destroy$)
    ).subscribe(items => { this.entityResults = items; this.active = 0; });
  }

  get results(): CommandItem[] { return [...this.pageResults, ...this.entityResults]; }

  ngOnDestroy(): void {
    this.destroy$.next();
    this.destroy$.complete();
  }

  toggle(): void { this.open ? this.hide() : this.show(); }

  show(): void {
    this.open = true;
    this.query = '';
    this.pageResults = searchPages(this.groups, '');
    this.entityResults = [];
    this.active = 0;
    setTimeout(() => this.box?.nativeElement.focus());
  }

  hide(): void {
    this.open = false;
    this.query = '';
    this.typed$.next('');
  }

  onQuery(value: string): void {
    this.query = value;
    this.pageResults = searchPages(this.groups, value);
    this.entityResults = [];
    this.active = 0;
    this.typed$.next(value);
  }

  onKeydown(event: KeyboardEvent): void {
    const last = this.results.length - 1;
    switch (event.key) {
      case 'ArrowDown':
        event.preventDefault();
        this.active = this.active >= last ? 0 : this.active + 1;
        break;
      case 'ArrowUp':
        event.preventDefault();
        this.active = this.active <= 0 ? Math.max(0, last) : this.active - 1;
        break;
      case 'Enter':
        event.preventDefault();
        this.go(this.results[this.active]);
        break;
      case 'Escape':
        event.preventDefault();
        this.hide();
        break;
    }
  }

  @HostListener('window:keydown', ['$event'])
  onWindowKeydown(event: KeyboardEvent): void {
    if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k') {
      event.preventDefault();
      this.toggle();
    } else if (event.key === 'Escape' && this.open) {
      this.hide();
    }
  }

  go(item: CommandItem | undefined): void {
    if (!item) return;
    this.hide();
    this.router.navigateByUrl(item.route);
  }

  private lookup(q: string) {
    const params = { search: q, pageSize: '5' };
    const empty = { items: [] };
    return forkJoin({
      clients: this.http.get<any>('/api/clients', { params }).pipe(catchError(() => of(empty))),
      products: this.http.get<any>('/api/products', { params }).pipe(catchError(() => of(empty))),
      bills: this.http.get<any>('/api/bills', { params }).pipe(catchError(() => of(empty)))
    }).pipe(map(({ clients, products, bills }) => [
      ...(clients?.items ?? []).map((c: any): CommandItem => ({
        label: c.name, hint: [c.phone, c.city].filter(Boolean).join(' · ') || 'Client',
        route: `/clients?q=${encodeURIComponent(c.name ?? '')}`, group: 'Clients'
      })),
      ...(products?.items ?? []).map((p: any): CommandItem => ({
        label: p.name, hint: [p.hsn, p.unit].filter(Boolean).join(' · ') || 'Product',
        route: `/products?q=${encodeURIComponent(p.name ?? '')}`, group: 'Products'
      })),
      ...(bills?.items ?? []).map((b: any): CommandItem => ({
        label: b.invoiceNumber, hint: b.clientName || 'Invoice',
        route: `/invoices?search=${encodeURIComponent(b.invoiceNumber ?? '')}`, group: 'Invoices'
      }))
    ]));
  }
}
