using System.Text.Json;
using backend.Controllers;
using backend.Entities;
using backend.Entities.Enums;
using backend.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Controllers;

public class PostsControllerTests : DatabaseTest
{
    private PostsController Controller(User? user = null) => SignIn(new PostsController(NewDb()), user);

    // ===== lista i wyszukiwanie =====

    [Fact]
    public async Task GetPosts_ReturnsPinnedFirstThenNewest_WithoutDeleted()
    {
        var author = await AddUserAsync();
        var now = DateTime.UtcNow;
        await AddPostAsync(author, title: "stary", createdAt: now.AddDays(-2));
        await AddPostAsync(author, title: "nowy", createdAt: now);
        await AddPostAsync(author, title: "przypięty", createdAt: now.AddDays(-9), pinned: true);
        await AddPostAsync(author, title: "usunięty", deletedAt: now);

        var result = await Controller().GetPosts(null);

        Assert.Equal(["przypięty", "nowy", "stary"], result.Column("title"));
    }

    [Theory]
    [InlineData("szczupak", new[] { "Szczupak na Wiśle" })]
    [InlineData("  WIŚLE  ", new[] { "Szczupak na Wiśle" })]   // polskie znaki, wielkość liter, spacje
    [InlineData("łosoś", new[] { "Łosoś" })]
    [InlineData("robak", new[] { "Łosoś" })]                    // fraza tylko w treści
    [InlineData("100%", new[] { "Promocja 100% (?)" })]
    [InlineData("(?)", new[] { "Promocja 100% (?)" })]          // znaki specjalne regexa to zwykły tekst
    [InlineData(".*", new string[0])]
    [InlineData("karp", new string[0])]
    public async Task GetPosts_Search_FindsTextInTitleOrContent(string search, string[] expected)
    {
        var author = await AddUserAsync();
        await AddPostAsync(author, title: "Szczupak na Wiśle", content: "Wobler");
        await AddPostAsync(author, title: "Łosoś", content: "Najlepszy ROBAK");
        await AddPostAsync(author, title: "Promocja 100% (?)", content: "Reklama");

        Assert.Equal(expected, (await Controller().GetPosts(search)).Column("title"));
    }

    [Fact]
    public async Task GetPosts_BlankSearch_ReturnsEverything()
    {
        await AddPostAsync(await AddUserAsync());

        Assert.Single((await Controller().GetPosts("   ")).Column("title"));
    }

    // ===== szczegóły =====

    [Fact]
    public async Task GetPost_CountsVotesAndVisibleComments_AndShowsMyVote()
    {
        var author = await AddUserAsync("autor");
        var (a, b) = (await AddUserAsync("a"), await AddUserAsync("b"));
        var post = await AddPostAsync(author, await AddCategoryAsync("Grunt"));
        await RatePostAsync(post, a, 1);
        await RatePostAsync(post, b, -1);
        await AddCommentAsync(post, a);
        await AddCommentAsync(post, a, deletedAt: DateTime.UtcNow);

        var body = (await Controller(b).GetPost(post.Id)).Body();

        Assert.Equal("autor", body.GetProperty("author").GetString());
        Assert.Equal("Grunt", body.GetProperty("category").GetString());
        Assert.Equal(1, body.GetProperty("comments").GetInt32());
        Assert.Equal(1, body.GetProperty("upvotes").GetInt32());
        Assert.Equal(1, body.GetProperty("downvotes").GetInt32());
        Assert.Equal(0, body.GetProperty("score").GetInt32());
        Assert.Equal(-1, body.GetProperty("myVote").GetInt32());

        var asGuest = (await Controller().GetPost(post.Id)).Body();
        Assert.Equal(JsonValueKind.Null, asGuest.GetProperty("myVote").ValueKind);
    }

    [Fact]
    public async Task GetPost_DeletedOrUnknown_Returns404()
    {
        var deleted = await AddPostAsync(await AddUserAsync(), deletedAt: DateTime.UtcNow);

        Assert.Equal(404, (await Controller().GetPost(deleted.Id)).Status());
        Assert.Equal(404, (await Controller().GetPost(Guid.NewGuid())).Status());
    }

    [Fact]
    public async Task GetCategories_AreSortedBySortOrder()
    {
        await AddCategoryAsync("Druga", 2);
        await AddCategoryAsync("Pierwsza", 1);

        Assert.Equal(["Pierwsza", "Druga"], (await Controller().GetCategories()).Column("name"));
    }

    // ===== tworzenie =====

    [Fact]
    public async Task CreatePost_SavesTrimmedPostOfCurrentUser()
    {
        var user = await AddUserAsync();
        var category = await AddCategoryAsync();

        var result = await Controller(user).CreatePost(new()
        {
            Title = "  Tytuł  ", Content = "  Treść  ", CategoryId = category.Id
        });

        Assert.Equal(201, result.Status());
        var post = await NewDb().Posts.SingleAsync();
        Assert.Equal(("Tytuł", "Treść", user.Id), (post.Title, post.Content, post.AuthorId));
        Assert.False(post.IsPinned);
        Assert.False(post.IsLocked);
    }

    [Theory]
    [InlineData("", "Treść", "Podaj tytuł posta.")]
    [InlineData("   ", "Treść", "Podaj tytuł posta.")]
    [InlineData("Tytuł", "  ", "Podaj treść posta.")]
    public async Task CreatePost_WithMissingData_Returns400(string title, string content, string message)
    {
        var category = await AddCategoryAsync();

        var result = await Controller(await AddUserAsync())
            .CreatePost(new() { Title = title, Content = content, CategoryId = category.Id });

        Assert.Equal(400, result.Status());
        Assert.Equal(message, result.Text("message"));
    }

    [Theory]
    [InlineData(200, 201)]
    [InlineData(201, 400)]
    public async Task CreatePost_LimitsTitleTo200Characters(int length, int expectedStatus)
    {
        var category = await AddCategoryAsync();

        var result = await Controller(await AddUserAsync())
            .CreatePost(new() { Title = new string('a', length), Content = "Treść", CategoryId = category.Id });

        Assert.Equal(expectedStatus, result.Status());
    }

    [Fact]
    public async Task CreatePost_InUnknownCategory_Returns400()
    {
        var result = await Controller(await AddUserAsync())
            .CreatePost(new() { Title = "T", Content = "C", CategoryId = Guid.NewGuid() });

        Assert.Equal("Nieprawidłowa kategoria.", result.Text("message"));
    }

    [Fact]
    public async Task CreatePost_ByMutedUser_Returns403()
    {
        var user = await AddUserAsync();
        await AddSanctionAsync(user, await AddUserAsync("mod", Role.ModeratorId), SanctionKind.Mute);
        var category = await AddCategoryAsync();

        var result = await Controller(user).CreatePost(new() { Title = "T", Content = "C", CategoryId = category.Id });

        Assert.Equal(403, result.Status());
        Assert.Equal(0, await NewDb().Posts.CountAsync());
    }

    [Fact]
    public async Task CreatePost_ByGuestOrDeletedUser_Returns401()
    {
        var category = await AddCategoryAsync();
        var request = new CreatePostRequest { Title = "T", Content = "C", CategoryId = category.Id };
        var deleted = await AddUserAsync(deletedAt: DateTime.UtcNow);

        Assert.Equal(401, (await Controller().CreatePost(request)).Status());
        Assert.Equal(401, (await Controller(deleted).CreatePost(request)).Status());
    }
}
