import { ComponentFixture } from '@angular/core/testing';
import {
  all,
  button,
  click,
  failConnection,
  http,
  post,
  render,
  respond,
  setupTestBed,
  signIn,
  text,
  texts,
  type,
} from '../../testing/test-helpers';
import { Home } from './home';

describe('Home', () => {
  beforeEach(setupTestBed);
  afterEach(() => http().verify());

  const categories = [
    { id: 'k1', name: 'Spinning' },
    { id: 'k2', name: 'Grunt' },
  ];

  const page = (items: unknown[], totalCount = items.length, pageNo = 1, pageSize = 10) => ({
    items,
    totalCount,
    page: pageNo,
    pageSize,
  });
  const firstPage = '/api/posts?page=1&pageSize=10';

  async function show(
    posts = [post()],
    totalCount = posts.length,
  ): Promise<ComponentFixture<Home>> {
    const fixture = await render(Home);
    respond('GET', firstPage, page(posts, totalCount));
    respond('GET', '/api/posts/categories', categories);
    await fixture.whenStable();
    return fixture;
  }

  it('pokazuje posty z licznikami i oznaczeniami', async () => {
    const fixture = await show([
      post({ isPinned: true, isLocked: true, upvotes: 5, downvotes: 2, score: 3, comments: 7 }),
    ]);

    const card = texts(fixture, '.post-card')[0];
    for (const part of ['Szczupak na Wiśle', 'ania', 'Przypięty', 'Zamknięty', '💬 7', '+3'])
      expect(card).toContain(part);
    expect(all(fixture, '.post-link')[0].getAttribute('href')).toBe('/post/p1');
  });

  it('filtruje posty po kategorii na serwerze i wraca na pierwszą stronę', async () => {
    const fixture = await show([post(), post({ id: 'p2' })], 30);
    await click(fixture, 'Następna');
    respond('GET', '/api/posts?page=2&pageSize=10', page([post()], 30, 2));
    await fixture.whenStable();

    await click(fixture, 'Grunt');
    respond(
      'GET',
      '/api/posts?categoryId=k2&page=1&pageSize=10',
      page([post({ id: 'p3', title: 'Zanęta na leszcza', category: 'Grunt' })]),
    );
    await fixture.whenStable();
    expect(texts(fixture, 'h3')).toEqual(['Zanęta na leszcza']);

    await click(fixture, 'Wszystkie');
    respond('GET', firstPage, page([post(), post({ id: 'p2' })]));
    await fixture.whenStable();
    expect(texts(fixture, 'h3')).toHaveLength(2);
  });

  describe('strony listy', () => {
    it('przechodzi na następną i poprzednią stronę', async () => {
      const fixture = await show([post()], 25);
      expect(text(fixture)).toContain('Strona 1 z 3');
      expect(
        all(fixture, '.pagination button').map((b) => (b as HTMLButtonElement).disabled),
      ).toEqual([true, false]);

      await click(fixture, 'Następna');
      respond('GET', '/api/posts?page=2&pageSize=10', page([post()], 25, 2));
      await fixture.whenStable();
      expect(text(fixture)).toContain('Strona 2 z 3');

      await click(fixture, '‹ Poprzednia');
      respond('GET', firstPage, page([post()], 25));
      await fixture.whenStable();
      expect(text(fixture)).toContain('Strona 1 z 3');
    });

    it('na ostatniej stronie nie pozwala iść dalej', async () => {
      const fixture = await show([post()], 25);
      fixture.componentInstance.goToPage(3);
      respond('GET', '/api/posts?page=3&pageSize=10', page([post()], 25, 3));
      await fixture.whenStable();

      expect(button(fixture, 'Następna').disabled).toBe(true);
      fixture.componentInstance.goToPage(4); // http().verify() w afterEach potwierdza brak żądania
    });

    it.each([20, 50])(
      'zmiana liczby postów na stronie na %i wraca na pierwszą stronę',
      async (size) => {
        const fixture = await show([post()], 120);
        await click(fixture, 'Następna');
        respond('GET', '/api/posts?page=2&pageSize=10', page([post()], 120, 2));
        await fixture.whenStable();

        await type(fixture, '.page-size select', String(size));
        respond('GET', `/api/posts?page=1&pageSize=${size}`, page([post()], 120, 1, size));
        await fixture.whenStable();

        expect(text(fixture)).toContain(`Strona 1 z ${Math.ceil(120 / size)}`);
      },
    );

    it('gdy strona opustoszeje, przechodzi na ostatnią istniejącą', async () => {
      const fixture = await show([post()], 25);
      fixture.componentInstance.goToPage(3);
      respond('GET', '/api/posts?page=3&pageSize=10', page([], 20, 3));
      respond('GET', '/api/posts?page=2&pageSize=10', page([post()], 20, 2));
      await fixture.whenStable();

      expect(text(fixture)).toContain('Strona 2 z 2');
    });

    it('bez postów nie pokazuje stron', async () => {
      expect(all(await show([]), '.pagination')).toHaveLength(0);
    });
  });

  it('wyszukuje na serwerze i informuje o braku wyników', async () => {
    const fixture = await show();

    await type(fixture, 'input[type=search]', '  karp ');
    await click(fixture, 'Szukaj');
    respond('GET', '/api/posts?search=karp&page=1&pageSize=10', page([]));
    await fixture.whenStable();

    expect(text(fixture)).toContain('Brak wyników dla „karp”.');
  });

  it('bez postów pokazuje pusty stan', async () => {
    expect(text(await show([]))).toContain('Brak tematów do wyświetlenia.');
  });

  it('rozróżnia brak połączenia od błędu serwera', async () => {
    const fixture = await render(Home);
    failConnection(firstPage);
    respond('GET', '/api/posts/categories', null, 500);
    await fixture.whenStable();
    expect(text(fixture)).toContain('Nie można połączyć się z backendem.');
    expect(text(fixture)).toContain('Nie udało się pobrać kategorii.');

    fixture.componentInstance.loadPosts();
    respond('GET', firstPage, null, 500);
    await fixture.whenStable();
    expect(text(fixture)).toContain('Nie udało się pobrać postów.');
  });

  it('"Nowy temat" prowadzi gościa do logowania, a zalogowanego do formularza', async () => {
    const fixture = await show();
    const link = () => all(fixture, '.create-post-btn')[0].getAttribute('href');
    expect(link()).toBe('/login');

    signIn();
    await fixture.whenStable();
    expect(link()).toBe('/post/create');
  });

  it('skraca treść dłuższą niż 160 znaków', async () => {
    const home = (await show()).componentInstance;

    expect(home.getExcerpt('a'.repeat(160))).toBe('a'.repeat(160));
    expect(home.getExcerpt('a'.repeat(161))).toBe('a'.repeat(160) + '...');
    expect(home.getExcerpt('')).toBe('');
  });

  it('formatuje datę po polsku, a błędną pomija', async () => {
    const home = (await show()).componentInstance;

    expect(home.formatDate('2026-12-05T12:00:00Z')).toBe('5.12.2026');
    expect(home.formatDate('to nie data')).toBe('');
    expect(home.formatDate('')).toBe('');
  });
});
