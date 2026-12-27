
import {
  Component,
  OnInit,
  ChangeDetectorRef,
  inject
} from '@angular/core';

import { AuthStore } from '../../core/auth.store';

import { FormsModule } from '@angular/forms';

import {
  ActivatedRoute,
  RouterLink
} from '@angular/router';

import {
  ForumService,
  ForumPost,
  ForumComment
} from '../../core/forum.service';

import { UserAvatar } from '../../shared/user-avatar/user-avatar';
import { VoteButtons } from '../../shared/vote-buttons/vote-buttons';
import { ReportDialog } from '../../shared/report-dialog/report-dialog/report-dialog';

@Component({
  selector: 'app-post-details',
  standalone: true,
  imports: [
    FormsModule,
    RouterLink,
    UserAvatar,
    VoteButtons,
    ReportDialog
  ],
  templateUrl: './post-details.html',
  styleUrl: './post-details.css'
})
export class PostDetails implements OnInit {

  post: ForumPost | null = null;

  comments: ForumComment[] = [];

  highlightedCommentId: string | null = null;

  newComment = '';

  loading = true;
  loadingComments = false;
  submitting = false;

  error = '';
  commentError = '';

  postId = '';

  // Zgłaszanie treści
  reportSent = false;

  private auth = inject(AuthStore);

  constructor(
    private route: ActivatedRoute,
    private forumService: ForumService,
    private cdr: ChangeDetectorRef
  ) {}

  // ============================
  // STATUS LOGOWANIA
  // ============================

  get isLoggedIn(): boolean {
    return this.auth.isLoggedIn();
  }

  // ============================
  // ID ZALOGOWANEGO UŻYTKOWNIKA
  // (do ukrycia "Zgłoś" przy własnej treści)
  // ============================

  get currentUserId(): string | null {
    return this.auth.user()?.userId ?? null;
  }

  // ============================
  // INICJALIZACJA
  // ============================

  ngOnInit(): void {

    // fragment adresu (#comment-<id>) wskazuje zgłoszony komentarz
    this.route.fragment.subscribe(f => {
      this.highlightedCommentId =
        f?.startsWith('comment-') ? f.substring('comment-'.length) : null;
    });

    this.route.paramMap.subscribe(params => {

      this.postId = params.get('id') ?? '';

      this.post = null;
      this.comments = [];
      this.newComment = '';

      this.error = '';
      this.commentError = '';

      this.reportSent = false;

      this.loading = true;
      this.loadingComments = false;

      if (!this.postId) {

        this.loading = false;
        this.error = 'Nieprawidłowy adres posta.';

        this.cdr.markForCheck();
        return;
      }

      this.loadPost();
      this.loadComments();

      this.cdr.markForCheck();
    });
  }

  // ============================
  // POBIERANIE POSTA Z BAZY
  // ============================

  loadPost(): void {

    this.loading = true;
    this.error = '';

    this.forumService.getPost(this.postId).subscribe({

      next: post => {

        this.post = post;
        this.loading = false;

        this.cdr.markForCheck();
      },

      error: err => {

        this.loading = false;
        this.post = null;

        if (err.status === 404) {

          this.error = 'Nie znaleziono posta.';

        } else if (err.status === 0) {

          this.error =
            'Nie można połączyć się z backendem.';

        } else {

          this.error =
            'Nie udało się pobrać posta.';
        }

        this.cdr.markForCheck();
      }
    });
  }

  // ============================
  // POBIERANIE KOMENTARZY
  // ============================

  loadComments(): void {

    this.loadingComments = true;
    this.commentError = '';

    this.forumService.getComments(this.postId).subscribe({

      next: comments => {

        this.comments = comments;
        this.loadingComments = false;

        this.cdr.markForCheck();

        // przewiń do zgłoszonego komentarza, jeśli wskazany w adresie
        if (this.highlightedCommentId) {
          setTimeout(() => {
            document
              .getElementById('comment-' + this.highlightedCommentId)
              ?.scrollIntoView({ behavior: 'smooth', block: 'center' });
          }, 100);
        }
      },

      error: err => {

        this.loadingComments = false;

        if (err.status === 0) {

          this.commentError =
            'Nie można połączyć się z backendem.';

        } else {

          this.commentError =
            'Nie udało się pobrać komentarzy.';
        }

        this.cdr.markForCheck();
      }
    });
  }

  // ============================
  // DODAWANIE KOMENTARZA
  // ============================

  addComment(): void {

    this.commentError = '';

    if (this.submitting) {
      return;
    }

    if (!this.isLoggedIn) {

      this.commentError =
        'Musisz się zalogować, aby dodać komentarz.';

      this.cdr.markForCheck();
      return;
    }

    if (!this.post) {

      this.commentError =
        'Nie udało się odnaleźć posta.';

      this.cdr.markForCheck();
      return;
    }

    if (this.post.isLocked) {

      this.commentError =
        'Komentowanie tego posta jest zablokowane.';

      this.cdr.markForCheck();
      return;
    }

    const content = this.newComment.trim();

    if (!content) {

      this.commentError =
        'Wpisz treść komentarza.';

      this.cdr.markForCheck();
      return;
    }

    if (content.length > 2000) {

      this.commentError =
        'Komentarz może mieć maksymalnie 2000 znaków.';

      this.cdr.markForCheck();
      return;
    }

    this.submitting = true;
    this.cdr.markForCheck();

    this.forumService.createComment(
      this.postId,
      content
    ).subscribe({

      next: () => {

        this.newComment = '';
        this.submitting = false;

        // Odświeżenie komentarzy
        this.loadComments();

        // Aktualizacja licznika komentarzy
        this.loadPost();

        this.cdr.markForCheck();
      },

      error: err => {

        this.submitting = false;

        if (err.status === 401) {

          this.commentError =
            'Sesja wygasła. Zaloguj się ponownie.';

        } else if (err.status === 400) {

          this.commentError =
            err.error?.message ||
            'Nieprawidłowa treść komentarza.';

        } else if (err.status === 0) {

          this.commentError =
            'Nie można połączyć się z backendem.';

        } else {

          this.commentError =
            err.error?.message ||
            'Nie udało się dodać komentarza.';
        }

        this.cdr.markForCheck();
      }
    });
  }

  // ============================
  // FORMATOWANIE DATY
  // ============================

  formatDate(date: string): string {

    if (!date) {
      return '';
    }

    const parsedDate = new Date(date);

    if (isNaN(parsedDate.getTime())) {
      return '';
    }

    return parsedDate.toLocaleString('pl-PL');
  }
}