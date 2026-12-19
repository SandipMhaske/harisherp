import { ClientsService } from './clients.service';

describe('ClientsService offline queue', () => {
  it('emits only after the offline operation is persisted', async () => {
    spyOnProperty(navigator, 'onLine', 'get').and.returnValue(false);
    let release!: () => void;
    const persisted = new Promise<void>(resolve => release = resolve);
    const enqueue = jasmine.createSpy('enqueue').and.returnValue(persisted);
    const svc = new ClientsService({} as any, { enqueue } as any);
    const values: any[] = [];
    svc.create({ name: 'Acme' }).subscribe(v => values.push(v));

    expect(enqueue).toHaveBeenCalled();
    expect(values).toEqual([]);
    release();
    await persisted;
    await Promise.resolve();
    expect(values).toEqual([{ offline: true }]);
  });
});
