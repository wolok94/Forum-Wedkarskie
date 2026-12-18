import {
  all,
  click,
  http,
  render,
  respond,
  setupTestBed,
  text,
  type,
} from '../../../testing/test-helpers';
import { ReportDialog } from './report-dialog';

describe('ReportDialog', () => {
  beforeEach(setupTestBed);
  afterEach(() => http().verify());

  const isOpen = (f: Awaited<ReturnType<typeof open>>) => all(f, '.dialog').length === 1;

  async function open(inputs: Record<string, unknown> = { postId: 'p1' }) {
    const fixture = await render(ReportDialog, inputs);
    await click(fixture, 'Zgłoś');
    return fixture;
  }

  it('otwiera się po kliknięciu i zamyka po anulowaniu', async () => {
    const fixture = await open();
    expect(isOpen(fixture)).toBe(true);

    await click(fixture, 'Anuluj');
    expect(isOpen(fixture)).toBe(false);
  });

  it('wysyła zgłoszenie posta, zamyka się i informuje rodzica', async () => {
    const fixture = await open();
    const reported = vi.fn();
    fixture.componentInstance.reported.subscribe(reported);
    await type(fixture, 'select', 'Abuse');
    await type(fixture, 'textarea', '  obelgi  ');

    await click(fixture, 'Wyślij');
    const request = respond('POST', '/api/reports', {});
    await fixture.whenStable();

    expect(request.body).toEqual({ postId: 'p1', reason: 'Abuse', description: 'obelgi' });
    expect(reported).toHaveBeenCalledTimes(1);
    expect(isOpen(fixture)).toBe(false);
  });

  it('wysyła zgłoszenie komentarza z pustym opisem jako null', async () => {
    const fixture = await open({ commentId: 'c1' });

    await click(fixture, 'Wyślij');

    expect(respond('POST', '/api/reports', {}).body).toEqual({
      commentId: 'c1',
      reason: 'Spam',
      description: null,
    });
  });

  it('przy powodzie "Inne" wymaga opisu', async () => {
    const fixture = await open();
    await type(fixture, 'select', 'Other');

    await click(fixture, 'Wyślij');

    expect(text(fixture)).toContain('opis jest wymagany');
  });

  it.each([
    [{ error: 'Już zgłosiłeś tę treść.' }, 409, 'Już zgłosiłeś tę treść.'],
    [{ errors: { Description: ['Opis za długi.'] } }, 400, 'Opis za długi.'],
    [null, 500, 'Nie udało się wysłać zgłoszenia.'],
  ])('pokazuje błąd serwera: %o', async (body, status, message) => {
    const fixture = await open();

    await click(fixture, 'Wyślij');
    respond('POST', '/api/reports', body, status);
    await fixture.whenStable();

    expect(isOpen(fixture)).toBe(true);
    expect(text(fixture)).toContain(message);
  });

  it('po ponownym otwarciu formularz jest pusty', async () => {
    const fixture = await open();
    await type(fixture, 'select', 'Other');
    await click(fixture, 'Wyślij'); // błąd: brak opisu
    await click(fixture, 'Anuluj');

    await click(fixture, 'Zgłoś');

    expect(fixture.componentInstance.reason()).toBe('Spam');
    expect(text(fixture)).not.toContain('opis jest wymagany');
  });
});
