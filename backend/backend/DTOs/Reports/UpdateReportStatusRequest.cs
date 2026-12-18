using System.ComponentModel.DataAnnotations;
using backend.Entities.Enums;

namespace backend.DTOs.Reports;

public class UpdateReportStatusRequest
{
    [Required]
    public ReportStatus Status { get; set; }   // Resolved albo Rejected
}