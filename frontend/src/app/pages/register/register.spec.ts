import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AuthStore } from '../../core/auth.store';
import {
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
import { Register } from './register';

describe('Register', () => {
  beforeEach(setupTestBed);
  afterEach(() => http().verify());

  async function submit(repeated = 'Haslo123'): Promise<ComponentFixture<Register>> {
    const fixture = await render(Register);
    await type(fixture, '[name=username]', 'marek');
    await type(fixture, '[name=email]', 'marek@forum.test');
    await type(fixture, '[name=password]', 'Haslo123');
    await type(fixture, '[name=confirmPassword]', repeated);
    await click(fixture, 'Utwórz konto');
    return fixture;
  }

  it('zakłada konto, loguje i przenosi na stronę główną', async () => {
    const fixture = await submit();

    const request = respond('POST', '/api/auth/register', authResponse());
    await fixture.whenStable();

    expect(request.body).toEqual({
      username: 'marek',
      email: 'marek@forum.test',
      password: 'Haslo123',
    });
    expect(TestBed.inject(AuthStore).isLoggedIn()).toBe(true);
    expect(currentUrl()).toBe('/');
  });

  it('przy różnych hasłach nie wysyła żądania', async () => {
    expect(text(await submit('Inne1234'))).toContain('Hasła nie są takie same.');
  });

  it.each([
    [{ error: 'Ta nazwa użytkownika jest zajęta.' }, 409, ['Ta nazwa użytkownika jest zajęta.']],
    [
      { errors: { Email: ['Zły e-mail.'], Password: ['Za krótkie.'] } },
      400,
      ['Zły e-mail.', 'Za krótkie.'],
    ],
    [null, 500, ['Nie udało się utworzyć konta.']],
  ])('pokazuje błędy serwera: %o', async (body, status, messages) => {
    const fixture = await submit();

    respond('POST', '/api/auth/register', body, status);
    await fixture.whenStable();

    for (const message of messages) expect(text(fixture)).toContain(message);
    expect(button(fixture, 'Utwórz konto').disabled).toBe(false);
  });

  it('blokuje przycisk na czas wysyłania', async () => {
    const fixture = await submit();
    expect(button(fixture, 'Utwórz konto').disabled).toBe(true);

    respond('POST', '/api/auth/register', authResponse());
    await fixture.whenStable();
  });

  it('po poprawieniu hasła usuwa błąd o niezgodności', async () => {
    const fixture = await submit('Inne1234');
    expect(text(fixture)).toContain('Hasła nie są takie same.');

    await type(fixture, '[name=confirmPassword]', 'Haslo123');
    await click(fixture, 'Utwórz konto');

    expect(text(fixture)).not.toContain('Hasła nie są takie same.');
    respond('POST', '/api/auth/register', authResponse());
    await fixture.whenStable();
  });

  it('po błędzie serwera użytkownik nie jest zalogowany', async () => {
    const fixture = await submit();

    respond('POST', '/api/auth/register', { error: 'Konto z tym adresem e-mail już istnieje.' }, 409);
    await fixture.whenStable();

    expect(TestBed.inject(AuthStore).isLoggedIn()).toBe(false);
  });
});
