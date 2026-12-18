import { all, render, setupTestBed } from '../../testing/test-helpers';
import { UserAvatar } from './user-avatar';

describe('UserAvatar', () => {
  beforeEach(setupTestBed);

  it('pokazuje zdjęcie użytkownika w podanym rozmiarze', async () => {
    const fixture = await render(UserAvatar, { userId: 'u1', avatarFilename: 'a.png', size: 40 });

    expect((all(fixture, 'img')[0] as HTMLImageElement).src).toMatch(/\/api\/profile\/avatar\/u1$/);
    expect(all(fixture, '.avatar')[0].style.width).toBe('40px');
  });

  it.each([
    [{ userId: 'u1', avatarFilename: null }],
    [{ userId: null, avatarFilename: 'a.png' }],
    [{}],
  ])('bez zdjęcia pokazuje ikonę: %o', async (inputs) => {
    const fixture = await render(UserAvatar, inputs);

    expect(all(fixture, 'img')).toHaveLength(0);
    expect(all(fixture, '.default-avatar')).toHaveLength(1);
  });

  it('po błędzie zdjęcia pokazuje ikonę, a przy nowym użytkowniku próbuje ponownie', async () => {
    const fixture = await render(UserAvatar, { userId: 'u1', avatarFilename: 'a.png' });

    all(fixture, 'img')[0].dispatchEvent(new Event('error'));
    await fixture.whenStable();
    expect(all(fixture, 'img')).toHaveLength(0);

    fixture.componentRef.setInput('userId', 'u2');
    await fixture.whenStable();
    expect(all(fixture, 'img')).toHaveLength(1);
  });
});
