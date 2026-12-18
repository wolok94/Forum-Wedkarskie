import { ComponentFixture } from '@angular/core/testing';
import { Report } from '../../core/report-service';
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
import { Reports } from './reports';

describe('Reports', () => {
  beforeEach(() => {
    setupTestBed();
    signIn('moderator');
  });

  afterEach(() => {
    vi.restoreAllMocks();
    http().verify();
  });

  const report = (changes: Partial<Report> = {}): Report => ({
    id: 'r1',
    reporterId: 'u1',
    reporterUsername: 'ania',
    postId: 'p1',
    commentId: null,
    targetPostId: 'p1',
    reason: 'Abuse',
    description: 'obelgi',
    status: 'Pending',
    createdAt: '2026-12-01T10:00:00Z',
    reviewedById: null,
    reviewedAt: null,
    targetTitle: 'Tytuł posta',
    targetContent: 'Treść',
    ...changes,
  });

  async function show(reports = [report()]): Promise<ComponentFixture<Reports>> {
    const fixture = await render(Reports);
    respond('GET', '/api/reports?status=Pending', reports);
    await fixture.whenStable();
    return fixture;
  }

  it('domyślnie pokazuje oczekujące zgłoszenia z linkiem do treści', async () => {
    const fixture = await show([
      report(),
      report({ id: 'r2', postId: null, commentId: 'c7', targetTitle: null }),
    ]);

    expect(text(fixture)).toContain('Treści obraźliwe');
    expect(all(fixture, '.target a').map((a) => a.getAttribute('href'))).toEqual([
      '/post/p1',
      '/post/p1#comment-c7',
    ]);
  });

  it('zmiana filtra pobiera listę ponownie', async () => {
    const fixture = await show();

    await type(fixture, 'select', '');
    respond('GET', '/api/reports', [report({ status: 'Resolved' })]);
    await fixture.whenStable();

    expect(texts(fixture, '.badge')).toEqual(['Rozpatrzone']);
    expect(all(fixture, '.actions button')).toHaveLength(0); // rozpatrzonych już nie zmieniamy
  });

  it.each([
    ['Rozpatrz', 'Resolved'],
    ['Odrzuć', 'Rejected'],
  ])('"%s" ustawia status %s i odświeża listę', async (label, status) => {
    const fixture = await show();

    await click(fixture, label);
    expect(respond('PATCH', '/api/reports/r1/status', {}).body).toEqual({ status });
    respond('GET', '/api/reports?status=Pending', []);
    await fixture.whenStable();

    expect(text(fixture)).toContain('Brak zgłoszeń.');
  });

  it('usuwa treść dopiero po potwierdzeniu', async () => {
    const confirm = vi.spyOn(window, 'confirm').mockReturnValue(false);
    const fixture = await show();

    await click(fixture, 'Usuń treść');
    http().expectNone(() => true);

    confirm.mockReturnValue(true);
    await click(fixture, 'Usuń treść');
    respond('PATCH', '/api/reports/r1/remove-content', {});
    respond('GET', '/api/reports?status=Pending', []);
  });

  it('pokazuje błąd serwera', async () => {
    const fixture = await show();

    await click(fixture, 'Rozpatrz');
    respond('PATCH', '/api/reports/r1/status', { error: 'Zgłoszenie nie istnieje.' }, 404);
    await fixture.whenStable();

    expect(text(fixture)).toContain('Zgłoszenie nie istnieje.');
  });

  // ZNANY BŁĄD: Reports nigdy nie czyści sygnału error. Test NIE PRZECHODZI, dopóki nie zostanie to poprawione.
  it('po udanej operacji stary błąd znika', async () => {
    const fixture = await show();
    await click(fixture, 'Rozpatrz');
    respond('PATCH', '/api/reports/r1/status', { error: 'Chwilowy błąd' }, 500);

    await click(fixture, 'Rozpatrz');
    respond('PATCH', '/api/reports/r1/status', {});
    respond('GET', '/api/reports?status=Pending', []);
    await fixture.whenStable();

    expect(text(fixture)).not.toContain('Chwilowy błąd');
  });
});
