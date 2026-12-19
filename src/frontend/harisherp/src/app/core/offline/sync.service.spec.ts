import { of, throwError } from 'rxjs';
import { SyncService } from './sync.service';

describe('SyncService', () => {
  beforeEach(() => {
    Object.defineProperty(window.navigator, 'onLine', { configurable: true, get: () => true });
  });

  function setup(op: any, post: jasmine.Spy, put?: jasmine.Spy) {
    const ops = Array.isArray(op) ? op : [op];
    const removed: any[] = [];
    const offline: any = {
      getAll: async () => ops,
      remove: async (_store: string, id: any) => { removed.push(id); }
    };
    return { svc: new SyncService({ post, put } as any, offline), removed };
  }

  it('removes a successfully posted op so it is not replayed', async () => {
    const post = jasmine.createSpy('post').and.returnValue(of({}));
    const { svc, removed } = setup({ id: 1, type: 'CREATE_CLIENT', payload: {} }, post);
    expect(await svc.sync()).toBe(1);
    expect(post).toHaveBeenCalledWith('/api/clients', {});
    expect(removed).toEqual([1]);
  });

  it('drops a 409 conflict and continues', async () => {
    const post = jasmine.createSpy('post').and.returnValue(throwError(() => ({ status: 409 })));
    const { svc, removed } = setup({ id: 2, type: 'CREATE_PRODUCT', payload: {} }, post);
    expect(await svc.sync()).toBe(1);
    expect(removed).toEqual([2]);
  });

  it('keeps an op queued on a server error', async () => {
    const post = jasmine.createSpy('post').and.returnValue(throwError(() => ({ status: 500 })));
    const { svc, removed } = setup({ id: 3, type: 'CREATE_EXPENSE', payload: {} }, post);
    expect(await svc.sync()).toBe(0);
    expect(removed).toEqual([]);
  });

  it('replays a queued receipt with its saved idempotency key', async () => {
    const post = jasmine.createSpy('post').and.returnValue(of({}));
    const headers = { 'Idempotency-Key': 'key-1' };
    const { svc, removed } = setup({ id: 6, type: 'CREATE_RECEIPT', payload: { amount: 100 }, headers }, post);
    expect(await svc.sync()).toBe(1);
    expect(post).toHaveBeenCalledWith('/api/receipts', { amount: 100 }, { headers });
    expect(removed).toEqual([6]);
  });

  it('replays a queued purchase with its saved idempotency key', async () => {
    const post = jasmine.createSpy('post').and.returnValue(of({}));
    const headers = { 'Idempotency-Key': 'key-purchase' };
    const { svc, removed } = setup({ id: 4, type: 'CREATE_PURCHASE', payload: { supplierName: 'Acme' }, headers }, post);
    expect(await svc.sync()).toBe(1);
    expect(post).toHaveBeenCalledWith('/api/purchases', { supplierName: 'Acme' }, { headers });
    expect(removed).toEqual([4]);
  });

  it('generates a key for financial ops queued before keys were introduced', async () => {
    const post = jasmine.createSpy('post').and.returnValue(of({}));
    const { svc } = setup({ id: 7, type: 'CREATE_EXPENSE', payload: { amount: 10 } }, post);
    expect(await svc.sync()).toBe(1);
    const headers = post.calls.mostRecent().args[2].headers;
    expect(headers['Idempotency-Key']).toMatch(/^[0-9a-f-]{36}$/);
  });

  it('replays a queued delivery with its saved idempotency key', async () => {
    const post = jasmine.createSpy('post').and.returnValue(of({}));
    const headers = { 'Idempotency-Key': 'key-delivery' };
    const { svc, removed } = setup({ id: 8, type: 'CREATE_DELIVERY', payload: { challanNo: 'DC-1' }, headers }, post);
    expect(await svc.sync()).toBe(1);
    expect(post).toHaveBeenCalledWith('/api/deliveries', { challanNo: 'DC-1' }, { headers });
    expect(removed).toEqual([8]);
  });

  it('keeps a keyed op queued on a 409 and stops the loop', async () => {
    const post = jasmine.createSpy('post').and.returnValue(throwError(() => ({ status: 409 })));
    const headers = { 'Idempotency-Key': 'key-invoice' };
    const { svc, removed } = setup([
      { id: 9, type: 'CREATE_INVOICE', payload: {}, headers },
      { id: 10, type: 'CREATE_CLIENT', payload: {} }
    ], post);
    expect(await svc.sync()).toBe(0);
    expect(post.calls.count()).toBe(1);
    expect(removed).toEqual([]);
  });

  it('syncs queued delivery status changes with PUT', async () => {
    const post = jasmine.createSpy('post');
    const put = jasmine.createSpy('put').and.returnValue(of({}));
    const { svc, removed } = setup({ id: 5, type: 'UPDATE_DELIVERY_STATUS', payload: { id: 'del-1', status: 'delivered' } }, post, put);
    expect(await svc.sync()).toBe(1);
    expect(put).toHaveBeenCalledWith('/api/deliveries/del-1', { status: 'delivered' });
    expect(removed).toEqual([5]);
  });
});
