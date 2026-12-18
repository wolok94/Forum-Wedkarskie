import { App } from './app';
import { all, render, setupTestBed } from './testing/test-helpers';

describe('App', () => {
  beforeEach(setupTestBed);

  it('pokazuje nagłówek i miejsce na stronę z routera', async () => {
    const fixture = await render(App);

    expect(all(fixture, 'app-header')).toHaveLength(1);
    expect(all(fixture, 'router-outlet')).toHaveLength(1);
  });
});
