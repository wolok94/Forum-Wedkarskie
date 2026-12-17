import { Component, computed, inject, input, linkedSignal, signal } from '@angular/core';
import { AuthStore } from '../../core/auth.store';
import { ForumService, VoteTarget } from '../../core/forum.service';

// Przyciski 👍/👎 z licznikami i wynikiem netto (👍 − 👎).
// Kliknięcie aktywnego przycisku wycofuje głos. Nie można oceniać własnych treści ani bez logowania.
@Component({
  selector: 'app-vote-buttons',
  standalone: true,
  templateUrl: './vote-buttons.html',
  styleUrl: './vote-buttons.css'
})
export class VoteButtons {
  target = input.required<VoteTarget>();
  targetId = input.required<string>();
  authorId = input.required<string>();

  upvotes = input(0);
  downvotes = input(0);
  myVote = input<number | null>(null);

  private auth = inject(AuthStore);
  private forum = inject(ForumService);

  // lokalny stan – startuje z danych rodzica, a po głosie bierze wynik z serwera
  state = linkedSignal(() => ({ up: this.upvotes(), down: this.downvotes(), mine: this.myVote() }));
  score = computed(() => this.state().up - this.state().down);

  busy = signal(false);
  error = signal('');

  private blockedReason = computed(() => {
    if (!this.auth.isLoggedIn()) return 'Zaloguj się, aby oceniać.';
    if (this.auth.user()?.userId === this.authorId()) {
      return this.target() === 'post' ? 'Nie możesz oceniać własnych postów.' : 'Nie możesz oceniać własnych komentarzy.';
    }
    return '';
  });

  canVote = computed(() => !this.blockedReason());

  title(value: 1 | -1): string {
    if (this.blockedReason()) return this.blockedReason();
    if (this.state().mine === value) return 'Kliknij ponownie, aby wycofać głos';
    return value === 1 ? 'Przydatne' : 'Nieprzydatne';
  }

  vote(value: 1 | -1): void {
    if (this.busy()) return;

    if (!this.canVote()) {
      this.error.set(this.blockedReason());
      return;
    }

    const withdraw = this.state().mine === value;
    const request = withdraw
      ? this.forum.unvote(this.target(), this.targetId())
      : this.forum.vote(this.target(), this.targetId(), value);

    this.busy.set(true);
    this.error.set('');

    request.subscribe({
      next: s => {
        this.state.set({ up: s.upvotes, down: s.downvotes, mine: s.myVote });
        this.busy.set(false);
      },
      error: e => {
        this.error.set(e?.error?.error ?? 'Nie udało się zapisać głosu.');
        this.busy.set(false);
      }
    });
  }
}
