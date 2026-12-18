import { Component, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ReportService, ReportReason } from '../../../core/report-service';

@Component({
  selector: 'app-report-dialog',
  imports: [FormsModule],
  templateUrl: './report-dialog.html',
  styleUrl: './report-dialog.css',
})
export class ReportDialog {
  // ustawiony jest dokładnie jeden z nich
  postId = input<string | null>(null);
  commentId = input<string | null>(null);

  reported = output<void>();

  private reports = inject(ReportService);

  open = signal(false);
  reason = signal<ReportReason>('Spam');
  description = '';
  error = signal('');
  submitting = signal(false);

  readonly reasons: { value: ReportReason; label: string }[] = [
    { value: 'Spam', label: 'Spam' },
    { value: 'Abuse', label: 'Treści obraźliwe' },
    { value: 'OffTopic', label: 'Off-topic' },
    { value: 'Illegal', label: 'Treści niedozwolone' },
    { value: 'Other', label: 'Inne' },
  ];

  show() {
    this.reason.set('Spam');
    this.description = '';
    this.error.set('');
    this.open.set(true);
  }

  cancel() { this.open.set(false); }

  submit() {
    if (this.reason() === 'Other' && !this.description.trim()) {
      this.error.set('Przy powodzie „Inne” opis jest wymagany.');
      return;
    }

    const desc = this.description.trim() || null;
    const postId = this.postId();
    const commentId = this.commentId();

    const call = postId
      ? this.reports.reportPost(postId, this.reason(), desc)
      : this.reports.reportComment(commentId!, this.reason(), desc);

    this.submitting.set(true);
    call.subscribe({
      next: () => { this.submitting.set(false); this.open.set(false); this.reported.emit(); },
      error: e => { this.submitting.set(false); this.error.set(this.msg(e)); },
    });
  }

  private msg(e: any): string {
    return e?.error?.error
      ?? (Object.values(e?.error?.errors ?? {}).flat().join(' ') || 'Nie udało się wysłać zgłoszenia.');
  }
}