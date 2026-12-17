import { Component, OnDestroy, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { API_URL } from '../../core/api';

interface AuthResponse {
  accessToken: string;
  role: string;
  username: string;
}

interface TwoFactorChallenge {
  requiresTwoFactor: true;
  challengeId: string;
  maskedEmail: string;
}

type LoginResponse = AuthResponse | TwoFactorChallenge;

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [RouterLink, FormsModule],
  templateUrl: './login.html',
  styleUrl: './login.css'
})
export class Login implements OnDestroy {
  login = '';
  password = '';
  code = '';

  step = signal<'password' | 'code'>('password');
  maskedEmail = signal('');
  error = signal('');
  info = signal('');
  loading = signal(false);
  resendIn = signal(0);

  private challengeId = '';
  private resendTimer?: ReturnType<typeof setInterval>;

  constructor(private http: HttpClient, private router: Router) {}

  ngOnDestroy(): void {
    clearInterval(this.resendTimer);
  }

  submit(resend = false) {
    this.error.set('');
    this.info.set('');
    this.loading.set(true);
    this.http
      .post<LoginResponse>(`${API_URL}/api/auth/login`, { login: this.login, password: this.password })
      .subscribe({
        next: (r) => {
          this.loading.set(false);
          if ('requiresTwoFactor' in r && r.requiresTwoFactor) {
            this.challengeId = r.challengeId;
            this.maskedEmail.set(r.maskedEmail);
            this.code = '';
            this.step.set('code');
            this.startResendCooldown(60);
            if (resend) this.info.set('Wysłano nowy kod.');
          } else {
            this.finishLogin(r as AuthResponse);
          }
        },
        error: (e) => {
          this.loading.set(false);
          this.error.set(e?.error?.error ?? 'Nie udało się zalogować.');
          if (e?.status === 429 && e?.error?.retryAfterSeconds) {
            this.startResendCooldown(e.error.retryAfterSeconds);
          }
        }
      });
  }

  submitCode() {
    this.error.set('');
    this.info.set('');
    this.loading.set(true);
    this.http
      .post<AuthResponse>(`${API_URL}/api/auth/login/2fa`, {
        challengeId: this.challengeId,
        code: this.code.trim()
      })
      .subscribe({
        next: (r) => {
          this.loading.set(false);
          this.finishLogin(r);
        },
        error: (e) => {
          this.loading.set(false);
          this.error.set(e?.error?.error ?? this.firstValidationError(e) ?? 'Nieprawidłowy kod.');
        }
      });
  }

  resendCode() {
    if (this.resendIn() > 0 || this.loading()) return;
    this.submit(true);
  }

  back() {
    clearInterval(this.resendTimer);
    this.resendIn.set(0);
    this.step.set('password');
    this.password = '';
    this.code = '';
    this.challengeId = '';
    this.error.set('');
    this.info.set('');
  }

  private finishLogin(r: AuthResponse) {
    const role = (r.role ?? '').toLowerCase();
    localStorage.setItem('accessToken', r.accessToken);
    localStorage.setItem('role', role);
    localStorage.setItem('username', r.username ?? '');
    this.password = '';
    this.router.navigateByUrl(role === 'moderator' || role === 'admin' ? '/moderator' : '/');
  }

  private startResendCooldown(seconds: number) {
    clearInterval(this.resendTimer);
    this.resendIn.set(seconds);
    this.resendTimer = setInterval(() => {
      const left = this.resendIn() - 1;
      this.resendIn.set(Math.max(left, 0));
      if (left <= 0) clearInterval(this.resendTimer);
    }, 1000);
  }

  private firstValidationError(e: any): string | undefined {
    const errors = e?.error?.errors;
    if (!errors) return undefined;
    const first = Object.values(errors)[0] as string[] | undefined;
    return first?.[0];
  }
}
