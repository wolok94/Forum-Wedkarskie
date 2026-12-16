import { Component, signal } from '@angular/core';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';

@Component({
  selector: 'app-register',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './register.html',
  styleUrl: './register.css'
})
export class Register {
  username = '';
  email = '';
  password = '';
  confirmPassword = '';
  errors = signal<string[]>([]);
  loading = signal(false);

  constructor(private http: HttpClient, private router: Router) {}

  submit() {
    this.errors.set([]);

    if (this.password !== this.confirmPassword) {
      this.errors.set(['Hasła nie są takie same.']);
      return;
    }

    this.loading.set(true);
    this.http
      .post<{ accessToken: string; role: string; username: string }>(
        'http://localhost:5211/api/auth/register',
        { username: this.username, email: this.email, password: this.password }
      )
      .subscribe({
        next: (r) => {
          localStorage.setItem('accessToken', r.accessToken);
          localStorage.setItem('role', (r.role ?? '').toLowerCase());
          localStorage.setItem('username', r.username ?? '');
          this.loading.set(false);
          this.router.navigateByUrl('/');
        },
        error: (e) => {
          this.loading.set(false);
          const body = e?.error;
          if (body?.errors) {
            this.errors.set((Object.values(body.errors) as string[][]).flat());
          } else if (body?.error) {
            this.errors.set([body.error]);
          } else {
            this.errors.set(['Nie udało się utworzyć konta.']);
          }
        }
      });
  }
}