using backend.DTOs.Reports;
using backend.Entities.Enums;

namespace backend.Services.Interfaces;

public record ReportResult(bool Success, ReportDto? Report = null,
    string? Error = null, bool NotFound = false, bool Conflict = false);

public interface IReportService
{
    Task<ReportResult> CreateAsync(CreateReportRequest request, Guid reporterId);
    Task<IReadOnlyList<ReportDto>> GetAsync(ReportStatus? status);
    Task<ReportResult> UpdateStatusAsync(Guid id, UpdateReportStatusRequest request, Guid reviewerId);
    Task<ReportResult> RemoveContentAsync(Guid id, Guid moderatorId);
}