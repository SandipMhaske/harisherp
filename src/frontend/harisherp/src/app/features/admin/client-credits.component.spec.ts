import { of, Subject } from 'rxjs';
import { ClientCreditsComponent } from './client-credits.component';

describe('ClientCreditsComponent saving guard', () => {
  it('blocks duplicate credit applications while in flight', () => {
    const http = {
      get: jasmine.createSpy('get').and.returnValue(of({})),
      post: jasmine.createSpy('post')
    } as any;
    const pending = new Subject<any>();
    http.post.and.returnValue(pending);
    const component = new ClientCreditsComponent(http);
    component.clientId = 'client-1';
    component.targetId = 'invoice-1';
    component.amount = 100;

    component.apply();
    component.apply();

    expect(http.post).toHaveBeenCalledTimes(1);
    expect(component.saving).toBeTrue();
    pending.error({ error: { error: 'Failed' } });
    expect(component.saving).toBeFalse();
  });
});
