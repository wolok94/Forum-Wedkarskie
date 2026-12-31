import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AuthStore } from '../../core/auth.store';
import {
  all,
  authResponse,
  button,
  click,
  currentUrl,
  http,
  render,
  respond,
  setupTestBed,
  text,
  type,
} from '../../testing/test-helpers';
import { Login } from './login';

describe('Login', () => {
  beforeEach(setupTestBed);

  afterEach(() => {
    vi.useRealTimers();
    http().verify();
  });

  const challenge = {
    requiresTwoFactor: true,
    challengeId: 'ch1',
    maskedEmail: 'ma***@forum.test',
  };

  async function submitPassword(): Promise<ComponentFixture<Login>> {
    const fixture = await render(Login);
    await type(fixture, '[name=login]', 'marek');
    await type(fixture, '[name=password]', 'Haslo123');
    await click(fixture, 'Zaloguj');
    return fixture;
  }

  async function goToCodeStep(): Promise<ComponentFixture<Login>> {
    const fixture = await submitPassword();
    respond('POST', '/api/auth/login', challenge);
    await fixture.whenStable();
    return fixture;
  }

  it.each([
    ['user', '/'],
    ['moderator', '/moderator'],
    ['admin', '/moderator'],
  ])('po zalogowaniu rola %s trafia na %s', async (role, url) => {
    const fixture = await submitPassword();

    const request = respond('POST', '/api/auth/login', authResponse({ role }));
    await fixture.whenStable();

    expect(request.body).toEqual({ login: 'marek', password: 'Haslo123' });
    expect(TestBed.inject(AuthStore).isLoggedIn()).toBe(true);
    expect(fixture.componentInstance.password).toBe('');
    expect(currentUrl()).toBe(url);
  });

  it('pokazuje błąd z serwera i pozwala spróbować ponownie', async () => {
    const fixture = await submitPassword();
    expect(button(fixture, 'Zaloguj').disabled).toBe(true);

    respond('POST', '/api/auth/login', { error: 'Nieprawidłowy login lub hasło.' }, 401);
    await fixture.whenStable();

    expect(text(fixture)).toContain('Nieprawidłowy login lub hasło.');
    expect(button(fixture, 'Zaloguj').disabled).toBe(false);
    expect(TestBed.inject(AuthStore).isLoggedIn()).toBe(false);
  });

  it('przy 2FA prosi o kod zamiast logować', async () => {
    const fixture = await goToCodeStep();

    expect(text(fixture)).toContain('ma***@forum.test');
    expect(TestBed.inject(AuthStore).isLoggedIn()).toBe(false);
    expect(button(fixture, 'Potwierdź kod').disabled).toBe(true); // brak 6 cyfr
  });

  it('po podaniu kodu loguje', async () => {
    const fixture = await goToCodeStep();

    await type(fixture, '[name=code]', '123456');
    await click(fixture, 'Potwierdź kod');
    const request = respond('POST', '/api/auth/login/2fa', authResponse());
    await fixture.whenStable();

    expect(request.body).toEqual({ challengeId: 'ch1', code: '123456' });
    expect(currentUrl()).toBe('/');
    expect(TestBed.inject(AuthStore).isLoggedIn()).toBe(true);
  });

  it.each([
    [{ error: 'Pozostałe próby: 2.' }, 'Pozostałe próby: 2.'],
    [{ errors: { Code: ['Kod musi mieć 6 cyfr.'] } }, 'Kod musi mieć 6 cyfr.'],
    [null, 'Nieprawidłowy kod.'],
  ])('pokazuje błąd kodu: %o', async (body, message) => {
    const fixture = await goToCodeStep();

    await type(fixture, '[name=code]', '000000');
    await click(fixture, 'Potwierdź kod');
    respond('POST', '/api/auth/login/2fa', body, 400);
    await fixture.whenStable();

    expect(text(fixture)).toContain(message);
  });

  it('"Wróć" czyści dane i pokazuje formularz hasła', async () => {
    const fixture = await goToCodeStep();

    await click(fixture, 'Wróć');

    expect(all(fixture, '[name=password]')).toHaveLength(1);
    expect(fixture.componentInstance.password).toBe('');
    expect(fixture.componentInstance.resendIn()).toBe(0);
  });

  it('ponowne wysłanie kodu jest możliwe dopiero po 60 sekundach', () => {
    vi.useFakeTimers();
    const login = TestBed.createComponent(Login).componentInstance;
    login.submit();
    respond('POST', '/api/auth/login', challenge);

    vi.advanceTimersByTime(59_000);
    expect(login.resendIn()).toBe(1);
    login.resendCode();
    http().expectNone(() => true);

    vi.advanceTimersByTime(1_000);
    expect(login.resendIn()).toBe(0);
    login.resendCode();
    respond('POST', '/api/auth/login', challenge);
    expect(login.info()).toBe('Wysłano nowy kod.');
  });

  it('po HTTP 429 odlicza czas podany przez serwer', () => {
    vi.useFakeTimers();
    const login = TestBed.createComponent(Login).componentInstance;

    login.submit();
    respond('POST', '/api/auth/login', { error: 'Odczekaj', retryAfterSeconds: 25 }, 429);

    expect(login.resendIn()).toBe(25);
    expect(login.error()).toBe('Odczekaj');
  });

  it('przycina spacje w kodzie przed wysłaniem', async () => {
    const fixture = await goToCodeStep();

    fixture.componentInstance.code = ' 123456 ';
    fixture.componentInstance.submitCode();
    const request = respond('POST', '/api/auth/login/2fa', authResponse());
    await fixture.whenStable();

    expect(request.body).toEqual({ challengeId: 'ch1', code: '123456' });
  });

  it('moderator logujący się kodem trafia na /moderator', async () => {
    const fixture = await goToCodeStep();

    fixture.componentInstance.code = '123456';
    fixture.componentInstance.submitCode();
    respond('POST', '/api/auth/login/2fa', authResponse({ role: 'moderator' }));
    await fixture.whenStable();

    expect(currentUrl()).toBe('/moderator');
  });

  it('bez treści błędu z serwera pokazuje komunikat domyślny', async () => {
    const fixture = await submitPassword();

    respond('POST', '/api/auth/login', null, 500);
    await fixture.whenStable();

    expect(text(fixture)).toContain('Nie udało się zalogować.');
    expect(TestBed.inject(AuthStore).isLoggedIn()).toBe(false);
  });

  it('po HTTP 429 bez czasu nie uruchamia odliczania', () => {
    const login = TestBed.createComponent(Login).componentInstance;

    login.submit();
    respond('POST', '/api/auth/login', { error: 'Odczekaj' }, 429);

    expect(login.resendIn()).toBe(0);
    expect(login.error()).toBe('Odczekaj');
  });

  it('ponowna próba czyści poprzedni błąd', async () => {
    const fixture = await submitPassword();
    respond('POST', '/api/auth/login', { error: 'Nieprawidłowy login lub hasło.' }, 401);
    await fixture.whenStable();
    expect(fixture.componentInstance.error()).not.toBe('');

    await click(fixture, 'Zaloguj');

    expect(fixture.componentInstance.error()).toBe('');
    respond('POST', '/api/auth/login', authResponse());
    await fixture.whenStable();
  });

  it('"Wyślij ponownie" nic nie robi, gdy trwa wysyłanie', () => {
    vi.useFakeTimers();
    const login = TestBed.createComponent(Login).componentInstance;

    login.submit();
    login.resendCode();
    respond('POST', '/api/auth/login', challenge);

    expect(login.loading()).toBe(false);
  });
});
