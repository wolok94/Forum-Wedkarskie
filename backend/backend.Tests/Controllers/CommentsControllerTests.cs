using backend.Controllers;
using backend.Entities;
using backend.Entities.Enums;
using backend.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Controllers;

public class CommentsControllerTests : DatabaseTest
{
    private CommentsController Controller(User? user = null) => SignIn(new CommentsController(NewDb()), user);

    private static CreateCommentRequest Text(string content = "Świetny post") => new() { Content = content };

    [Fact]
    public async Task GetComments_ReturnsVisibleCommentsOfPost_OldestFirst()
    {
        var user = await AddUserAsync();
        var post = await AddPostAsync(user);
        var now = DateTime.UtcNow;
        await AddCommentAsync(post, user, "drugi", now);
        await AddCommentAsync(post, user, "pierwszy", now.AddHours(-1));
        await AddCommentAsync(post, user, "usunięty", deletedAt: now);
        await AddCommentAsync(await AddPostAsync(user), user, "pod innym postem");

        Assert.Equal(["pierwszy", "drugi"], (await Controller().GetComments(post.Id)).Column("content"));
    }

    [Fact]
    public async Task GetComments_IncludesVotes()
    {
        var author = await AddUserAsync("autor");
        var voter = await AddUserAsync("a");
        var post = await AddPostAsync(author);
        await RateCommentAsync(await AddCommentAsync(post, author), voter, -1);

        var comment = (await Controller(voter).GetComments(post.Id)).Body()[0];

        Assert.Equal(1, comment.GetProperty("downvotes").GetInt32());
        Assert.Equal(-1, comment.GetProperty("score").GetInt32());
        Assert.Equal(-1, comment.GetProperty("myVote").GetInt32());
    }

    [Fact]
    public async Task Comments_OfDeletedPost_Return404()
    {
        var user = await AddUserAsync();
        var post = await AddPostAsync(user, deletedAt: DateTime.UtcNow);

        Assert.Equal(404, (await Controller().GetComments(post.Id)).Status());
        Assert.Equal(404, (await Controller(user).CreateComment(post.Id, Text())).Status());
    }

    [Fact]
    public async Task CreateComment_SavesTrimmedCommentAndReturnsIt()
    {
        var user = await AddUserAsync("marek");
        var post = await AddPostAsync(user);

        var result = await Controller(user).CreateComment(post.Id, Text("  Świetny post  "));

        Assert.Equal(201, result.Status());
        Assert.Equal("marek", result.Text("author"));
        var comment = await NewDb().Comments.SingleAsync();
        Assert.Equal(("Świetny post", post.Id, user.Id), (comment.Content, comment.PostId, comment.AuthorId));
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \n ")]
    public async Task CreateComment_WithBlankContent_Returns400(string content)
    {
        var user = await AddUserAsync();

        Assert.Equal(400, (await Controller(user).CreateComment((await AddPostAsync(user)).Id, Text(content))).Status());
    }

    [Theory]
    [InlineData(2_000, 201)]
    [InlineData(2_001, 400)]
    public async Task CreateComment_LimitsContentTo2000Characters(int length, int expectedStatus)
    {
        var user = await AddUserAsync();

        var result = await Controller(user).CreateComment((await AddPostAsync(user)).Id, Text(new string('a', length)));

        Assert.Equal(expectedStatus, result.Status());
    }

    [Fact]
    public async Task CreateComment_UnderLockedPost_Returns400()
    {
        var user = await AddUserAsync();

        var result = await Controller(user).CreateComment((await AddPostAsync(user, locked: true)).Id, Text());

        Assert.Equal(400, result.Status());
        Assert.Equal("Komentowanie tego posta jest zablokowane.", result.Text("message"));
    }

    [Fact]
    public async Task CreateComment_ByMutedUser_Returns403()
    {
        var user = await AddUserAsync();
        await AddSanctionAsync(user, await AddUserAsync("mod", Role.ModeratorId), SanctionKind.Mute);

        Assert.Equal(403, (await Controller(user).CreateComment((await AddPostAsync(user)).Id, Text())).Status());
        Assert.Equal(0, await NewDb().Comments.CountAsync());
    }

    [Fact]
    public async Task CreateComment_ByGuestOrDeletedUser_Returns401()
    {
        var deleted = await AddUserAsync(deletedAt: DateTime.UtcNow);
        var post = await AddPostAsync(deleted);

        Assert.Equal(401, (await Controller().CreateComment(post.Id, Text())).Status());
        Assert.Equal(401, (await Controller(deleted).CreateComment(post.Id, Text())).Status());
    }
}
