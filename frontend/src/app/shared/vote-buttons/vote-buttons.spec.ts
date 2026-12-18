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
} from '../../testing/test-helpers';
import { VoteButtons } from './vote-buttons';

describe('VoteButtons', () => {
  beforeEach(setupTestBed);
  afterEach(() => http().verify());

  const show = (inputs = {}) =>
    render(VoteButtons, {
      target: 'post',
      targetId: 'p1',
      authorId: 'ania-id',
      upvotes: 3,
      downvotes: 1,
      ...inputs,
    });

  const active = (f: Awaited<ReturnType<typeof show>>) => texts(f, '.vote.active');

  it.each([
    [3, 1, '+2', 'positive'],
    [1, 3, '-2', 'negative'],
  ])('👍 %i, 👎 %i -> wynik %s', async (upvotes, downvotes, score, cssClass) => {
    const fixture = await show({ upvotes, downvotes });

    expect(texts(fixture, '.score')).toEqual([score]);
    expect(all(fixture, '.score')[0].classList).toContain(cssClass);
  });

  it('wynik zerowy nie ma znaku ani koloru', async () => {
    const fixture = await show({ upvotes: 2, downvotes: 2 });

    expect(texts(fixture, '.score')).toEqual(['0']);
    expect(all(fixture, '.score.positive, .score.negative')).toHaveLength(0);
  });

  it('oddaje głos i pokazuje stan z serwera', async () => {
    signIn();
    const fixture = await show();

    await click(fixture, '👍');
    const request = respond('PUT', '/api/posts/p1/vote', {
      upvotes: 10,
      downvotes: 1,
      score: 9,
      myVote: 1,
    });
    await fixture.whenStable();

    expect(request.body).toEqual({ value: 1 });
    expect(active(fixture)).toEqual(['👍 10']);
    expect(texts(fixture, '.score')).toEqual(['+9']);
  });

  it('ponowne kliknięcie wycofuje głos', async () => {
    signIn();
    const fixture = await show({ target: 'comment', targetId: 'c1', myVote: -1 });
    expect(active(fixture)).toEqual(['👎 1']);

    await click(fixture, '👎');
    respond('DELETE', '/api/comments/c1/vote', {
      upvotes: 3,
      downvotes: 0,
      score: 3,
      myVote: null,
    });
    await fixture.whenStable();

    expect(active(fixture)).toEqual([]);
  });

  it('gość dostaje prośbę o zalogowanie, a żądanie nie jest wysyłane', async () => {
    const fixture = await show();

    await click(fixture, '👍');

    expect(text(fixture)).toContain('Zaloguj się, aby oceniać.');
  });

  it.each([
    ['post', 'Nie możesz oceniać własnych postów.'],
    ['comment', 'Nie możesz oceniać własnych komentarzy.'],
  ])('nie pozwala oceniać własnych treści: %s', async (target, message) => {
    signIn();
    const fixture = await show({ target, authorId: 'me' });

    await click(fixture, '👍');

    expect(text(fixture)).toContain(message);
  });

  it('blokuje przyciski, dopóki serwer nie odpowie', async () => {
    signIn();
    const fixture = await show();

    await click(fixture, '👍');
    expect(all(fixture, 'button:disabled')).toHaveLength(2);
    fixture.componentInstance.vote(-1); // drugie kliknięcie w tym czasie jest ignorowane

    respond('PUT', '/api/posts/p1/vote', { upvotes: 4, downvotes: 1, score: 3, myVote: 1 });
    await fixture.whenStable();
    expect(all(fixture, 'button:disabled')).toHaveLength(0);
  });

  it('po błędzie pokazuje komunikat i zostawia poprzedni stan', async () => {
    signIn();
    const fixture = await show();

    await click(fixture, '👍');
    respond('PUT', '/api/posts/p1/vote', { error: 'Jesteś wyciszony' }, 403);
    await fixture.whenStable();

    expect(text(fixture)).toContain('Jesteś wyciszony');
    expect(texts(fixture, '.score')).toEqual(['+2']);
    expect(active(fixture)).toEqual([]);
  });
});
