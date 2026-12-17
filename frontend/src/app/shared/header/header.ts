import {
  Component,
  OnInit,
  OnDestroy,
  ChangeDetectorRef,
  signal,
  inject
} from '@angular/core';

import { HttpClient } from '@angular/common/http';

import {
  Router,
  RouterLink,
  NavigationEnd
} from '@angular/router';

import { filter, Subscription } from 'rxjs';

import { API_URL } from '../../core/api';
import { AuthStore } from '../../core/auth.store';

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

  private auth = inject(AuthStore);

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

    const user = this.auth.user();

    this.isLoggedIn.set(!!user);
    this.isModerator.set(this.auth.isModerator());
    this.username.set(user?.username ?? '');

    this.profileSubscription?.unsubscribe();

    if (!user) {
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

        if (!this.auth.isLoggedIn()) {
          return;
        }

        this.username.set(profile.username);

        // setUsername nic nie robi, gdy nazwa się nie zmieniła – nie zapętli to updateUser()
        this.auth.setUsername(profile.username);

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

    this.auth.logout().subscribe(() => {
      this.isLoggedIn.set(false);
      this.isModerator.set(false);
      this.username.set('');
      this.avatarUrl.set('');

      this.router.navigateByUrl('/login');
    });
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