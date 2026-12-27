using System.ComponentModel.DataAnnotations;

namespace backend.DTOs.Moderation;

public record SanctionTypeDto(Guid Id, string Name, string Kind, int? DefaultDurationMinutes);

public class ApplySanctionRequest
{
    [Required(ErrorMessage = "Wybierz typ sankcji.")]
    public Guid SanctionTypeId { get; set; }

    [Required(ErrorMessage = "Powód jest wymagany.")]
    [MaxLength(500, ErrorMessage = "Powód może mieć maksymalnie 500 znaków.")]
    public string Reason { get; set; } = string.Empty;

    [Range(1, 525600, ErrorMessage = "Czas trwania musi mieć od 1 minuty do roku.")]
    public int? DurationMinutes { get; set; }
}

public record ActiveSanctionDto(Guid Id, string Kind, string Reason, DateTime? ExpiresAt);

public record ModerationUserDto(
    Guid Id, string Username, string Role, DateTime CreatedAt, int PostCount,
    bool IsMuted, bool IsBanned, List<ActiveSanctionDto> ActiveSanctions);

public record SanctionHistoryDto(
    Guid Id, string TypeName, string Kind, string Reason, string IssuedBy,
    DateTime StartsAt, DateTime? ExpiresAt, DateTime? RevokedAt, string? RevokedBy);