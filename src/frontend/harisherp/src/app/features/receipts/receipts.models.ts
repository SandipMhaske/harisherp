export interface ReceiptDto {
  id: string;
  date: string;
  receiptNo: string;
  clientName: string;
  clientAddress: string;
  amount: number;
  paymentMode: string;
  referenceNo: string;
  againstInvoice: string | null;
  invoiceId: string | null;
  billId: string | null;
  note: string;
  currency: string;
  source: string;
}

export interface PagedResult<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface CreateReceiptRequest {
  date?: string;
  clientName?: string;
  amount: number;
  paymentMode?: string;
  referenceNo?: string;
  note?: string;
  invoiceId?: string;
}

export type CreateReceiptResult = ReceiptDto | { offline: true };

export interface BillOption {
  id: string;
  invoiceNumber: string;
  clientName: string;
  total: number;
  paidAmount: number;
}
