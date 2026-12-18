using backend.Controllers;
using backend.DTOs.Reports;
using backend.Entities;
using backend.Entities.Enums;
using backend.Services;
using backend.Tests.TestInfrastructure;

namespace backend.Tests.Controllers;

// Sama logika zgłoszeń jest w ReportServiceTests – tutaj sprawdzamy kody odpowiedzi HTTP.
public class ReportsControllerTests : DatabaseTest
{
    private ReportsController Controller(User user) => SignIn(new ReportsController(new ReportService(NewDb())), user);

    private static CreateReportRequest Report(Guid postId) => new() { PostId = postId, Reason = ReportReason.Spam };

    [Fact]
    public async Task Create_MapsServiceResultToHttpStatus()
    {
        var author = await AddUserAsync("autor");
        var reporter = await AddUserAsync("zglaszajacy");
        var post = await AddPostAsync(author);

        Assert.Equal(200, (await Controller(reporter).Create(Report(post.Id))).Status());
        Assert.Equal(409, (await Controller(reporter).Create(Report(post.Id))).Status());          // drugi raz
        Assert.Equal(400, (await Controller(author).Create(Report(post.Id))).Status());            // własny post
        Assert.Equal(404, (await Controller(reporter).Create(Report(Guid.NewGuid()))).Status());
    }

    [Fact]
    public async Task ModeratorActions_MapServiceResultToHttpStatus()
    {
        var moderator = await AddUserAsync("mod", Role.ModeratorId);
        var post = await AddPostAsync(await AddUserAsync("autor"));
        var reportId = Guid.Parse((await Controller(await AddUserAsync("zglaszajacy")).Create(Report(post.Id))).Text("id"));

        UpdateReportStatusRequest To(ReportStatus status) => new() { Status = status };

        Assert.Equal(400, (await Controller(moderator).UpdateStatus(reportId, To(ReportStatus.Pending))).Status());
        Assert.Equal(404, (await Controller(moderator).UpdateStatus(Guid.NewGuid(), To(ReportStatus.Resolved))).Status());
        Assert.Equal("Rejected", (await Controller(moderator).UpdateStatus(reportId, To(ReportStatus.Rejected))).Text("status"));

        Assert.Equal(200, (await Controller(moderator).RemoveContent(reportId)).Status());
        Assert.Equal(404, (await Controller(moderator).RemoveContent(Guid.NewGuid())).Status());
        Assert.Single((await Controller(moderator).GetAll(null)).Column("id"));
        Assert.Empty((await Controller(moderator).GetAll(ReportStatus.Pending)).Column("id"));
    }
}
