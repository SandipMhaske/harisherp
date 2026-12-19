import { HttpClient } from '@angular/common/http';
import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class InventoryService {
  constructor(private http: HttpClient) {}

  branches() { return this.http.get<any[]>('/api/branches'); }

  godowns(branchId?: string) { return this.http.get<any[]>(`/api/godowns${branchId ? '?branchId=' + branchId : ''}`); }
  createGodown(payload: any) { return this.http.post<any>('/api/godowns', payload); }
  removeGodown(id: string) { return this.http.delete(`/api/godowns/${id}`); }

  godownStock(filters: { godownId?: string; branchId?: string } = {}) {
    const p = new URLSearchParams();
    if (filters.godownId) p.set('godownId', filters.godownId);
    if (filters.branchId) p.set('branchId', filters.branchId);
    const q = p.toString();
    return this.http.get<any[]>(`/api/godown-stock${q ? '?' + q : ''}`);
  }
  setGodownStock(payload: any) { return this.http.post<any>('/api/godown-stock', payload); }

  stockMoves(branchId?: string) { return this.http.get<any[]>(`/api/stock-moves${branchId ? '?branchId=' + branchId : ''}`); }
  createStockMove(payload: any) { return this.http.post<any>('/api/stock-moves', payload); }

  reorderSuggestions() { return this.http.get<any[]>('/api/reports/reorder-suggestions'); }
  createReorder(productId: string) { return this.http.post<any>('/api/purchase-orders/reorder', { productId }); }
}
