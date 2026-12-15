import { Component, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [RouterLink, FormsModule],
  templateUrl: './login.html',
  styleUrl: './login.css'
})
export class Login {
  login = '';
  password = '';
  error = signal('');
  loading = signal(false);

  constructor(private http: HttpClient, private router: Router) {}

  submit() {
    this.error.set('');
    this.loading.set(true);
    this.http
      .post<{ accessToken: string; role: string; username: string }>(
        'http://localhost:5211/api/auth/login',
        { login: this.login, password: this.password }
      )
      .subscribe({
        next: (r) => {
          localStorage.setItem('accessToken', r.accessToken);
          localStorage.setItem('role', (r.role ?? '').toLowerCase());
          localStorage.setItem('username', r.username ?? '');
          this.loading.set(false);
          const role = (r.role ?? '').toLowerCase();
          this.router.navigateByUrl(role === 'moderator' || role === 'admin' ? '/moderator' : '/');
        },
        error: (e) => {
          this.loading.set(false);
          this.error.set(e?.error?.error ?? 'Nie udało się zalogować.');
        }
      });
  }
}