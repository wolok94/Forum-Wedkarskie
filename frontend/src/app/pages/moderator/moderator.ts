import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ModerationService, ModerationUser, SanctionType } from './moderation.service';
import { AuthStore } from '../../core/auth.store';

@Component({
  selector: 'app-moderator',
  imports: [FormsModule],
  templateUrl: './moderator.html',
  styleUrl: './moderator.css',
})
export class Moderator {
  private auth = inject(AuthStore);

  logout() {
    this.auth.logout().subscribe(() => (window.location.href = '/login'));
  }

  private api = inject(ModerationService);

  users = signal<ModerationUser[]>([]);
  types = signal<SanctionType[]>([]);
  error = signal('');
  selected = signal<ModerationUser | null>(null);
  kind = signal<'Mute' | 'Ban'>('Mute');
  kindTypes = computed(() => this.types().filter(t => t.kind === this.kind()));

  search = '';
  typeId = '';
  reason = '';
  duration: number | null = null;

  constructor() {
    this.api.types().subscribe({ next: t => this.types.set(t), error: e => this.fail(e) });
    this.load();
  }

  load() {
    this.error.set('');
    this.api.users(this.search).subscribe({ next: u => this.users.set(u), error: e => this.fail(e) });
  }

  open(user: ModerationUser, kind: 'Mute' | 'Ban') {
    this.selected.set(user);
    this.kind.set(kind);
    this.typeId = this.kindTypes()[0]?.id ?? '';
    this.reason = '';
    this.duration = null;
    this.error.set('');
  }

  cancel() { this.selected.set(null); }

  // te same zasady co na serwerze: moderator cofa kary tylko zwykłym użytkownikom,
  // administrator także moderatorom; nikt nie cofa kary samemu sobie
  canRevoke(user: ModerationUser): boolean {
    const me = this.auth.user();
    if (!me || user.id === me.userId) return false;
    return user.role === 'user' || (me.role === 'admin' && user.role === 'moderator');
  }

  submit() {
    const user = this.selected();
    if (!user) return;
    this.error.set('');
    this.api.apply(user.id, {
      sanctionTypeId: this.typeId, reason: this.reason, durationMinutes: this.duration,
    }).subscribe({
      next: () => { this.selected.set(null); this.load(); },
      error: e => this.fail(e),
    });
  }

  revoke(sanctionId: string) {
    this.error.set('');
    this.api.revoke(sanctionId).subscribe({ next: () => this.load(), error: e => this.fail(e) });
  }

  private fail(e: any) {
    const msg = e?.error?.error ?? Object.values(e?.error?.errors ?? {}).flat().join(' ');
    this.error.set(msg || 'Wystąpił błąd.');
  }
}
