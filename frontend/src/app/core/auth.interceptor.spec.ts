import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { authResponse, http, respond, setupTestBed, signIn } from '../testing/test-helpers';
import { API_URL } from './api';
import { AuthStore } from './auth.store';

describe('authInterceptor', () => {
  beforeEach(setupTestBed);
  afterEach(() => http().verify());

  const get = (url: string) => {
    const result: { body?: unknown; error?: HttpErrorResponse } = {};
    TestBed.inject(HttpClient)
      .get(url)
      .subscribe({ next: (b) => (result.body = b), error: (e) => (result.error = e) });
    return result;
  };

  it('dołącza token do żądań API', () => {
    signIn();
    get(`${API_URL}/api/posts`);

    const request = respond('GET', '/api/posts', []);

    expect(request.headers.get('Authorization')).toBe('Bearer token-1');
    expect(request.withCredentials).toBe(false);
  });

  it('nie wysyła tokenu do obcych serwerów', () => {
    signIn();
    get('https://example.com/dane');

    const call = http().expectOne('https://example.com/dane');
    expect(call.request.headers.has('Authorization')).toBe(false);
    call.flush({});
  });

  it('gość wysyła żądania bez nagłówka', () => {
    get(`${API_URL}/api/posts`);
    expect(respond('GET', '/api/posts', []).headers.has('Authorization')).toBe(false);
  });

  it('po 401 odświeża token i ponawia żądanie z nowym', () => {
    signIn();
    const result = get(`${API_URL}/api/profile`);

    respond('GET', '/api/profile', null, 401);
    respond('POST', '/api/auth/refresh', authResponse({ accessToken: 'token-2' }));
    const retried = respond('GET', '/api/profile', { id: 'me' });

    expect(retried.headers.get('Authorization')).toBe('Bearer token-2');
    expect(result.body).toEqual({ id: 'me' });
  });

  it('gdy odświeżenie się nie uda, zwraca pierwotny błąd i wylogowuje', () => {
    signIn();
    const result = get(`${API_URL}/api/profile`);

    respond('GET', '/api/profile', null, 401);
    respond('POST', '/api/auth/refresh', null, 401);

    expect(result.error?.status).toBe(401);
    expect(TestBed.inject(AuthStore).isLoggedIn()).toBe(false);
  });

  it('ponawia żądanie tylko raz', () => {
    signIn();
    const result = get(`${API_URL}/api/profile`);

    respond('GET', '/api/profile', null, 401);
    respond('POST', '/api/auth/refresh', authResponse());
    respond('GET', '/api/profile', null, 401);

    expect(result.error?.status).toBe(401); // a verify() potwierdza brak kolejnych żądań
  });

  it('nie odświeża tokenu po innych błędach ani gdy użytkownik jest gościem', () => {
    const asGuest = get(`${API_URL}/api/profile`);
    respond('GET', '/api/profile', null, 401);
    expect(asGuest.error?.status).toBe(401);

    signIn();
    const forbidden = get(`${API_URL}/api/reports`);
    respond('GET', '/api/reports', null, 403);
    expect(forbidden.error?.status).toBe(403);
  });
});
