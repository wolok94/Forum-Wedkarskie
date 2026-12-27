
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

  selectedCategory = '';   // id kategorii; pusty = wszystkie
  searchText = '';

  // =====================================
  // STRONY LISTY
  // =====================================

  readonly pageSizes = [10, 20, 50];
  page = 1;
  pageSize = 10;
  totalCount = 0;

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
  // POBIERANIE POSTÓW (z wyszukiwaniem po stronie serwera)
  // =====================================

  loadPosts(): void {
    this.loading = true;
    this.error = '';

    this.forumService.getPosts({
      search: this.searchText || undefined,
      categoryId: this.selectedCategory || undefined,
      page: this.page,
      pageSize: this.pageSize
    }).subscribe({

      next: (result) => {
        // strona zniknęła, bo w międzyczasie ubyło postów – przechodzimy na ostatnią
        if (result.items.length === 0 && this.page > 1 && result.totalCount > 0) {
          this.page = Math.ceil(result.totalCount / this.pageSize);
          this.loadPosts();
          return;
        }

        this.posts = result.items;
        this.totalCount = result.totalCount;
        this.loading = false;

        this.cdr.markForCheck();
      },

      error: (err) => {
        this.posts = [];
        this.totalCount = 0;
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
  // WYBÓR KATEGORII
  // (filtruje serwer – inaczej filtr działałby tylko na bieżącej stronie)
  // =====================================

  selectCategory(categoryId: string): void {
    this.selectedCategory = categoryId;
    this.page = 1;
    this.loadPosts();
  }

  // =====================================
  // STRONY LISTY
  // =====================================

  get totalPages(): number {
    return Math.max(1, Math.ceil(this.totalCount / this.pageSize));
  }

  goToPage(page: number): void {
    if (page < 1 || page > this.totalPages || page === this.page) {
      return;
    }

    this.page = page;
    this.loadPosts();
  }

  changePageSize(size: number): void {
    if (!this.pageSizes.includes(size)) {
      return;
    }

    this.pageSize = size;
    this.page = 1;
    this.loadPosts();
  }

  // =====================================
  // WYSZUKIWANIE
  // =====================================

  search(value: string): void {
    this.searchText = value.trim();
    this.page = 1;
    this.loadPosts();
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