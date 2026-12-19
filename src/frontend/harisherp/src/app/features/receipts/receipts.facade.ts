import { Injectable } from '@angular/core';
import { BehaviorSubject, Observable, map, tap } from 'rxjs';
import { InvoicesService } from '../invoices/invoices.service';
import { ReceiptsService } from './receipts.service';
import { BillOption, CreateReceiptRequest, CreateReceiptResult, PagedResult, ReceiptDto } from './receipts.models';

@Injectable({ providedIn: 'root' })
export class ReceiptsFacade {
  private readonly receiptsSubject = new BehaviorSubject<PagedResult<ReceiptDto> | null>(null);
  readonly receipts$ = this.receiptsSubject.asObservable();

  constructor(private receipts: ReceiptsService, private invoices: InvoicesService) {}

  load(): void {
    this.receipts.list().subscribe(result => this.receiptsSubject.next(result));
  }

  bills(): Observable<BillOption[]> {
    return this.invoices.list(1, 200).pipe(map(result => (result?.items ?? []) as BillOption[]));
  }

  create(payload: CreateReceiptRequest): Observable<CreateReceiptResult> {
    return this.receipts.create(payload).pipe(tap(() => this.load()));
  }
}
