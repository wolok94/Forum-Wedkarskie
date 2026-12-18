import { TestBed } from '@angular/core/testing';
import { http, respond, setupTestBed } from '../testing/test-helpers';
import { ReportService } from './report-service';

describe('ReportService', () => {
  let service: ReportService;

  beforeEach(() => {
    setupTestBed();
    service = TestBed.inject(ReportService);
  });

  afterEach(() => http().verify());

  it('zgłoszenie wskazuje albo post, albo komentarz', () => {
    service.reportPost('p1', 'Spam', null).subscribe();
    expect(respond('POST', '/api/reports', {}).body).toEqual({
      postId: 'p1',
      reason: 'Spam',
      description: null,
    });

    service.reportComment('c1', 'Other', 'opis').subscribe();
    expect(respond('POST', '/api/reports', {}).body).toEqual({
      commentId: 'c1',
      reason: 'Other',
      description: 'opis',
    });
  });

  it('filtruje listę po statusie tylko, gdy go podano', () => {
    service.getReports('Pending').subscribe();
    respond('GET', '/api/reports?status=Pending', []);

    service.getReports().subscribe();
    respond('GET', '/api/reports', []);
  });

  it('zmienia status i usuwa treść', () => {
    service.updateStatus('r1', 'Rejected').subscribe();
    expect(respond('PATCH', '/api/reports/r1/status', {}).body).toEqual({ status: 'Rejected' });

    service.removeContent('r1').subscribe();
    respond('PATCH', '/api/reports/r1/remove-content', {});
  });
});
