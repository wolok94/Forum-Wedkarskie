import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { API_URL } from './api';

// =====================================
// POSTY
// =====================================

export interface ForumPost {
  id: string;
  title: string;
  content: string;

  // Autor posta
  author: string;
  authorId: string;
  authorAvatarFilename: string | null;

  // Kategoria
  category: string;

  // Daty
  createdAt: string;
  updatedAt?: string | null;

  // Status posta
  isPinned: boolean;
  isLocked: boolean;

  // Statystyki
  comments: number;
  rating: number;
}

// =====================================
// KATEGORIE
// =====================================

export interface ForumCategory {
  id: string;
  name: string;
  description?: string | null;
}

// =====================================
// KOMENTARZE
// =====================================

export interface ForumComment {
  id: string;
  postId: string;
  content: string;

  // Autor komentarza
  author: string;
  authorId: string;
  authorAvatarFilename: string | null;

  // Daty
  createdAt: string;
  updatedAt?: string | null;
}

// =====================================
// SERWIS FORUM
// =====================================

@Injectable({
  providedIn: 'root'
})
export class ForumService {

  constructor(
    private http: HttpClient
  ) {}

  // =====================================
  // POBIERANIE WSZYSTKICH POSTÓW
  // =====================================

  getPosts() {

    return this.http.get<ForumPost[]>(
      `${API_URL}/api/posts`
    );
  }

  // =====================================
  // POBIERANIE POJEDYNCZEGO POSTA
  // =====================================

  getPost(id: string) {

    return this.http.get<ForumPost>(
      `${API_URL}/api/posts/${encodeURIComponent(id)}`
    );
  }

  // =====================================
  // POBIERANIE KATEGORII
  // =====================================

  getCategories() {

    return this.http.get<ForumCategory[]>(
      `${API_URL}/api/posts/categories`
    );
  }

  // =====================================
  // TWORZENIE NOWEGO POSTA
  // =====================================

  createPost(data: {
    title: string;
    content: string;
    categoryId: string;
  }) {

    return this.http.post<{ id: string }>(
      `${API_URL}/api/posts`,
      data
    );
  }

  // =====================================
  // POBIERANIE KOMENTARZY
  // =====================================

  getComments(postId: string) {

    return this.http.get<ForumComment[]>(
      `${API_URL}/api/posts/${encodeURIComponent(postId)}/comments`
    );
  }

  // =====================================
  // DODAWANIE KOMENTARZA
  // =====================================

  createComment(
    postId: string,
    content: string
  ) {

    return this.http.post<ForumComment>(
      `${API_URL}/api/posts/${encodeURIComponent(postId)}/comments`,
      {
        content
      }
    );
  }

  // =====================================
  // POBIERANIE ADRESU AWATARA
  // =====================================

  getAvatarUrl(userId: string): string {

    if (!userId) {
      return '';
    }

    return `${API_URL}/api/profile/avatar/${encodeURIComponent(userId)}`;
  }
}