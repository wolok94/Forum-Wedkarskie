using backend.DTOs.Reports;
using backend.Entities;
using backend.Entities.Enums;
using backend.Services;
using backend.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Services;

public class ReportServiceTests : DatabaseTest
{
    private ReportService Reports() => new(NewDb());

    private static CreateReportRequest ForPost(Post post, string? description = null) =>
        new() { PostId = post.Id, Reason = ReportReason.Spam, Description = description };

    private static CreateReportRequest ForComment(Comment comment) =>
        new() { CommentId = comment.Id, Reason = ReportReason.Abuse };

    private async Task<(User Author, User Reporter, User Moderator, Post Post)> SceneAsync()
    {
        var author = await AddUserAsync("autor");
        return (author, await AddUserAsync("zglaszajacy"), await AddUserAsync("mod", Role.ModeratorId),
            await AddPostAsync(author, title: "Spam", content: "Kup teraz"));
    }

    // ===== tworzenie =====

    [Fact]
    public async Task Create_ForPost_SavesPendingReport()
    {
        var (_, reporter, _, post) = await SceneAsync();

        var result = await Reports().CreateAsync(ForPost(post, "  reklama  "), reporter.Id);

        Assert.True(result.Success);
        Assert.Equal(ReportStatus.Pending, result.Report!.Status);
        Assert.Equal("reklama", result.Report.Description);
        Assert.Equal("zglaszajacy", result.Report.ReporterUsername);
        Assert.Equal("Spam", result.Report.TargetTitle);
        Assert.Equal("Kup teraz", result.Report.TargetContent);
    }

    [Fact]
    public async Task Create_ForComment_PointsToPostContainingIt()
    {
        var (author, reporter, _, post) = await SceneAsync();
        var comment = await AddCommentAsync(post, author, "obelga");

        var result = await Reports().CreateAsync(ForComment(comment), reporter.Id);

        Assert.True(result.Success);
        Assert.Equal(post.Id, result.Report!.TargetPostId);
        Assert.Null(result.Report.TargetTitle);
        Assert.Equal("obelga", result.Report.TargetContent);
    }

    [Fact]
    public async Task Create_ForOwnContent_Fails()
    {
        var (author, _, _, post) = await SceneAsync();
        var comment = await AddCommentAsync(post, author);

        Assert.Equal("Nie możesz zgłosić własnego posta.",
            (await Reports().CreateAsync(ForPost(post), author.Id)).Error);
        Assert.Equal("Nie możesz zgłosić własnego komentarza.",
            (await Reports().CreateAsync(ForComment(comment), author.Id)).Error);
    }

    [Fact]
    public async Task Create_ForDeletedContent_ReturnsNotFound()
    {
        var (author, reporter, _, post) = await SceneAsync();
        var deletedPost = await AddPostAsync(author, deletedAt: DateTime.UtcNow);
        var deletedComment = await AddCommentAsync(post, author, deletedAt: DateTime.UtcNow);

        Assert.True((await Reports().CreateAsync(ForPost(deletedPost), reporter.Id)).NotFound);
        Assert.True((await Reports().CreateAsync(ForComment(deletedComment), reporter.Id)).NotFound);
    }

    [Fact]
    public async Task Create_SameContentTwice_IsConflictForSameUserOnly()
    {
        var (_, reporter, moderator, post) = await SceneAsync();
        await Reports().CreateAsync(ForPost(post), reporter.Id);

        var duplicate = await Reports().CreateAsync(ForPost(post), reporter.Id);
        var fromSomeoneElse = await Reports().CreateAsync(ForPost(post), moderator.Id);

        Assert.True(duplicate.Conflict);
        Assert.True(fromSomeoneElse.Success);
    }

    // ===== lista =====

