
import {
  Component,
  OnInit,
  ChangeDetectorRef,
  inject
} from '@angular/core';

import { AuthStore } from '../../core/auth.store';

import {
  Router,
  RouterLink
} from '@angular/router';

import {
  ForumService,
  ForumPost,
  ForumCategory
} from '../../core/forum.service';

import { UserAvatar } from '../../shared/user-avatar/user-avatar';

@Component({
  selector: 'app-home',
  standalone: true,
  imports: [
    RouterLink,
    UserAvatar
  ],
  templateUrl: './home.html',
  styleUrl: './home.css'
})
export class Home implements OnInit {

  // =====================================
  // POSTY I KATEGORIE
  // =====================================

  posts: ForumPost[] = [];
  categories: ForumCategory[] = [];

  // =====================================
  // WYSZUKIWANIE I FILTROWANIE
  // =====================================

  selectedCategory = '';
  searchText = '';

  // =====================================
  // ŁADOWANIE I BŁĘDY
  // =====================================

  loading = true;
  loadingCategories = true;

  error = '';
  categoriesError = '';

  private auth = inject(AuthStore);

  constructor(
    private router: Router,
    private forumService: ForumService,
    private cdr: ChangeDetectorRef
  ) {}

  // =====================================
  // INICJALIZACJA
  // =====================================

  ngOnInit(): void {
    this.loadPosts();
    this.loadCategories();
  }

  // =====================================
  // LOGOWANIE
  // =====================================

  get isLoggedIn(): boolean {
    return this.auth.isLoggedIn();
  }

  // =====================================
  // UPRAWNIENIA MODERATORA
  // =====================================

  get isModerator(): boolean {
    return this.auth.isModerator();
  }

  // =====================================
  // WYLOGOWANIE
  // =====================================

  logout(): void {
    this.auth.logout().subscribe(() => this.router.navigateByUrl('/login'));
  }

  // =====================================
  // POBIERANIE POSTÓW
  // =====================================

  loadPosts(): void {
    this.loading = true;
    this.error = '';

    this.forumService.getPosts().subscribe({

      next: (posts) => {
        this.posts = posts;
        this.loading = false;

        this.cdr.markForCheck();
      },

      error: (err) => {
        this.posts = [];
        this.loading = false;

        if (err.status === 0) {
          this.error =
            'Nie można połączyć się z backendem.';
        } else {
          this.error =
            'Nie udało się pobrać postów.';
        }

        this.cdr.markForCheck();
      }
    });
  }

  // =====================================
  // POBIERANIE KATEGORII
  // =====================================

  loadCategories(): void {
    this.loadingCategories = true;
    this.categoriesError = '';

    this.forumService.getCategories().subscribe({

      next: (categories) => {
        this.categories = categories;
        this.loadingCategories = false;

        this.cdr.markForCheck();
      },

      error: () => {
        this.categories = [];
        this.loadingCategories = false;

        this.categoriesError =
          'Nie udało się pobrać kategorii.';

        this.cdr.markForCheck();
      }
    });
  }

  // =====================================
  // FILTROWANIE POSTÓW
  // =====================================

  get filteredPosts(): ForumPost[] {
    const query = this.searchText
      .trim()
      .toLowerCase();

    return this.posts.filter(post => {

      const matchesCategory =
        !this.selectedCategory ||
        post.category === this.selectedCategory;

      const matchesSearch =
        !query ||
        post.title.toLowerCase().includes(query) ||
        post.content.toLowerCase().includes(query);

      return matchesCategory && matchesSearch;
    });
  }

  // =====================================
  // WYBÓR KATEGORII
  // =====================================

  selectCategory(category: string): void {
    this.selectedCategory = category;
    this.cdr.markForCheck();
  }

  // =====================================
  // WYSZUKIWANIE
  // =====================================

  search(value: string): void {
    this.searchText = value;
    this.cdr.markForCheck();
  }

  // =====================================
  // FORMATOWANIE DATY
  // =====================================

  formatDate(date: string): string {
    if (!date) {
      return '';
    }

    const parsedDate = new Date(date);

    if (isNaN(parsedDate.getTime())) {
      return '';
    }

    return parsedDate.toLocaleDateString('pl-PL');
  }

  // =====================================
  // SKRACANIE TREŚCI POSTA
  // =====================================

  getExcerpt(content: string): string {
    if (!content) {
      return '';
    }

    if (content.length <= 160) {
      return content;
    }

    return content.substring(0, 160) + '...';
  }
}