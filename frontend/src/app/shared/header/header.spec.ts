import { TestBed } from '@angular/core/testing';
import { AuthStore } from '../../core/auth.store';
import {
  all,
  click,
  currentUrl,
  http,
  render,
  respond,
  setupTestBed,
  signIn,
  text,
} from '../../testing/test-helpers';
import { Header } from './header';

describe('Header', () => {
  beforeEach(setupTestBed);

  const profile = (avatarFilename: string | null = null, username = 'marek') => ({
    id: 'me',
    username,
    avatarFilename,
  });

  it('gościowi pokazuje logowanie i rejestrację', async () => {
    const fixture = await render(Header);

    expect(text(fixture)).toContain('Zaloguj');
    expect(text(fixture)).toContain('Zarejestruj');
    expect(text(fixture)).not.toContain('Wyloguj');
    http().expectNone(() => true); // gość nie ma profilu do pobrania
  });

  it.each([
    ['user', false],
    ['moderator', true],
  ])('rola %s -> linki moderatora: %s', async (role, visible) => {
    signIn(role);
    const fixture = await render(Header);
    respond('GET', '/api/profile', profile());
    await fixture.whenStable();

    expect(text(fixture)).toContain('Mój profil');
    expect(text(fixture).includes('Panel moderatora')).toBe(visible);
    expect(text(fixture).includes('Zgłoszenia')).toBe(visible);
  });

  it('reaguje na zalogowanie bez przeładowania strony', async () => {
    const fixture = await render(Header);

    signIn();
    respond('GET', '/api/profile', profile());
    await fixture.whenStable();

    expect(text(fixture)).toContain('Wyloguj');
  });

  it('pokazuje awatar, a gdy zdjęcie się nie wczyta – ikonę', async () => {
    signIn();
    const fixture = await render(Header);
    respond('GET', '/api/profile', profile('a.png'));
    await fixture.whenStable();

    const image = all(fixture, '.header-avatar')[0] as HTMLImageElement;
    expect(image.src).toContain('/api/profile/avatar/me?v=');

    image.dispatchEvent(new Event('error'));
    await fixture.whenStable();
    expect(all(fixture, '.header-avatar')).toHaveLength(0);
    expect(all(fixture, '.header-avatar-fallback')).toHaveLength(1);
  });

  it('przejmuje nową nazwę użytkownika z profilu', async () => {
    signIn();
    await render(Header);
    respond('GET', '/api/profile', profile(null, 'nowy_nick'));
    respond('GET', '/api/profile', profile(null, 'nowy_nick')); // zmiana nazwy odświeża nagłówek raz

    expect(TestBed.inject(AuthStore).user()?.username).toBe('nowy_nick');
    http().verify(); // i nie zapętla się
  });

  it('wylogowuje i przenosi na stronę logowania', async () => {
    signIn();
    const fixture = await render(Header);
    respond('GET', '/api/profile', profile());
    await fixture.whenStable();

    await click(fixture, 'Wyloguj');
    respond('POST', '/api/auth/logout', null, 204);
    await fixture.whenStable();

    expect(TestBed.inject(AuthStore).isLoggedIn()).toBe(false);
    expect(currentUrl()).toBe('/login');
    expect(text(fixture)).toContain('Zaloguj');
  });

  it('po zniszczeniu przestaje nasłuchiwać zmian', async () => {
    const fixture = await render(Header);
    fixture.destroy();

    signIn();

    http().expectNone(() => true);
  });
});
