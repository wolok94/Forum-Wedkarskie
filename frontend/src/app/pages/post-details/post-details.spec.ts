import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import {
  all,
  click,
  comment,
  failConnection,
  http,
  post,
  respond,
  setupTestBed,
  signIn,
  text,
  texts,
  type,
} from '../../testing/test-helpers';
import { PostDetails } from './post-details';

describe('PostDetails', () => {
  let page: PostDetails;
  let fixture: ComponentFixture<unknown>;

  beforeEach(() => {
    setupTestBed();
    TestBed.inject(Router).resetConfig([{ path: 'post/:id', component: PostDetails }]);
  });

  afterEach(() => http().verify());

  // strona czyta id i #fragment z adresu, więc wchodzimy na nią przez prawdziwy router
  async function open(url = '/post/p1') {
    const harness = await RouterTestingHarness.create();
    page = await harness.navigateByUrl(url, PostDetails);
    fixture = harness.fixture;
  }

  async function show(postData = post(), comments = [comment()], url?: string) {
    await open(url);
    respond('GET', '/api/posts/p1', postData);
    respond('GET', '/api/posts/p1/comments', comments);
    await fixture.whenStable();
  }

  it('pokazuje post z komentarzami', async () => {
    await show(post({ comments: 1 }));

    expect(texts(fixture, 'h1')).toEqual(['Szczupak na Wiśle']);
    expect(text(fixture)).toContain('Komentarze (1)');
    expect(texts(fixture, '.comment > p')).toEqual(['Na wobler']);
  });

  it.each([
    [404, 'Nie znaleziono posta.'],
    [500, 'Nie udało się pobrać posta.'],
  ])('błąd %i posta zamienia na komunikat', async (status, message) => {
    await open();
    respond('GET', '/api/posts/p1', null, status);
    respond('GET', '/api/posts/p1/comments', null, status);
    await fixture.whenStable();

    expect(text(fixture)).toContain(message);
    expect(page.commentError).toBe('Nie udało się pobrać komentarzy.');
  });

  it('informuje o braku połączenia', async () => {
    await open();
    failConnection('/api/posts/p1');
    failConnection('/api/posts/p1/comments');
    await fixture.whenStable();

    expect(text(fixture)).toContain('Nie można połączyć się z backendem.');
  });

  it('wyróżnia komentarz wskazany w adresie (link ze zgłoszeń)', async () => {
    await show(post(), [comment(), comment({ id: 'c2' })], '/post/p1#comment-c2');

    expect(all(fixture, '.comment-highlight').map((e) => e.id)).toEqual(['comment-c2']);
  });

  describe('dodawanie komentarza', () => {
    it('gość widzi zachętę do zalogowania zamiast formularza', async () => {
      await show();

      expect(all(fixture, 'textarea')).toHaveLength(0);
      expect(text(fixture)).toContain('Aby dodać komentarz, musisz się zalogować.');
      page.addComment();
      expect(page.commentError).toBe('Musisz się zalogować, aby dodać komentarz.');
    });

    it('pod zamkniętym tematem nie ma formularza', async () => {
      signIn();
      await show(post({ isLocked: true }));

      expect(all(fixture, 'textarea')).toHaveLength(0);
      page.newComment = 'Hej';
      page.addComment();
      expect(page.commentError).toBe('Komentowanie tego posta jest zablokowane.');
    });

    it('wysyła komentarz, czyści pole i odświeża listę', async () => {
      signIn();
      await show(post(), []);
      await type(fixture, 'textarea', '  Super!  ');

      await click(fixture, 'Dodaj komentarz');
      const request = respond('POST', '/api/posts/p1/comments', {}, 201);
      respond('GET', '/api/posts/p1/comments', [comment({ content: 'Super!' })]);
      respond('GET', '/api/posts/p1', post({ comments: 1 }));
      await fixture.whenStable();

      expect(request.body).toEqual({ content: 'Super!' });
      expect(page.newComment).toBe('');
      expect(texts(fixture, '.comment > p')).toEqual(['Super!']);
      expect(text(fixture)).toContain('Komentarze (1)');
    });

    it('nie wysyła pustego komentarza', async () => {
      signIn();
      await show();
      await type(fixture, 'textarea', '   ');

      await click(fixture, 'Dodaj komentarz');

      expect(text(fixture)).toContain('Wpisz treść komentarza.');
    });

    it('nie wysyła komentarza dłuższego niż 2000 znaków', async () => {
      signIn();
      await show();
      await type(fixture, 'textarea', 'a'.repeat(2001));

      await click(fixture, 'Dodaj komentarz');

      expect(text(fixture)).toContain('Komentarz może mieć maksymalnie 2000 znaków.');
    });

    it.each([
      [400, null, 'Nieprawidłowa treść komentarza.'],
      [401, null, 'Sesja wygasła. Zaloguj się ponownie.'],
      [403, { message: 'Jesteś wyciszony' }, 'Jesteś wyciszony'],
      [500, null, 'Nie udało się dodać komentarza.'],
    ])('HTTP %i zamienia na komunikat i zachowuje tekst', async (status, body, message) => {
      signIn();
      await show();
      page.newComment = 'Mój długi komentarz';

      page.addComment();
      respond('POST', '/api/posts/p1/comments', body, status);
      if (status === 401) respond('POST', '/api/auth/refresh', null, 401);

      expect(page.commentError).toBe(message);
      expect(page.newComment).toBe('Mój długi komentarz');
      expect(page.submitting).toBe(false);
    });
  });

  describe('zgłaszanie', () => {
    it('gość nie widzi przycisków "Zgłoś"', async () => {
      await show();
      expect(all(fixture, 'app-report-dialog')).toHaveLength(0);
    });

    it('zalogowany może zgłosić cudzą treść, ale nie własną', async () => {
      signIn();
      await show(post({ authorId: 'me' }), [comment(), comment({ id: 'c2', authorId: 'me' })]);

      expect(all(fixture, '.post-content app-report-dialog')).toHaveLength(0);
      expect(all(fixture, '.comment app-report-dialog')).toHaveLength(1);
    });

    it('po wysłaniu zgłoszenia dziękuje', async () => {
      signIn();
      await show(post(), []);

      await click(fixture, 'Zgłoś');
      await click(fixture, 'Wyślij zgłoszenie');
      respond('POST', '/api/reports', {});
      await fixture.whenStable();

      expect(text(fixture)).toContain('Dziękujemy, zgłoszenie zostało wysłane');
    });
  });

  it('formatDate zwraca pusty tekst dla błędnej daty', async () => {
    await show();
    expect(page.formatDate('')).toBe('');
    expect(page.formatDate('xyz')).toBe('');
    expect(page.formatDate('2026-12-05T12:00:00Z')).toContain('5.12.2026');
  });
});
