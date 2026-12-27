import { ComponentFixture, TestBed } from '@angular/core/testing';
import {
  all,
  click,
  http,
  render,
  respond,
  setupTestBed,
  signIn,
  text,
  texts,
  type,
} from '../../testing/test-helpers';
import { ModerationUser, SanctionType } from './moderation.service';
import { Moderator } from './moderator';

describe('Moderator', () => {
  beforeEach(() => {
    setupTestBed();
    signIn('moderator');
  });

  afterEach(() => http().verify());

  const types: SanctionType[] = [
    { id: 'm1', name: 'Wyciszenie 24h', kind: 'Mute', defaultDurationMinutes: 1440 },
    { id: 'b1', name: 'Ban 7 dni', kind: 'Ban', defaultDurationMinutes: 10080 },
  ];

  const user = (changes: Partial<ModerationUser> = {}): ModerationUser => ({
    id: 'u1',
    username: 'spamer',
    role: 'user',
    createdAt: '2026-12-01T10:00:00Z',
    postCount: 4,
    isMuted: false,
    isBanned: false,
    activeSanctions: [],
    ...changes,
  });

  async function show(users = [user()]): Promise<ComponentFixture<Moderator>> {
    const fixture = await render(Moderator);
    respond('GET', '/api/moderation/sanction-types', types);
    respond('GET', '/api/moderation/users?search=', users);
    await fixture.whenStable();
    return fixture;
  }

  it('pokazuje status użytkowników', async () => {
    const fixture = await show([
      user(),
      user({ id: 'u2', isMuted: true }),
      user({ id: 'u3', isBanned: true }),
    ]);

    expect(texts(fixture, '.badge')).toEqual(['Aktywny', 'Wyciszony', 'Zbanowany']);
  });

  it('nie pozwala karać moderatorów i administratorów', async () => {
    const fixture = await show([user({ role: 'moderator' }), user({ id: 'u2', role: 'admin' })]);

    expect(all(fixture, '.actions button')).toHaveLength(0);
  });

  it('wyszukuje użytkowników', async () => {
    const fixture = await show();
    await type(fixture, 'input[type=search]', 'xyz');

    await click(fixture, 'Szukaj');
    respond('GET', '/api/moderation/users?search=xyz', []);
    await fixture.whenStable();

    expect(text(fixture)).toContain('Brak użytkowników.');
  });

  it.each([
    ['Wycisz', 'Wyciszenie 24h'],
    ['Zbanuj', 'Ban 7 dni'],
  ])('okno "%s" proponuje tylko pasujące sankcje', async (label, sanction) => {
    const fixture = await show();

    await click(fixture, label);

    expect(texts(fixture, '.dialog h2')).toEqual([`${label}: spamer`]);
    expect(texts(fixture, '.dialog option')).toEqual([sanction]);
  });

  it('nakłada sankcję, zamyka okno i odświeża listę', async () => {
    const fixture = await show();
    await click(fixture, 'Zbanuj');
    await type(fixture, 'textarea', 'Reklamy');

    await click(fixture, 'Zatwierdź');
    const request = respond('POST', '/api/moderation/users/u1/sanctions', {});
    respond('GET', '/api/moderation/users?search=', [user({ isBanned: true })]);
    await fixture.whenStable();

    expect(request.body).toEqual({
      sanctionTypeId: 'b1',
      reason: 'Reklamy',
      durationMinutes: null,
    });
    expect(all(fixture, '.dialog')).toHaveLength(0);
    expect(texts(fixture, '.badge')).toEqual(['Zbanowany']);
  });

  it.each([
    [{ error: 'Nie masz uprawnień.' }, 'Nie masz uprawnień.'],
    [{ errors: { Reason: ['Powód jest wymagany.'] } }, 'Powód jest wymagany.'],
    [null, 'Wystąpił błąd.'],
  ])('po błędzie zostawia okno otwarte: %o', async (body, message) => {
    const fixture = await show();
    await click(fixture, 'Wycisz');

    await click(fixture, 'Zatwierdź');
    respond('POST', '/api/moderation/users/u1/sanctions', body, 400);
    await fixture.whenStable();

    expect(texts(fixture, '.dialog .error')).toEqual([message]);
  });

  it('cofa aktywną sankcję', async () => {
    const fixture = await show([
      user({
        isBanned: true,
        activeSanctions: [{ id: 's1', kind: 'Ban', reason: 'Spam', expiresAt: null }],
      }),
    ]);

    await click(fixture, 'Cofnij ban');
    respond('DELETE', '/api/moderation/sanctions/s1', null, 204);
    respond('GET', '/api/moderation/users?search=', [user()]);
    await fixture.whenStable();

    expect(texts(fixture, '.badge')).toEqual(['Aktywny']);
  });

  it('pokazuje "Cofnij" tylko tam, gdzie serwer na to pozwala', async () => {
    const muted = (id: string, role: string) =>
      user({
        id,
        role,
        isMuted: true,
        activeSanctions: [{ id: `s-${id}`, kind: 'Mute', reason: 'x', expiresAt: null }],
      });
    const people = [muted('u1', 'user'), muted('u2', 'moderator'), muted('me', 'moderator')];
    const revokable = (f: ComponentFixture<Moderator>) =>
      all(f, 'tbody tr')
        .filter((row) => row.textContent!.includes('Cofnij'))
        .map((row) => row.querySelector('td')!.textContent!.trim());
    people.forEach((p, i) => (p.username = `osoba${i + 1}`));

    expect(revokable(await show(people))).toEqual(['osoba1']);

    TestBed.resetTestingModule();
    setupTestBed();
    signIn('admin');
    expect(revokable(await show(people))).toEqual(['osoba1', 'osoba2']); // osoba3 to sam administrator
  });

  it('po udanej operacji stary błąd znika', async () => {
    const fixture = await show([
      user({
        isBanned: true,
        activeSanctions: [{ id: 's1', kind: 'Ban', reason: 'Spam', expiresAt: null }],
      }),
    ]);
    await click(fixture, 'Cofnij ban');
    respond('DELETE', '/api/moderation/sanctions/s1', { error: 'Chwilowy błąd' }, 500);
    await fixture.whenStable();
    expect(text(fixture)).toContain('Chwilowy błąd');

    await click(fixture, 'Cofnij ban');
    respond('DELETE', '/api/moderation/sanctions/s1', null, 204);
    respond('GET', '/api/moderation/users?search=', [user()]);
    await fixture.whenStable();

    expect(text(fixture)).not.toContain('Chwilowy błąd');
  });
});
