import { ComponentFixture } from '@angular/core/testing';
import {
  all,
  button,
  click,
  currentUrl,
  http,
  render,
  respond,
  setupTestBed,
  signIn,
  text,
  type,
} from '../../testing/test-helpers';
import { CreatePost } from './create-post';

describe('CreatePost', () => {
  beforeEach(setupTestBed);
  afterEach(() => http().verify());

  async function show(): Promise<ComponentFixture<CreatePost>> {
    signIn();
    const fixture = await render(CreatePost);
    respond('GET', '/api/posts/categories', [{ id: 'k1', name: 'Spinning' }]);
    await fixture.whenStable();
    return fixture;
  }

  const fill = (page: CreatePost, changes: Partial<CreatePost> = {}) =>
    Object.assign(page, { title: ' Tytuł ', content: ' Treść ', categoryId: 'k1', ...changes });

  it('gościa przenosi na stronę logowania', async () => {
    const fixture = await render(CreatePost);

    expect(currentUrl()).toBe('/login');
  });

  it('wysyła post bez zbędnych spacji i otwiera go', async () => {
    const fixture = await show();
    fill(fixture.componentInstance);

    fixture.componentInstance.submit();
    const request = respond('POST', '/api/posts', { id: 'p9' }, 201);
    await fixture.whenStable();

    expect(request.body).toEqual({ title: 'Tytuł', content: 'Treść', categoryId: 'k1' });
    expect(currentUrl()).toBe('/post/p9');
  });

  it.each([
    [{ title: '   ' }, 'Wypełnij wszystkie pola.'],
    [{ content: '' }, 'Wypełnij wszystkie pola.'],
    [{ categoryId: '' }, 'Wypełnij wszystkie pola.'],
    [{ title: 'a'.repeat(201) }, 'Tytuł nie może przekraczać 200 znaków.'],
    [{ content: 'a'.repeat(10001) }, 'Treść posta może mieć maksymalnie 10000 znaków.'],
    [{ categoryId: 'nieznana' }, 'Wybierz prawidłową kategorię.'],
  ])('nie wysyła błędnych danych (%#)', async (changes, message) => {
    const page = (await show()).componentInstance;
    fill(page, changes);

    page.submit(); // http().verify() w afterEach potwierdza brak żądania

    expect(page.error).toBe(message);
  });

  it.each([
    [401, null, 'Sesja wygasła. Zaloguj się ponownie.'],
    [403, { message: 'Jesteś wyciszony' }, 'Jesteś wyciszony'],
    [500, null, 'Nie udało się utworzyć posta.'],
  ])('HTTP %i zamienia na komunikat', async (status, body, message) => {
    const page = (await show()).componentInstance;
    fill(page);

    page.submit();
    respond('POST', '/api/posts', body, status);
    if (status === 401) respond('POST', '/api/auth/refresh', null, 401);

    expect(page.error).toBe(message);
    expect(page.loading).toBe(false);
  });

  // Dwa testy niżej: aplikacja działa bez zone.js, więc po odpowiedzi serwera widok trzeba odświeżyć ręcznie
  // (cdr.markForCheck() albo signal()). Bez tego lista kategorii zostawała zablokowana, a przycisk stał na "Publikowanie...".
  it('po pobraniu kategorii od razu odblokowuje formularz', async () => {
    const fixture = await show();

    expect((all(fixture, 'select')[0] as HTMLSelectElement).disabled).toBe(false);
    expect(all(fixture, 'option')).toHaveLength(2);
  });

  it('pokazuje na stronie błąd zwrócony przez serwer', async () => {
    const fixture = await show();
    await type(fixture, '#title', 'Tytuł');
    await type(fixture, '#content', 'Treść');
    await type(fixture, '#category', 'k1');

    await click(fixture, 'Opublikuj post');
    respond('POST', '/api/posts', { message: 'Jesteś wyciszony' }, 403);
    await fixture.whenStable();

    expect(text(fixture)).toContain('Jesteś wyciszony');
    expect(button(fixture, 'Opublikuj post').disabled).toBe(false);
  });
});
