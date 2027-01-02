using System.ComponentModel.DataAnnotations;
using backend.Entities.Enums;

namespace backend.DTOs.Reports;

public class CreateReportRequest : IValidatableObject
{
    public Guid? PostId { get; set; }
    public Guid? CommentId { get; set; }

    // typ z "?", bo zwykły enum przy braku pola dostaje wartość domyślną (Spam) i [Required] nic nie wykrywa
    [Required(ErrorMessage = "Podaj powód zgłoszenia.")]
    public ReportReason? Reason { get; set; }

    [MaxLength(1000)]
    public string? Description { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext ctx)
    {
        if (PostId.HasValue == CommentId.HasValue)
            yield return new ValidationResult(
                "Podaj dokładnie jeden z: PostId albo CommentId.", [nameof(PostId), nameof(CommentId)]);

        if (Reason == ReportReason.Other && string.IsNullOrWhiteSpace(Description))
            yield return new ValidationResult(
                "Przy powodzie \"Inne\" opis jest wymagany.", [nameof(Description)]);
    }
}