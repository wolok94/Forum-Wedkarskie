using backend.Data;
using backend.DTOs.Reports;
using backend.Entities;
using backend.Entities.Enums;
using backend.Services.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace backend.Services;

public class ReportService(ForumDbContext db) : IReportService
{
    public async Task<ReportResult> CreateAsync(CreateReportRequest request, Guid reporterId)
    {
        // treść musi istnieć i nie być usunięta; nie można zgłosić własnej treści
        if (request.PostId is { } postId)
        {
            var authorId = await db.Posts.Where(p => p.Id == postId && p.DeletedAt == null)
                                         .Select(p => (Guid?)p.AuthorId).FirstOrDefaultAsync();
            if (authorId is null) return new ReportResult(false, NotFound: true, Error: "Post nie istnieje.");
            if (authorId == reporterId) return new ReportResult(false, Error: "Nie możesz zgłosić własnego posta.");
        }
        else if (request.CommentId is { } commentId)
        {
            var authorId = await db.Comments.Where(c => c.Id == commentId && c.DeletedAt == null)
                                            .Select(c => (Guid?)c.AuthorId).FirstOrDefaultAsync();
            if (authorId is null) return new ReportResult(false, NotFound: true, Error: "Komentarz nie istnieje.");
            if (authorId == reporterId) return new ReportResult(false, Error: "Nie możesz zgłosić własnego komentarza.");
        }

        var report = new Report
        {
            Id = Guid.NewGuid(),
            ReporterId = reporterId,
            PostId = request.PostId,
            CommentId = request.CommentId,
            Reason = request.Reason!.Value,   // brak powodu odrzuca walidacja żądania
            Description = request.Description?.Trim(),
            Status = ReportStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        db.Reports.Add(report);

        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException)   // złapie unikalny indeks: już zgłoszono
        {
            return new ReportResult(false, Conflict: true, Error: "Już zgłosiłeś tę treść.");
        }

        return new ReportResult(true, await ProjectOneAsync(report.Id));
    }

    public async Task<IReadOnlyList<ReportDto>> GetAsync(ReportStatus? status)
    {
        var query = db.Reports.AsQueryable();
        if (status is not null)
            query = query.Where(r => r.Status == status.Value);

        return await Project(query.OrderByDescending(r => r.CreatedAt)).ToListAsync();
    }

    public async Task<ReportResult> UpdateStatusAsync(Guid id, UpdateReportStatusRequest request, Guid reviewerId)
    {
        if (request.Status is not (ReportStatus.Resolved or ReportStatus.Rejected))
            return new ReportResult(false, Error: "Status można ustawić tylko na Resolved lub Rejected.");

        var report = await db.Reports.FirstOrDefaultAsync(r => r.Id == id);
        if (report is null) return new ReportResult(false, NotFound: true, Error: "Zgłoszenie nie istnieje.");

        report.Status = request.Status;
        report.ReviewedById = reviewerId;
        report.ReviewedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        return new ReportResult(true, await ProjectOneAsync(id));
    }

    public async Task<ReportResult> RemoveContentAsync(Guid id, Guid moderatorId)
    {
        var report = await db.Reports.FirstOrDefaultAsync(r => r.Id == id);
        if (report is null) return new ReportResult(false, NotFound: true, Error: "Zgłoszenie nie istnieje.");

        var now = DateTime.UtcNow;

        if (report.PostId is { } postId)
        {
            await db.Posts
                .Where(p => p.Id == postId && p.DeletedAt == null)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(p => p.DeletedAt, now)
                    .SetProperty(p => p.DeletedById, moderatorId));

            // wszystkie oczekujące zgłoszenia tego posta od razu rozpatrzone
            await db.Reports
                .Where(r => r.PostId == postId && r.Status == ReportStatus.Pending)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.Status, ReportStatus.Resolved)
                    .SetProperty(r => r.ReviewedById, moderatorId)
                    .SetProperty(r => r.ReviewedAt, now));
        }
        else if (report.CommentId is { } commentId)
        {
            await db.Comments
                .Where(c => c.Id == commentId && c.DeletedAt == null)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(c => c.DeletedAt, now)
                    .SetProperty(c => c.DeletedById, moderatorId));

            await db.Reports
                .Where(r => r.CommentId == commentId && r.Status == ReportStatus.Pending)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(r => r.Status, ReportStatus.Resolved)
                    .SetProperty(r => r.ReviewedById, moderatorId)
                    .SetProperty(r => r.ReviewedAt, now));
        }

        return new ReportResult(true, await ProjectOneAsync(id));
    }

    // filtr po encji, DOPIERO potem rzutowanie na DTO
    private Task<ReportDto> ProjectOneAsync(Guid id) =>
        Project(db.Reports.Where(r => r.Id == id)).FirstAsync();

    private static IQueryable<ReportDto> Project(IQueryable<Report> query) =>
        query.Select(r => new ReportDto(
            r.Id, r.ReporterId, r.Reporter.Username,
            r.PostId, r.CommentId, r.Reason, r.Description,
            r.Status, r.CreatedAt, r.ReviewedById, r.ReviewedAt,
            r.PostId ?? r.Comment!.PostId,
            r.Post != null ? r.Post.Title : null,
            r.Post != null ? r.Post.Content : r.Comment!.Content));
}