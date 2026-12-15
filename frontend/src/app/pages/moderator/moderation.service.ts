import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { API_URL } from '../../core/api';

export interface ActiveSanction { id: string; kind: 'Mute' | 'Ban'; reason: string; expiresAt: string | null; }
export interface ModerationUser {
  id: string; username: string; role: string; createdAt: string; postCount: number;
  isMuted: boolean; isBanned: boolean; activeSanctions: ActiveSanction[];
}
export interface SanctionType { id: string; name: string; kind: 'Mute' | 'Ban'; defaultDurationMinutes: number | null; }

@Injectable({ providedIn: 'root' })
export class ModerationService {
  private http = inject(HttpClient);
  private base = `${API_URL}/api/moderation`;

  users(search = '') { return this.http.get<ModerationUser[]>(`${this.base}/users`, { params: { search } }); }
  types() { return this.http.get<SanctionType[]>(`${this.base}/sanction-types`); }
  apply(userId: string, body: { sanctionTypeId: string; reason: string; durationMinutes: number | null }) {
    return this.http.post(`${this.base}/users/${userId}/sanctions`, body);
  }
  revoke(sanctionId: string) { return this.http.delete(`${this.base}/sanctions/${sanctionId}`); }
}
