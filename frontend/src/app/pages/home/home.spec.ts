import { ComponentFixture } from '@angular/core/testing';
import {
  all,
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

  async function show(posts = [post()]): Promise<ComponentFixture<Home>> {
    const fixture = await render(Home);
    respond('GET', '/api/posts', posts);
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

  it('filtruje posty po kategorii', async () => {
    const fixture = await show([
      post(),
      post({ id: 'p2', title: 'Zanęta na leszcza', category: 'Grunt' }),
    ]);

    await click(fixture, 'Grunt');
    expect(texts(fixture, 'h3')).toEqual(['Zanęta na leszcza']);

    await click(fixture, 'Wszystkie');
    expect(texts(fixture, 'h3')).toHaveLength(2);
  });

  it('wyszukuje na serwerze i informuje o braku wyników', async () => {
    const fixture = await show();

    await type(fixture, 'input[type=search]', '  karp ');
    await click(fixture, 'Szukaj');
    respond('GET', '/api/posts?search=karp', []);
    await fixture.whenStable();

    expect(text(fixture)).toContain('Brak wyników dla „karp”.');
  });

  it('bez postów pokazuje pusty stan', async () => {
    expect(text(await show([]))).toContain('Brak tematów do wyświetlenia.');
  });

  it('rozróżnia brak połączenia od błędu serwera', async () => {
    const fixture = await render(Home);
    failConnection('/api/posts');
    respond('GET', '/api/posts/categories', null, 500);
    await fixture.whenStable();
    expect(text(fixture)).toContain('Nie można połączyć się z backendem.');
    expect(text(fixture)).toContain('Nie udało się pobrać kategorii.');

    fixture.componentInstance.loadPosts();
    respond('GET', '/api/posts', null, 500);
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
