using backend.Entities.Enums;

public record ReportDto(
    Guid Id,
    Guid ReporterId,
    string ReporterUsername,
    Guid? PostId,
    Guid? CommentId,
    ReportReason Reason,
    string? Description,
    ReportStatus Status,
    DateTime CreatedAt,
    Guid? ReviewedById,
    DateTime? ReviewedAt,
    Guid TargetPostId,
    string? TargetTitle,
    string TargetContent);