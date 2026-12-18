import { ComponentFixture } from '@angular/core/testing';
import {
  all,
  button,
  click,
  http,
  render,
  respond,
  setupTestBed,
  text,
  type,
} from '../../../testing/test-helpers';
import { AccountSecurity } from './account-security';

describe('AccountSecurity', () => {
  beforeEach(setupTestBed);
  afterEach(() => http().verify());

  const account = (twoFactorEnabled: boolean, email = 'marek@forum.test') => ({
    email,
    twoFactorEnabled,
  });
  const codeSent = { requiresCode: true, maskedEmail: 'ma***@forum.test' };

  async function show(twoFactorEnabled = false): Promise<ComponentFixture<AccountSecurity>> {
    const fixture = await render(AccountSecurity);
    respond('GET', '/api/account', account(twoFactorEnabled));
    await fixture.whenStable();
    return fixture;
  }

  async function answer(
    fixture: ComponentFixture<AccountSecurity>,
    path: string,
    body: unknown,
    status = 200,
  ) {
    const request = respond('POST', `/api/account${path}`, body, status);
    await fixture.whenStable();
    return request;
  }

  it('informuje, gdy nie uda się pobrać ustawień', async () => {
    const fixture = await render(AccountSecurity);
    respond('GET', '/api/account', null, 500);
    await fixture.whenStable();

    expect(text(fixture)).toContain('Nie udało się pobrać ustawień konta.');
  });

  describe('2FA', () => {
    it('włączenie: wysłanie kodu, potwierdzenie, sukces', async () => {
      const fixture = await show(false);

      await click(fixture, 'Włącz weryfikację');
      await answer(fixture, '/2fa/setup', codeSent, 202);
      expect(text(fixture)).toContain('Wpisz kod wysłany na ma***@forum.test');
      expect(button(fixture, 'Potwierdź i włącz').disabled).toBe(true);

      await type(fixture, '#tfEnableCode', '123456');
      await click(fixture, 'Potwierdź i włącz');
      const request = await answer(fixture, '/2fa/setup/confirm', account(true));

      expect(request.body).toEqual({ code: '123456' });
      expect(text(fixture)).toContain('Weryfikacja dwuetapowa została włączona.');
      expect(text(fixture)).toContain('kody trafiają na marek@forum.test');
    });

    it('wyłączenie wymaga hasła, a potem kodu', async () => {
      const fixture = await show(true);

      await type(fixture, '#tfPassword', 'Haslo123');
      await click(fixture, 'Wyłącz weryfikację');
      const first = await answer(fixture, '/2fa/disable', codeSent, 202);
      expect(first.body).toEqual({ password: 'Haslo123', code: null });

      await type(fixture, '#tfDisableCode', '123456');
      await click(fixture, 'Wyłącz weryfikację');
      const second = await answer(fixture, '/2fa/disable', account(false));
      expect(second.body).toEqual({ password: 'Haslo123', code: '123456' });

      expect(text(fixture)).toContain('Weryfikacja dwuetapowa została wyłączona.');
      expect(fixture.componentInstance.tfPassword).toBe('');
    });

    it('po błędnym kodzie można poprawić kod', async () => {
      const fixture = await show(false);
      await click(fixture, 'Włącz weryfikację');
      await answer(fixture, '/2fa/setup', codeSent, 202);
      await type(fixture, '#tfEnableCode', '000000');

      await click(fixture, 'Potwierdź i włącz');
      await answer(fixture, '/2fa/setup/confirm', { error: 'Pozostałe próby: 4.' }, 400);

      expect(text(fixture)).toContain('Pozostałe próby: 4.');
      expect(all(fixture, '#tfEnableCode')).toHaveLength(1);
    });
  });

  describe('zmiana hasła', () => {
    async function fillPassword(fixture: ComponentFixture<AccountSecurity>, repeated = 'Nowe1234') {
      await type(fixture, '#pwCurrent', 'Haslo123');
      await type(fixture, '#pwNew', 'Nowe1234');
      await type(fixture, '#pwRepeat', repeated);
      await click(fixture, 'Zmień hasło');
    }

    it('bez 2FA wystarcza jedno żądanie, a pola są czyszczone', async () => {
      const fixture = await show();

      await fillPassword(fixture);
      const request = await answer(fixture, '/password', { message: 'ok' });

      expect(request.body).toEqual({
        currentPassword: 'Haslo123',
        newPassword: 'Nowe1234',
        code: null,
      });
      expect(text(fixture)).toContain('Hasło zostało zmienione.');
      expect(fixture.componentInstance.pwCurrent).toBe('');
    });

    it('z 2FA drugie żądanie zawiera kod', async () => {
      const fixture = await show(true);
      await fillPassword(fixture);
      await answer(fixture, '/password', codeSent, 202);

      await type(fixture, '#pwCode', '123456');
      await click(fixture, 'Potwierdź zmianę hasła');
      const request = await answer(fixture, '/password', { message: 'ok' });

      expect((request.body as { code: string }).code).toBe('123456');
      expect(text(fixture)).toContain('Hasło zostało zmienione.');
    });

    it('przy różnych hasłach nie wysyła żądania', async () => {
      const fixture = await show();

      await fillPassword(fixture, 'Inne1234');

      expect(text(fixture)).toContain('Nowe hasła nie są identyczne.');
    });

    it('pokazuje pierwszy błąd walidacji z serwera', async () => {
      const fixture = await show();

      await fillPassword(fixture);
      await answer(fixture, '/password', { errors: { NewPassword: ['Za krótkie.'] } }, 400);

      expect(text(fixture)).toContain('Za krótkie.');
    });
  });

  describe('zmiana e-maila', () => {
    async function fillEmail(fixture: ComponentFixture<AccountSecurity>) {
      await type(fixture, '#emNew', 'nowy@forum.test');
      await type(fixture, '#emPassword', 'Haslo123');
      await click(fixture, 'Zmień adres e-mail');
    }

    it('bez 2FA wymaga kodu tylko z nowego adresu', async () => {
      const fixture = await show();
      await fillEmail(fixture);
      const first = await answer(fixture, '/email', codeSent, 202);
      expect(first.body).toEqual({
        newEmail: 'nowy@forum.test',
        password: 'Haslo123',
        newEmailCode: null,
        currentEmailCode: null,
      });
      expect(all(fixture, '#emCurrentCode')).toHaveLength(0);

      await type(fixture, '#emNewCode', '123456');
      await click(fixture, 'Potwierdź zmianę adresu');
      const second = await answer(fixture, '/email', account(false, 'nowy@forum.test'));

      expect(second.body).toMatchObject({ newEmailCode: '123456', currentEmailCode: null });
      expect(text(fixture)).toContain('Adres e-mail został zmieniony na nowy@forum.test.');
    });

    it('z 2FA przycisk działa dopiero po wpisaniu obu kodów', async () => {
      const fixture = await show(true);
      await fillEmail(fixture);
      await answer(
        fixture,
        '/email',
        { ...codeSent, requiresCurrentEmailCode: true, maskedCurrentEmail: 'ma***@forum.test' },
        202,
      );

      await type(fixture, '#emNewCode', '111111');
      expect(button(fixture, 'Potwierdź zmianę adresu').disabled).toBe(true);
      await type(fixture, '#emCurrentCode', '222222');
      await click(fixture, 'Potwierdź zmianę adresu');

      const request = await answer(fixture, '/email', account(true, 'nowy@forum.test'));
      expect(request.body).toMatchObject({ newEmailCode: '111111', currentEmailCode: '222222' });
    });
  });

  it('w trakcie żądania ignoruje kolejne', async () => {
    const fixture = await show();

    fixture.componentInstance.startEnable();
    fixture.componentInstance.startEnable();

    await answer(fixture, '/2fa/setup', codeSent, 202); // expectOne: dwa żądania = błąd
  });

  it.each([
    ['123456', true],
    [' 123456 ', true],
    ['12345', false],
    ['12345a', false],
    ['', false],
  ])('isCode("%s") -> %s', async (value, expected) => {
    expect((await show()).componentInstance.isCode(value)).toBe(expected);
  });
});
