import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { DatePipe } from '@angular/common';
import { ReportService, Report, ReportStatus } from '../../core/report-service';

@Component({
  selector: 'app-reports',
  imports: [FormsModule, DatePipe],
  templateUrl: './reports.html',
  styleUrl: './reports.css',
})
export class Reports {
  private api = inject(ReportService);

  // gdzie prowadzi link do treści – dopasuj do swojej trasy posta
  readonly postRoute = '/post';

  reports = signal<Report[]>([]);
  status = signal<ReportStatus | ''>('Pending');
  error = signal('');

  readonly reasonLabels: Record<string, string> = {
    Spam: 'Spam', Abuse: 'Treści obraźliwe', OffTopic: 'Off-topic',
    Illegal: 'Treści niedozwolone', Other: 'Inne',
  };

  constructor() { this.load(); }

  load() {
    this.error.set('');
    this.api.getReports(this.status() || undefined).subscribe({
      next: r => this.reports.set(r),
      error: e => this.fail(e),
    });
  }

  resolve(r: Report) { this.update(r.id, 'Resolved'); }
  reject(r: Report) { this.update(r.id, 'Rejected'); }

  removeContent(r: Report) {
    if (!confirm('Usunąć zgłoszoną treść? Zostanie ukryta, a zgłoszenie rozpatrzone.')) return;
    this.error.set('');
    this.api.removeContent(r.id).subscribe({ next: () => this.load(), error: e => this.fail(e) });
  }

  private update(id: string, status: ReportStatus) {
    this.error.set('');
    this.api.updateStatus(id, status).subscribe({
      next: () => this.load(),
      error: e => this.fail(e),
    });
  }

  private fail(e: any) {
    this.error.set(e?.error?.error
      ?? (Object.values(e?.error?.errors ?? {}).flat().join(' ') || 'Wystąpił błąd.'));
  }
}