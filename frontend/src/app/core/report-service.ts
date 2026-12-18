import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { API_URL } from './api';

export type ReportReason = 'Spam' | 'Abuse' | 'OffTopic' | 'Illegal' | 'Other';
export type ReportStatus = 'Pending' | 'Resolved' | 'Rejected';

export interface Report {
  id: string;
  reporterId: string;
  reporterUsername: string;
  postId: string | null;
  commentId: string | null;
  targetPostId: string;
  reason: ReportReason;
  description: string | null;
  status: ReportStatus;
  createdAt: string;
  reviewedById: string | null;
  reviewedAt: string | null;
  targetTitle: string | null;
  targetContent: string;
}

@Injectable({ providedIn: 'root' })
export class ReportService {
  private http = inject(HttpClient);

  reportPost(postId: string, reason: ReportReason, description: string | null) {
    return this.http.post<Report>(`${API_URL}/api/reports`, { postId, reason, description });
  }

  reportComment(commentId: string, reason: ReportReason, description: string | null) {
    return this.http.post<Report>(`${API_URL}/api/reports`, { commentId, reason, description });
  }

  getReports(status?: ReportStatus) {
    let params = new HttpParams();
    if (status) params = params.set('status', status);
    return this.http.get<Report[]>(`${API_URL}/api/reports`, { params });
  }

  updateStatus(id: string, status: ReportStatus) {
    return this.http.patch<Report>(
      `${API_URL}/api/reports/${encodeURIComponent(id)}/status`, { status });
  }

  removeContent(id: string) {
    return this.http.patch<Report>(
      `${API_URL}/api/reports/${encodeURIComponent(id)}/remove-content`, {});
  }
}