
import { Component, OnInit, ChangeDetectorRef, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { HttpClient } from '@angular/common/http';
import { Router, RouterLink } from '@angular/router';
import { API_URL } from '../../core/api';
import { AccountSecurity } from './account-security/account-security';
import { AuthStore } from '../../core/auth.store';
import { ForumService, ReputationInfo } from '../../core/forum.service';

interface UserProfile {
  id: string;
  username: string;
  bio: string | null;
  avatarFilename: string | null;
}

interface UserPost {
  id: string;
  title: string;
  createdAt: string;
  category: string;
  score: number;
}

interface UserComment {
  id: string;
  content: string;
  createdAt: string;
  postId: string;
  postTitle: string;
  score: number;
}

@Component({
  selector: 'app-profile',
  standalone: true,
  imports: [FormsModule, RouterLink, AccountSecurity],
  templateUrl: './profile.html',
  styleUrl: './profile.css'
})
export class Profile implements OnInit {

  profile: UserProfile | null = null;

  username = '';
  bio = '';

  posts: UserPost[] = [];
  comments: UserComment[] = [];

  selectedFile: File | null = null;

  loading = true;
  loadingPosts = true;
  loadingComments = true;

  saving = false;
  uploading = false;

  error = '';
  postsError = '';
  commentsError = '';
  success = '';

  avatarVersion = Date.now();

  reputation: ReputationInfo | null = null;
  private forumService = inject(ForumService);

  private auth = inject(AuthStore);

  constructor(
    private http: HttpClient,
    private router: Router,
    private cdr: ChangeDetectorRef
  ) {}

  ngOnInit(): void {
    if (!this.auth.isLoggedIn()) {
      this.router.navigateByUrl('/login');
      return;
    }

    this.loadProfile();
    this.loadPosts();
    this.loadComments();
  }

  loadProfile(): void {
    this.loading = true;
    this.error = '';

    this.http.get<UserProfile>(
      `${API_URL}/api/profile`
    ).subscribe({
      next: profile => {
        this.profile = profile;
        this.username = profile.username;
        this.bio = profile.bio || '';
        this.loading = false;
        this.loadReputation(profile.id);

        this.auth.setUsername(profile.username);

        this.cdr.markForCheck();
      },

      error: err => {
        this.profile = null;
        this.loading = false;

        if (err.status === 401) {
          this.error = 'Sesja wygasła lub brak autoryzacji (401). Zaloguj się ponownie.';
        } else if (err.status === 403) {
          this.error = 'Brak uprawnień do profilu (403).';
        } else if (err.status === 0) {
          this.error = 'Nie można połączyć się z backendem.';
        } else {
          this.error = `Nie udało się pobrać profilu. HTTP ${err.status}.`;
        }

        console.error('Błąd pobierania profilu:', err);
        this.cdr.markForCheck();
      }
    });
  }

  saveProfile(): void {
    if (this.saving || !this.profile) return;

    this.error = '';
    this.success = '';

    const username = this.username.trim();
    const bio = this.bio.trim();

    // ta sama reguła co przy rejestracji: bez @ i kropek nick nie może udawać cudzego e-maila
    if (!/^[A-Za-z0-9_]{3,30}$/.test(username)) {
      this.error = 'Nazwa użytkownika musi mieć 3–30 znaków i może zawierać tylko litery, cyfry i _.';
      return;
    }

    if (bio.length > 500) {
      this.error = 'Opis może mieć maksymalnie 500 znaków.';
      return;
    }

    this.saving = true;

    this.http.put<UserProfile>(
      `${API_URL}/api/profile`,
      { username, bio }
    ).subscribe({
      next: profile => {
        this.profile = profile;
        this.username = profile.username;
        this.bio = profile.bio || '';
        this.saving = false;

        this.auth.setUsername(profile.username);

        this.success = 'Profil został zapisany.';
        this.cdr.markForCheck();
      },

      error: err => {
        this.saving = false;
        this.error =
          err.error?.message ||
          err.error?.error ||
          'Nie udało się zapisać profilu.';

        this.cdr.markForCheck();
      }
    });
  }

  loadReputation(userId: string): void {
    this.forumService.getReputation(userId).subscribe({
      next: reputation => {
        this.reputation = reputation;
        this.cdr.markForCheck();
      },
      error: () => {
        this.reputation = null;
        this.cdr.markForCheck();
      }
    });
  }

  signed(value: number): string {
    return value > 0 ? `+${value}` : `${value}`;
  }

  onFileSelected(event: Event): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];

    this.error = '';
    this.success = '';
    this.selectedFile = null;

    if (!file) return;

    const allowedTypes = [
      'image/jpeg',
      'image/png',
      'image/webp'
    ];

    if (!allowedTypes.includes(file.type)) {
      this.error = 'Dozwolone formaty: JPG, PNG, WebP.';
      input.value = '';
      return;
    }

    if (file.size > 2 * 1024 * 1024) {
      this.error = 'Zdjęcie może mieć maksymalnie 2 MB.';
      input.value = '';
      return;
    }

    this.selectedFile = file;
  }

  uploadAvatar(): void {
    if (!this.selectedFile || this.uploading) return;

    this.error = '';
    this.success = '';

    const formData = new FormData();
    formData.append('File', this.selectedFile);

    this.uploading = true;

    this.http.post<{
      message: string;
      avatarFilename: string;
    }>(
      `${API_URL}/api/profile/avatar`,
      formData
    ).subscribe({
      next: response => {
        this.uploading = false;
        this.selectedFile = null;

        if (this.profile) {
          this.profile = {
            ...this.profile,
            avatarFilename: response.avatarFilename
          };
        }

        this.avatarVersion = Date.now();
        this.success = 'Awatar został zmieniony.';

        // Aktualizacja headera
        window.dispatchEvent(new Event('forum-user-updated'));

        this.cdr.markForCheck();
      },

      error: err => {
        this.uploading = false;
        this.error =
          err.error?.message ||
          'Nie udało się przesłać awatara.';

        this.cdr.markForCheck();
      }
    });
  }

  get avatarUrl(): string {
    if (!this.profile?.id || !this.profile.avatarFilename) {
      return '';
    }

    return `${API_URL}/api/profile/avatar/${encodeURIComponent(this.profile.id)}?v=${this.avatarVersion}`;
  }

  loadPosts(): void {
    this.loadingPosts = true;
    this.postsError = '';

    this.http.get<UserPost[]>(
      `${API_URL}/api/profile/posts`
    ).subscribe({
      next: posts => {
        this.posts = posts;
        this.loadingPosts = false;
        this.cdr.markForCheck();
      },

      error: err => {
        this.loadingPosts = false;
        this.postsError = `Nie udało się pobrać historii postów (HTTP ${err.status}).`;
        this.cdr.markForCheck();
      }
    });
  }

  loadComments(): void {
    this.loadingComments = true;
    this.commentsError = '';

    this.http.get<UserComment[]>(
      `${API_URL}/api/profile/comments`
    ).subscribe({
      next: comments => {
        this.comments = comments;
        this.loadingComments = false;
        this.cdr.markForCheck();
      },

      error: err => {
        this.loadingComments = false;
        this.commentsError = `Nie udało się pobrać komentarzy (HTTP ${err.status}).`;
        this.cdr.markForCheck();
      }
    });
  }

  formatDate(date: string): string {
    if (!date) return '';

    const parsedDate = new Date(date);

    if (isNaN(parsedDate.getTime())) return '';

    return parsedDate.toLocaleString('pl-PL');
  }
}