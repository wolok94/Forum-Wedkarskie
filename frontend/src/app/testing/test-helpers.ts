import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, Type } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { API_URL } from '../core/api';
import { authInterceptor } from '../core/auth.interceptor';
import { AuthResponse, AuthStore } from '../core/auth.store';
import { ForumComment, ForumPost } from '../core/forum.service';

// Wspólne narzędzia testów (używane tylko przez pliki *.spec.ts).
// Żaden test nie łączy się z backendem: HttpTestingController przechwytuje żądania,
// a test sam decyduje, co "odpowie serwer".

@Component({ template: '' })
class EmptyPage {}

export function setupTestBed(): void {
  TestBed.configureTestingModule({
    providers: [
      // każdy adres prowadzi do pustej strony – po nawigacji sprawdzamy currentUrl()
      provideRouter([{ path: '**', component: EmptyPage }]),
      provideHttpClient(withInterceptors([authInterceptor])),
      provideHttpClientTesting(),
    ],
  });
}

export const http = () => TestBed.inject(HttpTestingController);
export const currentUrl = () => TestBed.inject(Router).url;

export const authResponse = (changes: Partial<AuthResponse> = {}): AuthResponse => ({
  accessToken: 'token-1',
  expiresAt: '2030-01-01T00:00:00Z',
  userId: 'me',
  username: 'marek',
  role: 'user',
  ...changes,
});

export const signIn = (role = 'user') =>
  TestBed.inject(AuthStore).setSession(authResponse({ role }));

// odpowiedź serwera na oczekujące żądanie; zwraca je, żeby test mógł sprawdzić np. body
export function respond(method: string, path: string, body: unknown, status = 200) {
  const call = http().expectOne(
    (r) => r.method === method && r.urlWithParams === `${API_URL}${path}`,
    `${method} ${path}`,
  );
  call.flush(body as object, { status, statusText: `HTTP ${status}` });
  return call.request;
}

export const failConnection = (path: string) =>
  http().expectOne(`${API_URL}${path}`).error(new ProgressEvent('error'));

export async function render<T>(
  type: Type<T>,
  inputs: Record<string, unknown> = {},
): Promise<ComponentFixture<T>> {
  const fixture = TestBed.createComponent(type);
  for (const [name, value] of Object.entries(inputs)) fixture.componentRef.setInput(name, value);
  // czekamy, aż strona się narysuje, ZANIM test odeśle odpowiedź serwera – tak jak w przeglądarce,
  // gdzie sieć zawsze ma opóźnienie (inaczej testy nie wykryją, że widok się nie odświeżył)
  await fixture.whenStable();
  return fixture;
}

// --- praca z DOM ---

type Rendered = ComponentFixture<unknown>;

export const text = (f: Rendered): string =>
  (f.nativeElement as HTMLElement).textContent!.replace(/\s+/g, ' ').trim();

export const all = (f: Rendered, selector: string) =>
  Array.from((f.nativeElement as HTMLElement).querySelectorAll<HTMLElement>(selector));

export const texts = (f: Rendered, selector: string) =>
  all(f, selector).map((e) => e.textContent!.replace(/\s+/g, ' ').trim());

export function button(f: Rendered, label: string): HTMLButtonElement {
  const found = all(f, 'button').find((b) => b.textContent!.trim().startsWith(label));
  if (!found) throw new Error(`Nie ma przycisku "${label}"`);
  return found as HTMLButtonElement;
}

export async function click(f: Rendered, label: string): Promise<void> {
  button(f, label).click();
  await f.whenStable();
}

export async function type(f: Rendered, selector: string, value: string): Promise<void> {
  const input = all(f, selector)[0] as HTMLInputElement;
  input.value = value;
  input.dispatchEvent(new Event(input.tagName === 'SELECT' ? 'change' : 'input'));
  await f.whenStable();
}

// --- dane ---

export const post = (changes: Partial<ForumPost> = {}): ForumPost => ({
  id: 'p1',
  title: 'Szczupak na Wiśle',
  content: 'Na co bierze?',
  author: 'ania',
  authorId: 'ania-id',
  authorAvatarFilename: null,
  category: 'Spinning',
  createdAt: '2026-12-01T10:00:00Z',
  isPinned: false,
  isLocked: false,
  comments: 0,
  upvotes: 0,
  downvotes: 0,
  score: 0,
  myVote: null,
  ...changes,
});

export const comment = (changes: Partial<ForumComment> = {}): ForumComment => ({
  id: 'c1',
  postId: 'p1',
  content: 'Na wobler',
  author: 'tomek',
  authorId: 'tomek-id',
  authorAvatarFilename: null,
  createdAt: '2026-12-01T11:00:00Z',
  upvotes: 0,
  downvotes: 0,
  score: 0,
  myVote: null,
  ...changes,
});
