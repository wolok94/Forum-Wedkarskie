using backend.Services;
using backend.Tests.TestInfrastructure;

namespace backend.Tests.Services;

// Zasady ocen i reputacji opisane w RatingQueries.cs (karta 1).
public class RatingQueriesTests : DatabaseTest
{
    [Fact]
    public async Task Reputation_IsSumOfNetScoresOfPostsAndComments()
    {
        var author = await AddUserAsync("autor");
        var voters = new[] { await AddUserAsync("a"), await AddUserAsync("b"), await AddUserAsync("c") };
        var post = await AddPostAsync(author);
        var comment = await AddCommentAsync(post, author);
        foreach (var v in voters) await RatePostAsync(post, v, 1);   // +3
        await RateCommentAsync(comment, voters[0], 1);               // +1 -1 -1 = -1
        await RateCommentAsync(comment, voters[1], -1);
        await RateCommentAsync(comment, voters[2], -1);

        var reputation = await NewDb().GetReputationAsync(author.Id);

        Assert.Equal(3, reputation.FromPosts);
        Assert.Equal(-1, reputation.FromComments);
        Assert.Equal(2, reputation.Reputation);
    }

    [Fact]
    public async Task Reputation_CanBeNegative_AndIsZeroWithoutVotes()
    {
        var author = await AddUserAsync("autor");
        Assert.Equal(0, (await NewDb().GetReputationAsync(author.Id)).Reputation);

        await RatePostAsync(await AddPostAsync(author), await AddUserAsync("a"), -1);

        Assert.Equal(-1, (await NewDb().GetReputationAsync(author.Id)).Reputation);
    }

    [Fact]
    public async Task Reputation_IgnoresDeletedContentAndCommentsUnderDeletedPosts()
    {
        var author = await AddUserAsync("autor");
        var voter = await AddUserAsync("a");
        var deletedPost = await AddPostAsync(author, deletedAt: DateTime.UtcNow);
        await RatePostAsync(deletedPost, voter, 1);
        await RateCommentAsync(await AddCommentAsync(deletedPost, author), voter, 1);
        await RateCommentAsync(
            await AddCommentAsync(await AddPostAsync(voter), author, deletedAt: DateTime.UtcNow), voter, 1);

        Assert.Equal(0, (await NewDb().GetReputationAsync(author.Id)).Reputation);
    }

    [Fact]
    public async Task PostAndCommentRating_CountVotesAndShowMyVote()
    {
        var author = await AddUserAsync("autor");
        var (a, b) = (await AddUserAsync("a"), await AddUserAsync("b"));
        var post = await AddPostAsync(author);
        var comment = await AddCommentAsync(post, author);
        await RatePostAsync(post, a, 1);
        await RatePostAsync(post, b, -1);
        await RateCommentAsync(comment, b, -1);

        Assert.Equal(new(1, 1, 0, -1), await NewDb().GetPostRatingAsync(post.Id, b.Id));
        Assert.Equal(new(1, 1, 0, null), await NewDb().GetPostRatingAsync(post.Id, null));
        Assert.Equal(new(0, 1, -1, null), await NewDb().GetCommentRatingAsync(comment.Id, a.Id));
    }
}
