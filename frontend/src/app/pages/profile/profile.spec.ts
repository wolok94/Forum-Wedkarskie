import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AuthStore } from '../../core/auth.store';
import {
  all,
  click,
  currentUrl,
  failConnection,
  http,
  render,
  respond,
  setupTestBed,
  signIn,
  text,
  type,
} from '../../testing/test-helpers';
import { Profile } from './profile';

describe('Profile', () => {
  beforeEach(setupTestBed);
  afterEach(() => http().verify());

  const profile = (changes = {}) => ({
    id: 'me',
    username: 'marek',
    bio: 'Łowię',
    avatarFilename: null,
    ...changes,
  });

  async function show(posts: unknown[] = [], comments: unknown[] = []) {
    signIn();
    const fixture = await render(Profile);
    respond('GET', '/api/profile', profile());
    respond('GET', '/api/profile/posts', posts);
    respond('GET', '/api/profile/comments', comments);
    respond('GET', '/api/users/me/reputation', {
      userId: 'me',
      reputation: 5,
      fromPosts: 7,
      fromComments: -2,
    });
    await fixture.whenStable();
    respond('GET', '/api/account', { email: 'marek@forum.test', twoFactorEnabled: false });
    await fixture.whenStable();
    return fixture;
  }

  const file = (mime: string, size = 10) =>
    new File([new Uint8Array(size)], 'zdjecie', { type: mime });

  function selectFile(fixture: ComponentFixture<Profile>, selected: File): void {
    fixture.componentInstance.onFileSelected({
      target: { files: [selected], value: 'zdjecie' },
    } as unknown as Event);
  }

  it('gościa przenosi na stronę logowania', async () => {
    const fixture = await render(Profile);

    expect(currentUrl()).toBe('/login');
  });

  it('pokazuje dane, reputację i historię aktywności', async () => {
    const createdAt = '2026-12-01T10:00:00Z';
    const fixture = await show(
      [{ id: 'p1', title: 'Mój post', createdAt, category: 'Grunt', score: 7 }],
      [
        {
          id: 'c1',
          content: 'Mój komentarz',
          createdAt,
          postId: 'p2',
          postTitle: 'Cudzy post',
          score: -2,
        },
      ],
    );

    const page = text(fixture);
    expect(page).toContain('Reputacja: +5 (posty: +7, komentarze: -2)');
    expect(page).toContain('Moje posty (1)');
    expect(page).toContain('Mój post');
    expect(page).toContain('Mój komentarz');
  });

  it.each([
    [401, 'Sesja wygasła'],
    [403, 'Brak uprawnień'],
    [500, 'HTTP 500'],
  ])('błąd %i pobierania profilu zamienia na komunikat', async (status, message) => {
    vi.spyOn(console, 'error').mockImplementation(() => {});
    signIn();
    const fixture = await render(Profile);
    respond('GET', '/api/profile/posts', []);
    respond('GET', '/api/profile/comments', []);
    respond('GET', '/api/profile', null, status);
    if (status === 401) respond('POST', '/api/auth/refresh', null, 401);
    await fixture.whenStable();

    expect(text(fixture)).toContain(message);
    expect(text(fixture)).toContain('Spróbuj ponownie');
    vi.restoreAllMocks();
  });

  it('błąd historii nie blokuje reszty profilu', async () => {
    signIn();
    const fixture = await render(Profile);
    respond('GET', '/api/profile', profile());
    respond('GET', '/api/users/me/reputation', null, 500);
    respond('GET', '/api/profile/posts', null, 500);
    failConnection('/api/profile/comments');
    await fixture.whenStable();
    respond('GET', '/api/account', { email: 'marek@forum.test', twoFactorEnabled: false });
    await fixture.whenStable();

    expect(text(fixture)).toContain('marek');
    expect(text(fixture)).toContain('Nie udało się pobrać historii postów (HTTP 500).');
    expect(text(fixture)).toContain('Nie udało się pobrać komentarzy (HTTP 0).');
    expect(text(fixture)).not.toContain('Reputacja');
  });

  describe('edycja', () => {
    it('zapisuje dane i aktualizuje nazwę w całej aplikacji', async () => {
      const fixture = await show();
      await type(fixture, '#username', ' marek2 ');

      await click(fixture, 'Zapisz zmiany');
      const request = respond('PUT', '/api/profile', profile({ username: 'marek2' }));
      await fixture.whenStable();

      expect(request.body).toEqual({ username: 'marek2', bio: 'Łowię' });
      expect(text(fixture)).toContain('Profil został zapisany.');
      expect(TestBed.inject(AuthStore).user()?.username).toBe('marek2');
    });

    it.each([
      [
        { username: 'ab' },
        'Nazwa użytkownika musi mieć 3–30 znaków i może zawierać tylko litery, cyfry i _.',
      ],
      [
        { username: 'a'.repeat(31) },
        'Nazwa użytkownika musi mieć 3–30 znaków i może zawierać tylko litery, cyfry i _.',
      ],
      [
        { username: 'ania@forum.test' },
        'Nazwa użytkownika musi mieć 3–30 znaków i może zawierać tylko litery, cyfry i _.',
      ],
      [{ bio: 'a'.repeat(501) }, 'Opis może mieć maksymalnie 500 znaków.'],
    ])('nie wysyła błędnych danych (%#)', async (changes, message) => {
      const page = (await show()).componentInstance;
      Object.assign(page, changes);

      page.saveProfile();

      expect(page.error).toBe(message);
    });

    it('pokazuje błąd zajętego nicku', async () => {
      const fixture = await show();

      await click(fixture, 'Zapisz zmiany');
      respond('PUT', '/api/profile', { message: 'Ten nick jest już zajęty.' }, 409);
      await fixture.whenStable();

      expect(text(fixture)).toContain('Ten nick jest już zajęty.');
    });
  });

  describe('awatar', () => {
    it.each([
      ['application/pdf', 10, 'Dozwolone formaty: JPG, PNG, WebP.'],
      ['image/png', 2 * 1024 * 1024 + 1, 'Zdjęcie może mieć maksymalnie 2 MB.'],
    ])('odrzuca plik %s o rozmiarze %i', async (mime, size, message) => {
      const fixture = await show();

      selectFile(fixture, file(mime, size));

      expect(fixture.componentInstance.error).toBe(message);
      expect(fixture.componentInstance.selectedFile).toBeNull();
    });

    it('przesyła zdjęcie i od razu je pokazuje', async () => {
      const fixture = await show();
      selectFile(fixture, file('image/png'));

      fixture.componentInstance.uploadAvatar();
      const request = respond('POST', '/api/profile/avatar', {
        message: 'ok',
        avatarFilename: 'n.png',
      });
      await fixture.whenStable();

      expect((request.body as FormData).get('File')).toBeInstanceOf(File);
      expect(text(fixture)).toContain('Awatar został zmieniony.');
      expect((all(fixture, '.avatar img')[0] as HTMLImageElement).src).toContain(
        '/api/profile/avatar/me?v=',
      );
    });

    it('pokazuje błąd przesyłania', async () => {
      const fixture = await show();
      selectFile(fixture, file('image/png'));

      fixture.componentInstance.uploadAvatar();
      respond('POST', '/api/profile/avatar', null, 500);
      await fixture.whenStable();

      expect(text(fixture)).toContain('Nie udało się przesłać awatara.');
    });
  });
});
