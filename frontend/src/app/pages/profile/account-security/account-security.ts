import { Component, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { HttpClient, HttpErrorResponse, HttpResponse } from '@angular/common/http';
import { API_URL } from '../../../core/api';

interface AccountInfo {
  email: string;
  twoFactorEnabled: boolean;
}

// Odpowiedź 202: operacja wymaga kodu, który właśnie wysłaliśmy mailem.
interface CodeRequired {
  requiresCode: true;
  maskedEmail: string;
  maskedCurrentEmail?: string | null;
  requiresCurrentEmailCode?: boolean;
}

type Section = 'twoFactor' | 'password' | 'email';

@Component({
  selector: 'app-account-security',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './account-security.html',
  styleUrl: './account-security.css'
})
export class AccountSecurity implements OnInit {
  private readonly url = `${API_URL}/api/account`;

  account = signal<AccountInfo | null>(null);
  busy = signal<Section | null>(null);
  success = signal('');
  errors = signal<Record<Section, string>>({ twoFactor: '', password: '', email: '' });

  // --- 2FA ---
  // 'enable' / 'disable' = kod został wysłany i czekamy na jego wpisanie
  tfStep = signal<'idle' | 'enable' | 'disable'>('idle');
  tfSentTo = signal('');
  tfPassword = '';
  tfCode = '';

  // --- zmiana hasła ---
  pwCodeSentTo = signal('');
  pwCurrent = '';
  pwNew = '';
  pwRepeat = '';
  pwCode = '';

  // --- zmiana e-maila ---
  emCodes = signal<CodeRequired | null>(null);
  emNew = '';
  emPassword = '';
  emNewCode = '';
  emCurrentCode = '';

  constructor(private http: HttpClient) {}

  ngOnInit(): void {
    this.http.get<AccountInfo>(this.url).subscribe({
      next: a => this.account.set(a),
      error: () => this.setError('twoFactor', 'Nie udało się pobrać ustawień konta.')
    });
  }

  // ========== 2FA ==========

  startEnable(): void {
    this.send('twoFactor', `${this.url}/2fa/setup`, {}, {
      codeSent: r => {
        this.tfStep.set('enable');
        this.tfSentTo.set(r.maskedEmail);
        this.tfCode = '';
      }
    });
  }

  confirmEnable(): void {
    this.send('twoFactor', `${this.url}/2fa/setup/confirm`, { code: this.tfCode.trim() }, {
      done: (a: AccountInfo) => {
        this.account.set(a);
        this.resetTwoFactor();
        this.success.set('Weryfikacja dwuetapowa została włączona.');
      }
    });
  }

  // pierwsze wywołanie (bez kodu) wysyła kod, drugie (z kodem) wyłącza 2FA
  disable(withCode: boolean): void {
    const body = { password: this.tfPassword, code: withCode ? this.tfCode.trim() : null };
    this.send('twoFactor', `${this.url}/2fa/disable`, body, {
      codeSent: r => {
        this.tfStep.set('disable');
        this.tfSentTo.set(r.maskedEmail);
        this.tfCode = '';
      },
      done: (a: AccountInfo) => {
        this.account.set(a);
        this.resetTwoFactor();
        this.success.set('Weryfikacja dwuetapowa została wyłączona.');
      }
    });
  }

  resetTwoFactor(): void {
    this.tfStep.set('idle');
    this.tfPassword = '';
    this.tfCode = '';
    this.setError('twoFactor', '');
  }

  // ========== HASŁO ==========

  changePassword(withCode: boolean): void {
    if (this.pwNew !== this.pwRepeat) {
      this.setError('password', 'Nowe hasła nie są identyczne.');
      return;
    }

    const body = {
      currentPassword: this.pwCurrent,
      newPassword: this.pwNew,
      code: withCode ? this.pwCode.trim() : null
    };

    this.send('password', `${this.url}/password`, body, {
      codeSent: r => {
        this.pwCodeSentTo.set(r.maskedEmail);
        this.pwCode = '';
      },
      done: () => {
        this.resetPassword();
        this.success.set('Hasło zostało zmienione.');
      }
    });
  }

  resetPassword(): void {
    this.pwCodeSentTo.set('');
    this.pwCurrent = this.pwNew = this.pwRepeat = this.pwCode = '';
    this.setError('password', '');
  }

  // ========== E-MAIL ==========

  changeEmail(withCodes: boolean): void {
    const body = {
      newEmail: this.emNew.trim(),
      password: this.emPassword,
      newEmailCode: withCodes ? this.emNewCode.trim() : null,
      currentEmailCode: withCodes && this.emCodes()?.requiresCurrentEmailCode ? this.emCurrentCode.trim() : null
    };

    this.send('email', `${this.url}/email`, body, {
      codeSent: r => {
        this.emCodes.set(r);
        this.emNewCode = '';
        this.emCurrentCode = '';
      },
      done: (a: AccountInfo) => {
        this.account.set(a);
        this.resetEmail();
        this.success.set(`Adres e-mail został zmieniony na ${a.email}.`);
      }
    });
  }

  emailCodesReady(): boolean {
    const codes = this.emCodes();
    if (!codes) return false;
    const ok = (c: string) => /^\d{6}$/.test(c.trim());
    return ok(this.emNewCode) && (!codes.requiresCurrentEmailCode || ok(this.emCurrentCode));
  }

  resetEmail(): void {
    this.emCodes.set(null);
    this.emNew = this.emPassword = this.emNewCode = this.emCurrentCode = '';
    this.setError('email', '');
  }

  // ========== wspólne ==========

  isCode(value: string): boolean {
    return /^\d{6}$/.test(value.trim());
  }

  private send(
    section: Section,
    url: string,
    body: unknown,
    handlers: { codeSent?: (r: CodeRequired) => void; done?: (r: any) => void }
  ): void {
    if (this.busy()) return;

    this.busy.set(section);
    this.success.set('');
    this.setError(section, '');

    this.http.post<any>(url, body, { observe: 'response' }).subscribe({
      next: (res: HttpResponse<any>) => {
        this.busy.set(null);
        if (res.status === 202 && res.body?.requiresCode) {
          handlers.codeSent?.(res.body as CodeRequired);
        } else {
          handlers.done?.(res.body);
        }
      },
      error: (e: HttpErrorResponse) => {
        this.busy.set(null);
        this.setError(section, this.errorMessage(e));
      }
    });
  }

  private setError(section: Section, message: string): void {
    this.errors.update(errors => ({ ...errors, [section]: message }));
  }

  private errorMessage(e: HttpErrorResponse): string {
    if (e.error?.error) return e.error.error;
    const validation = e.error?.errors as Record<string, string[]> | undefined;
    const first = validation ? Object.values(validation)[0]?.[0] : undefined;
    return first ?? 'Coś poszło nie tak. Spróbuj ponownie.';
  }
}
