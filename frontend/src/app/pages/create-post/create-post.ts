import { ChangeDetectorRef, Component, OnInit, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';

import {
  ForumService,
  ForumCategory
} from '../../core/forum.service';
import { AuthStore } from '../../core/auth.store';

@Component({
  selector: 'app-create-post',
  standalone: true,
  imports: [FormsModule, RouterLink],
  templateUrl: './create-post.html',
  styleUrl: './create-post.css'
})
export class CreatePost implements OnInit {

  title = '';
  content = '';
  categoryId = '';

  categories: ForumCategory[] = [];

  loading = false;
  loadingCategories = true;
  error = '';

  private auth = inject(AuthStore);
  // aplikacja działa bez zone.js: po odpowiedzi serwera widok trzeba odświeżyć ręcznie
  private cdr = inject(ChangeDetectorRef);

  constructor(
    private forumService: ForumService,
    private router: Router
  ) {}

  ngOnInit(): void {
    if (!this.auth.isLoggedIn()) {
      this.router.navigateByUrl('/login');
      return;
    }

    this.forumService.getCategories().subscribe({
      next: categories => {
        this.categories = categories;
        this.loadingCategories = false;
        this.cdr.markForCheck();
      },
      error: () => {
        this.loadingCategories = false;
        this.error = 'Nie udało się pobrać kategorii.';
        this.cdr.markForCheck();
      }
    });
  }

  submit(): void {
    this.error = '';

    const title = this.title.trim();
    const content = this.content.trim();

    if (!title || !content || !this.categoryId) {
      this.error = 'Wypełnij wszystkie pola.';
      return;
    }

    if (title.length > 200) {
      this.error = 'Tytuł nie może przekraczać 200 znaków.';
      return;
    }

    if (content.length > 10000) {
      this.error = 'Treść posta może mieć maksymalnie 10000 znaków.';
      return;
    }

    if (!this.categories.some(c => c.id === this.categoryId)) {
      this.error = 'Wybierz prawidłową kategorię.';
      return;
    }

    this.loading = true;

    this.forumService.createPost({
      title,
      content,
      categoryId: this.categoryId
    }).subscribe({
      next: response => {
        this.loading = false;

        this.router.navigate(['/post', response.id]);
      },
      error: err => {
        this.loading = false;

        if (err.status === 401) {
          this.error = 'Sesja wygasła. Zaloguj się ponownie.';
        } else {
          this.error =
            err.error?.message ||
            'Nie udało się utworzyć posta.';
        }

        this.cdr.markForCheck();
      }
    });
  }
}