    [Fact]
    public async Task Get_FiltersByStatusAndReturnsNewestFirst()
    {
        var (author, reporter, moderator, post) = await SceneAsync();
        var older = (await Reports().CreateAsync(ForPost(post), reporter.Id)).Report!;
        var newer = (await Reports().CreateAsync(ForPost(await AddPostAsync(author)), reporter.Id)).Report!;
        var rejected = (await Reports().CreateAsync(ForPost(await AddPostAsync(author)), reporter.Id)).Report!;
        await Reports().UpdateStatusAsync(rejected.Id, new() { Status = ReportStatus.Rejected }, moderator.Id);

        var pending = await Reports().GetAsync(ReportStatus.Pending);
        var all = await Reports().GetAsync(null);

        Assert.Equal([newer.Id, older.Id], pending.Select(r => r.Id));
        Assert.Equal(3, all.Count);
    }

    // ===== zmiana statusu =====

    [Theory]
    [InlineData(ReportStatus.Resolved)]
    [InlineData(ReportStatus.Rejected)]
    public async Task UpdateStatus_SavesDecisionAndReviewer(ReportStatus status)
    {
        var (_, reporter, moderator, post) = await SceneAsync();
        var report = (await Reports().CreateAsync(ForPost(post), reporter.Id)).Report!;

        var result = await Reports().UpdateStatusAsync(report.Id, new() { Status = status }, moderator.Id);

        Assert.Equal(status, result.Report!.Status);
        Assert.Equal(moderator.Id, result.Report.ReviewedById);
        Assert.NotNull(result.Report.ReviewedAt);
    }

    [Fact]
    public async Task UpdateStatus_BackToPending_IsRejected()
    {
        var result = await Reports().UpdateStatusAsync(Guid.NewGuid(), new() { Status = ReportStatus.Pending }, Guid.NewGuid());

        Assert.False(result.Success);
        Assert.False(result.NotFound);
    }

    [Fact]
    public async Task UpdateStatusAndRemoveContent_ForUnknownReport_ReturnNotFound()
    {
        Assert.True((await Reports()
            .UpdateStatusAsync(Guid.NewGuid(), new() { Status = ReportStatus.Resolved }, Guid.NewGuid())).NotFound);
        Assert.True((await Reports().RemoveContentAsync(Guid.NewGuid(), Guid.NewGuid())).NotFound);
    }

    // ===== usuwanie treści =====

    [Fact]
    public async Task RemoveContent_HidesPostAndResolvesAllItsPendingReports()
    {
        var (author, reporter, moderator, post) = await SceneAsync();
        var otherReporter = await AddUserAsync("drugi");
        var otherPost = await AddPostAsync(author);
        var report = (await Reports().CreateAsync(ForPost(post), reporter.Id)).Report!;
        await Reports().CreateAsync(ForPost(post), otherReporter.Id);
        var unrelated = (await Reports().CreateAsync(ForPost(otherPost), reporter.Id)).Report!;

        var result = await Reports().RemoveContentAsync(report.Id, moderator.Id);

        Assert.True(result.Success);
        var removed = await NewDb().Posts.SingleAsync(p => p.Id == post.Id);
        Assert.NotNull(removed.DeletedAt);
        Assert.Equal(moderator.Id, removed.DeletedById);
        Assert.All(await NewDb().Reports.Where(r => r.PostId == post.Id).ToListAsync(),
            r => Assert.Equal(ReportStatus.Resolved, r.Status));

        Assert.Null((await NewDb().Posts.SingleAsync(p => p.Id == otherPost.Id)).DeletedAt);
        Assert.Equal(ReportStatus.Pending, (await NewDb().Reports.SingleAsync(r => r.Id == unrelated.Id)).Status);
    }

    [Fact]
    public async Task RemoveContent_ForComment_HidesOnlyTheComment()
    {
        var (author, reporter, moderator, post) = await SceneAsync();
        var comment = await AddCommentAsync(post, author);
        var report = (await Reports().CreateAsync(ForComment(comment), reporter.Id)).Report!;

        var result = await Reports().RemoveContentAsync(report.Id, moderator.Id);

        Assert.Equal(ReportStatus.Resolved, result.Report!.Status);
        Assert.NotNull((await NewDb().Comments.SingleAsync()).DeletedAt);
        Assert.Null((await NewDb().Posts.SingleAsync()).DeletedAt);
    }
}
