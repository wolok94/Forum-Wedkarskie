using System.Text.Json;
using backend.Controllers;
using backend.DTOs.Ratings;
using backend.Entities;
using backend.Entities.Enums;
using backend.Tests.TestInfrastructure;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Controllers;

public class RatingsControllerTests : DatabaseTest
{
    private RatingsController Controller(User? user = null) => SignIn(new RatingsController(NewDb()), user);
    private static VoteRequest Vote(short value) => new() { Value = value };

    private static RatingSummary Summary(IActionResult result) =>
        result.Body().Deserialize<RatingSummary>(ActionResultExtensions.Json)!;

    private async Task<(User Author, User Voter, Post Post, Comment Comment)> SceneAsync()
    {
        var author = await AddUserAsync("autor");
        var post = await AddPostAsync(author);
        return (author, await AddUserAsync("glosujacy"), post, await AddCommentAsync(post, author));
    }

    [Fact]
    public async Task VotePost_AddsThenChangesThenWithdrawsVote()
    {
        var (_, voter, post, _) = await SceneAsync();

        Assert.Equal(new(1, 0, 1, 1), Summary(await Controller(voter).VotePost(post.Id, Vote(1))));
        Assert.Equal(new(0, 1, -1, -1), Summary(await Controller(voter).VotePost(post.Id, Vote(-1))));
        Assert.Equal(1, await NewDb().PostRatings.CountAsync());   // zmiana głosu, a nie drugi głos
        Assert.Equal(new(0, 0, 0, null), Summary(await Controller(voter).UnvotePost(post.Id)));
    }

    [Fact]
    public async Task VoteComment_AddsThenChangesThenWithdrawsVote()
    {
        var (_, voter, _, comment) = await SceneAsync();

        Assert.Equal(new(1, 0, 1, 1), Summary(await Controller(voter).VoteComment(comment.Id, Vote(1))));
        Assert.Equal(new(0, 1, -1, -1), Summary(await Controller(voter).VoteComment(comment.Id, Vote(-1))));
        Assert.Equal(1, await NewDb().CommentRatings.CountAsync());
        Assert.Equal(new(0, 0, 0, null), Summary(await Controller(voter).UnvoteComment(comment.Id)));
    }

    [Fact]
    public async Task Unvote_RemovesOnlyMyVote()
    {
        var (_, voter, post, _) = await SceneAsync();
        await RatePostAsync(post, voter, 1);
        await RatePostAsync(post, await AddUserAsync("drugi"), 1);

        Assert.Equal(new(1, 0, 1, null), Summary(await Controller(voter).UnvotePost(post.Id)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(-5)]
    public async Task Vote_WithValueOtherThanPlusMinusOne_Returns400(short value)
    {
        var (_, voter, post, comment) = await SceneAsync();

        Assert.Equal(400, (await Controller(voter).VotePost(post.Id, Vote(value))).Status());
        Assert.Equal(400, (await Controller(voter).VoteComment(comment.Id, Vote(value))).Status());
    }

    [Fact]
    public async Task Vote_OnOwnContent_Returns403()
    {
        var (author, _, post, comment) = await SceneAsync();

        Assert.Equal("Nie możesz oceniać własnych postów.",
            (await Controller(author).VotePost(post.Id, Vote(1))).Text("error"));
        Assert.Equal("Nie możesz oceniać własnych komentarzy.",
            (await Controller(author).VoteComment(comment.Id, Vote(1))).Text("error"));
        Assert.Equal(0, await NewDb().PostRatings.CountAsync());
    }

    [Fact]
    public async Task Vote_ByMutedUser_Returns403()
    {
        var (_, voter, post, comment) = await SceneAsync();
        await AddSanctionAsync(voter, await AddUserAsync("mod", Role.ModeratorId), SanctionKind.Mute);

        Assert.Equal(403, (await Controller(voter).VotePost(post.Id, Vote(1))).Status());
        Assert.Equal(403, (await Controller(voter).VoteComment(comment.Id, Vote(1))).Status());
    }

    [Fact]
    public async Task Vote_OnDeletedContent_Returns404()
    {
        var (author, voter, _, _) = await SceneAsync();
        var deletedPost = await AddPostAsync(author, deletedAt: DateTime.UtcNow);
        var commentUnderDeletedPost = await AddCommentAsync(deletedPost, author);

        Assert.Equal(404, (await Controller(voter).VotePost(deletedPost.Id, Vote(1))).Status());
        Assert.Equal(404, (await Controller(voter).VoteComment(commentUnderDeletedPost.Id, Vote(1))).Status());
    }

    [Fact]
    public async Task GetReputation_ForExistingUser_ReturnsIt_OtherwiseReturns404()
    {
        var (author, voter, post, _) = await SceneAsync();
        await RatePostAsync(post, voter, 1);
        var deleted = await AddUserAsync("usuniety", deletedAt: DateTime.UtcNow);

        var result = await Controller().GetReputation(author.Id);

        Assert.Equal(1, result.Body().GetProperty("reputation").GetInt32());
        Assert.Equal(404, (await Controller().GetReputation(deleted.Id)).Status());
    }
}
