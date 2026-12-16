import {
  Component,
  OnInit,
  OnDestroy,
  ChangeDetectorRef,
  signal
} from '@angular/core';

import { HttpClient } from '@angular/common/http';

import {
  Router,
  RouterLink,
  NavigationEnd
} from '@angular/router';

import { filter, Subscription } from 'rxjs';

import { API_URL } from '../../core/api';

interface HeaderProfile {
  id: string;
  username: string;
  avatarFilename: string | null;
}

@Component({
  selector: 'app-header',
  standalone: true,
  imports: [RouterLink],
  templateUrl: './header.html',
  styleUrl: './header.css'
})
export class Header implements OnInit, OnDestroy {

  isLoggedIn = signal(false);
  isModerator = signal(false);
  username = signal('');

  avatarUrl = signal('');

  private routerSubscription?: Subscription;
  private profileSubscription?: Subscription;

  constructor(
    private router: Router,
    private http: HttpClient,
    private cdr: ChangeDetectorRef
  ) {}

  ngOnInit(): void {

    this.updateUser();

    this.routerSubscription = this.router.events
      .pipe(
        filter(event => event instanceof NavigationEnd)
      )
      .subscribe(() => {
        this.updateUser();
      });

    window.addEventListener(
      'forum-user-updated',
      this.handleUserUpdated
    );
  }

  private readonly handleUserUpdated = (): void => {
    this.updateUser();
  };

  // ODCZYT STANU LOGOWANIA

  updateUser(): void {

    const token = localStorage.getItem('accessToken');
    const role = localStorage.getItem('role');
    const savedUsername = localStorage.getItem('username');

    this.isLoggedIn.set(!!token);

    this.isModerator.set(
      !!token &&
      (role === 'moderator' || role === 'admin')
    );

    this.username.set(
      token ? (savedUsername || '') : ''
    );

    this.profileSubscription?.unsubscribe();

    if (!token) {
      this.avatarUrl.set('');
      this.cdr.markForCheck();
      return;
    }

    this.loadHeaderProfile();
  }

  // POBIERANIE PROFILU I AWATARA

  loadHeaderProfile(): void {

    this.profileSubscription = this.http.get<HeaderProfile>(
      `${API_URL}/api/profile`
    ).subscribe({

      next: (profile) => {

        if (!localStorage.getItem('accessToken')) {
          return;
        }

        this.username.set(profile.username);

        localStorage.setItem(
          'username',
          profile.username
        );

        if (profile.id && profile.avatarFilename) {

          const version = Date.now();

          this.avatarUrl.set(
            `${API_URL}/api/profile/avatar/${encodeURIComponent(profile.id)}?v=${version}`
          );

        } else {

          this.avatarUrl.set('');

        }

        this.cdr.markForCheck();
      },

      error: (err) => {

        console.error(
          'Nie udało się pobrać profilu do headera:',
          err
        );

        this.avatarUrl.set('');
        this.cdr.markForCheck();
      }
    });
  }

  // OBSŁUGA BŁĘDNEGO ZDJĘCIA

  onAvatarError(): void {
    this.avatarUrl.set('');
    this.cdr.markForCheck();
  }

  // WYLOGOWANIE

  logout(): void {

    this.profileSubscription?.unsubscribe();

    localStorage.removeItem('accessToken');
    localStorage.removeItem('role');
    localStorage.removeItem('username');

    this.isLoggedIn.set(false);
    this.isModerator.set(false);
    this.username.set('');
    this.avatarUrl.set('');

    this.router.navigateByUrl('/login');
  }

  // CZYSZCZENIE SUBSKRYPCJI

  ngOnDestroy(): void {

    this.routerSubscription?.unsubscribe();
    this.profileSubscription?.unsubscribe();

    window.removeEventListener(
      'forum-user-updated',
      this.handleUserUpdated
    );
  }
}