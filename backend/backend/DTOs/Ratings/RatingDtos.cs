using System.ComponentModel.DataAnnotations;

namespace backend.DTOs.Ratings;

public class VoteRequest
{
    // 👍 = 1, 👎 = -1; wycofanie głosu to DELETE na tym samym adresie
    [Range(-1, 1, ErrorMessage = "Głos musi mieć wartość 1 albo -1.")]
    public short Value { get; set; }
}

// Stan ocen po oddaniu/wycofaniu głosu. MyVote: 1, -1 albo null (brak głosu).
public record RatingSummary(int Upvotes, int Downvotes, int Score, int? MyVote);

public record ReputationResponse(Guid UserId, int Reputation, int FromPosts, int FromComments);
