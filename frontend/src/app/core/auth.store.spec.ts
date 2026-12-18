import { TestBed } from '@angular/core/testing';
import { authResponse, failConnection, http, respond, setupTestBed } from '../testing/test-helpers';
import { AuthStore } from './auth.store';

describe('AuthStore', () => {
  let store: AuthStore;

  beforeEach(() => {
    setupTestBed();
    store = TestBed.inject(AuthStore);
  });

  afterEach(() => http().verify());

  it('na początku nikt nie jest zalogowany', () => {
    expect(store.isLoggedIn()).toBe(false);
    expect(store.isModerator()).toBe(false);
    expect(store.accessToken).toBeNull();
  });

  it('setSession zapamiętuje użytkownika, a token trzyma tylko w pamięci', () => {
    store.setSession(authResponse());

    expect(store.user()).toEqual({ userId: 'me', username: 'marek', role: 'user' });
    expect(store.accessToken).toBe('token-1');
    expect(JSON.stringify({ ...localStorage, ...sessionStorage })).not.toContain('token-1');
  });

  it.each([
    ['user', false],
    ['moderator', true],
    ['Admin', true],
  ])('rola %s -> uprawnienia moderatora: %s', (role, expected) => {
    store.setSession(authResponse({ role }));
    expect(store.isModerator()).toBe(expected);
  });

  it('usuwa token zapisany w localStorage przez starszą wersję aplikacji', () => {
    localStorage.setItem('accessToken', 'stary');
    TestBed.resetTestingModule();
    setupTestBed();

    TestBed.inject(AuthStore);

    expect(localStorage.getItem('accessToken')).toBeNull();
  });

  it('powiadamia o zmianie nazwy tylko wtedy, gdy naprawdę się zmieniła', () => {
    store.setSession(authResponse());
    const listener = vi.fn();
    window.addEventListener('forum-user-updated', listener);

    store.setUsername('marek');
    expect(listener).not.toHaveBeenCalled();

    store.setUsername('marek2');
    expect(listener).toHaveBeenCalledTimes(1);
    expect(store.user()?.username).toBe('marek2');

    window.removeEventListener('forum-user-updated', listener);
  });

  describe('refresh', () => {
    it('odtwarza sesję z ciasteczka', () => {
      let result: boolean | undefined;
      store.refresh().subscribe((ok) => (result = ok));

      const request = respond('POST', '/api/auth/refresh', authResponse());

      expect(request.withCredentials).toBe(true);
      expect(result).toBe(true);
      expect(store.isLoggedIn()).toBe(true);
    });

    it('czyści stan, gdy serwer nie zna sesji (204), odrzuci ją (401) lub nie odpowiada', () => {
      const answers = [
        () => respond('POST', '/api/auth/refresh', null, 204),
        () => respond('POST', '/api/auth/refresh', { error: 'Sesja wygasła' }, 401),
        () => failConnection('/api/auth/refresh'),
      ];

      for (const answer of answers) {
        store.setSession(authResponse());
        let result: boolean | undefined;
        store.refresh().subscribe((ok) => (result = ok));
        answer();

        expect(result).toBe(false);
        expect(store.isLoggedIn()).toBe(false);
      }
    });

    it('równoległe wywołania wysyłają jedno żądanie, a kolejne – nowe', () => {
      const results: boolean[] = [];
      store.refresh().subscribe((ok) => results.push(ok));
      store.refresh().subscribe((ok) => results.push(ok));
      respond('POST', '/api/auth/refresh', authResponse()); // expectOne: dwa żądania = błąd
      expect(results).toEqual([true, true]);

      store.refresh().subscribe();
      respond('POST', '/api/auth/refresh', authResponse());
    });
  });

  it.each([204, 500])('logout wylogowuje lokalnie także przy odpowiedzi HTTP %s', (status) => {
    store.setSession(authResponse());

    store.logout().subscribe();
    respond('POST', '/api/auth/logout', null, status);

    expect(store.isLoggedIn()).toBe(false);
    expect(store.accessToken).toBeNull();
  });
});
