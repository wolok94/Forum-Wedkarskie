import { Injectable } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { API_URL } from './api';

// =====================================
// POSTY
// =====================================

// Jedna strona listy postów – serwer zwraca je po 10, 20 albo 50
export interface PostPage {
  items: ForumPost[];
  totalCount: number;
  page: number;
  pageSize: number;
}

export interface PostQuery {
  search?: string;
  categoryId?: string;
  page?: number;
  pageSize?: number;
}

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

  // Oceny (👍 = +1, 👎 = -1); myVote: głos zalogowanego użytkownika albo null
  upvotes: number;
  downvotes: number;
  score: number;
  myVote: number | null;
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

  // Oceny (👍 = +1, 👎 = -1); myVote: głos zalogowanego użytkownika albo null
  upvotes: number;
  downvotes: number;
  score: number;
  myVote: number | null;
}

// =====================================
// OCENY I REPUTACJA
// =====================================

export type VoteTarget = 'post' | 'comment';

export interface RatingSummary {
  upvotes: number;
  downvotes: number;
  score: number;
  myVote: number | null;
}

export interface ReputationInfo {
  userId: string;
  reputation: number;
  fromPosts: number;
  fromComments: number;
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
  // POBIERANIE STRONY POSTÓW
  // =====================================

  getPosts(query: PostQuery = {}) {

    let params = new HttpParams();

    if (query.search?.trim()) {
      params = params.set('search', query.search.trim());
    }

    if (query.categoryId) {
      params = params.set('categoryId', query.categoryId);
    }

    if (query.page) {
      params = params.set('page', query.page);
    }

    if (query.pageSize) {
      params = params.set('pageSize', query.pageSize);
    }

    return this.http.get<PostPage>(
      `${API_URL}/api/posts`,
      { params }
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
  // OCENY: ODDANIE / ZMIANA / WYCOFANIE GŁOSU
  // =====================================

  vote(target: VoteTarget, id: string, value: 1 | -1) {

    return this.http.put<RatingSummary>(this.voteUrl(target, id), { value });
  }

  unvote(target: VoteTarget, id: string) {

    return this.http.delete<RatingSummary>(this.voteUrl(target, id));
  }

  private voteUrl(target: VoteTarget, id: string): string {

    const collection = target === 'post' ? 'posts' : 'comments';
    return `${API_URL}/api/${collection}/${encodeURIComponent(id)}/vote`;
  }

  // =====================================
  // REPUTACJA UŻYTKOWNIKA
  // =====================================

  getReputation(userId: string) {

    return this.http.get<ReputationInfo>(
      `${API_URL}/api/users/${encodeURIComponent(userId)}/reputation`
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