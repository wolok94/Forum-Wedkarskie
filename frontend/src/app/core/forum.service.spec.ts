import { TestBed } from '@angular/core/testing';
import { http, respond, setupTestBed } from '../testing/test-helpers';
import { ForumService } from './forum.service';

describe('ForumService', () => {
  let service: ForumService;

  beforeEach(() => {
    setupTestBed();
    service = TestBed.inject(ForumService);
  });

  afterEach(() => http().verify());

  it('getPosts wysyła frazę bez zbędnych spacji, a pustą pomija', () => {
    service.getPosts({ search: '  szczupak ' }).subscribe();
    respond('GET', '/api/posts?search=szczupak', []);

    service.getPosts({ search: '   ' }).subscribe();
    respond('GET', '/api/posts', []);

    service.getPosts().subscribe();
    respond('GET', '/api/posts', []);
  });

  it('getPosts wysyła kategorię i numer strony', () => {
    service.getPosts({ search: 'karp', categoryId: 'k1', page: 2, pageSize: 20 }).subscribe();
    respond('GET', '/api/posts?search=karp&categoryId=k1&page=2&pageSize=20', []);
  });

  it('pobiera post, kategorie, komentarze i reputację z właściwych adresów', () => {
    service.getPost('p1').subscribe();
    respond('GET', '/api/posts/p1', {});

    service.getCategories().subscribe();
    respond('GET', '/api/posts/categories', []);

    service.getComments('p1').subscribe();
    respond('GET', '/api/posts/p1/comments', []);

    service.getReputation('u1').subscribe();
    respond('GET', '/api/users/u1/reputation', {});
  });

  it('wysyła nowy post i komentarz', () => {
    const data = { title: 'T', content: 'C', categoryId: 'k1' };
    service.createPost(data).subscribe();
    expect(respond('POST', '/api/posts', { id: 'p1' }).body).toEqual(data);

    service.createComment('p1', 'Hej').subscribe();
    expect(respond('POST', '/api/posts/p1/comments', {}).body).toEqual({ content: 'Hej' });
  });

  it.each([
    ['post', '/api/posts/x1/vote'],
    ['comment', '/api/comments/x1/vote'],
  ] as const)('głosuje i wycofuje głos: %s', (target, path) => {
    service.vote(target, 'x1', -1).subscribe();
    expect(respond('PUT', path, {}).body).toEqual({ value: -1 });

    service.unvote(target, 'x1').subscribe();
    respond('DELETE', path, {});
  });

  it('koduje identyfikatory w adresie', () => {
    service.getPost('a/b?c').subscribe();
    respond('GET', '/api/posts/a%2Fb%3Fc', {});
  });

  it('getAvatarUrl zwraca pusty tekst bez użytkownika', () => {
    expect(service.getAvatarUrl('')).toBe('');
    expect(service.getAvatarUrl('u1')).toMatch(/\/api\/profile\/avatar\/u1$/);
  });
});
