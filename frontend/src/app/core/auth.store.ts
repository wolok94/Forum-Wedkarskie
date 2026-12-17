import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Observable, catchError, finalize, map, of, shareReplay } from 'rxjs';
import { API_URL } from './api';

export interface AuthResponse {
  accessToken: string;
  expiresAt: string;
  userId: string;
  username: string;
  role: string;
}

export interface AuthUser {
  userId: string;
  username: string;
  role: string;
}

// Stan logowania. Access token trzymamy TYLKO w pamięci (nie w localStorage), więc skrypt wstrzyknięty
// na stronę (XSS) nie wykradnie trwałego dostępu do konta. Po odświeżeniu strony sesję odtwarza
// refresh() – przeglądarka wysyła wtedy ciasteczko HttpOnly, którego JavaScript nie widzi.
@Injectable({ providedIn: 'root' })
export class AuthStore {
  private readonly http = inject(HttpClient);

  private readonly token = signal<string | null>(null);
  readonly user = signal<AuthUser | null>(null);

  readonly isLoggedIn = computed(() => this.user() !== null);
  readonly isModerator = computed(() => {
    const role = this.user()?.role;
    return role === 'moderator' || role === 'admin';
  });

  private refreshInFlight?: Observable<boolean>;

  constructor() {
    // sprzątanie po starszej wersji, która trzymała token w localStorage
    for (const key of ['accessToken', 'role', 'username']) localStorage.removeItem(key);
  }

  get accessToken(): string | null {
    return this.token();
  }

  setSession(r: AuthResponse): void {
    this.token.set(r.accessToken);
    this.user.set({ userId: r.userId, username: r.username ?? '', role: (r.role ?? '').toLowerCase() });
    this.notify();
  }

  setUsername(username: string): void {
    const user = this.user();
    if (!user || user.username === username) return;
    this.user.set({ ...user, username });
    this.notify();
  }

  clear(): void {
    if (!this.user() && !this.token()) return;
    this.token.set(null);
    this.user.set(null);
    this.notify();
  }

  // Nowy access token z ciasteczka. Równoległe wywołania dzielą jedno żądanie – bez tego dwa naraz
  // wymieniłyby ten sam refresh token, a backend potraktowałby drugie jako kradzież i zakończył sesję.
  refresh(): Observable<boolean> {
    this.refreshInFlight ??= this.http
      .post<AuthResponse | null>(`${API_URL}/api/auth/refresh`, {}, { withCredentials: true })
      .pipe(
        map(r => {
          if (!r) {
            this.clear();
            return false;
          }
          this.setSession(r);
          return true;
        }),
        catchError(() => {
          this.clear();
          return of(false);
        }),
        finalize(() => (this.refreshInFlight = undefined)),
        shareReplay(1)
      );

    return this.refreshInFlight;
  }

  // kończy sesję także po stronie serwera – samo usunięcie tokenu w przeglądarce to za mało
  logout(): Observable<void> {
    return this.http.post(`${API_URL}/api/auth/logout`, {}, { withCredentials: true }).pipe(
      catchError(() => of(null)),
      map(() => this.clear())
    );
  }

  // header i inne komponenty nasłuchują tego zdarzenia, żeby odświeżyć stan logowania
  private notify(): void {
    window.dispatchEvent(new Event('forum-user-updated'));
  }
}
