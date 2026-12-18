using backend.Controllers;
using backend.Entities;
using backend.Tests.TestInfrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;

namespace backend.Tests.Controllers;

public class ProfileControllerTests : DatabaseTest
{
    // awatary trafiają do katalogu tymczasowego, a nie do backend/uploads
    private readonly string _root = Directory.CreateTempSubdirectory("forum-testy-").FullName;

    private static readonly byte[] Png = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0];
    private static readonly byte[] Jpg = [255, 216, 255, 224, 0, 0];
    private static readonly byte[] Webp = [82, 73, 70, 70, 0, 0, 0, 0, 87, 69, 66, 80];

    private ProfileController Controller(User? user) =>
        SignIn(new ProfileController(NewDb(), new FakeEnvironment(_root)), user);

    private string[] SavedAvatars()
    {
        var directory = Path.Combine(_root, "uploads", "avatars");
        return Directory.Exists(directory) ? Directory.GetFiles(directory) : [];
    }

    private static AvatarUploadRequest Upload(byte[] bytes) =>
        new() { File = new FormFile(new MemoryStream(bytes), 0, bytes.Length, "File", "avatar.png") };

    public override void Dispose()
    {
        base.Dispose();
        Directory.Delete(_root, recursive: true);
        GC.SuppressFinalize(this);
    }

    // ===== dane profilu =====

    [Fact]
    public async Task GetProfile_ReturnsOwnProfile()
    {
        var user = await AddUserAsync("marek");

        Assert.Equal("marek", (await Controller(user).GetProfile()).Text("username"));
        Assert.Equal(401, (await Controller(null).GetProfile()).Status());
    }

    [Fact]
    public async Task GetProfile_OfDeletedUser_Returns404() =>
        Assert.Equal(404, (await Controller(await AddUserAsync(deletedAt: DateTime.UtcNow)).GetProfile()).Status());

    [Fact]
    public async Task UpdateProfile_SavesTrimmedData()
    {
        var user = await AddUserAsync("marek");

        var result = await Controller(user).UpdateProfile(new() { Username = " marek2 ", Bio = " Łowię szczupaki " });

        Assert.Equal(200, result.Status());
        var saved = await NewDb().Users.SingleAsync();
        Assert.Equal(("marek2", "Łowię szczupaki"), (saved.Username, saved.Bio));
    }

    [Theory]
    [InlineData("", 0, 400)]
    [InlineData("ab", 0, 400)]
    [InlineData("abc", 0, 200)]
    [InlineData("abcdefghijabcdefghijabcdefghij", 0, 200)]    // 30 znaków
    [InlineData("abcdefghijabcdefghijabcdefghijk", 0, 400)]   // 31 znaków
    [InlineData("marek", 500, 200)]
    [InlineData("marek", 501, 400)]
    public async Task UpdateProfile_ValidatesLengths(string username, int bioLength, int expectedStatus)
    {
        var result = await Controller(await AddUserAsync())
            .UpdateProfile(new() { Username = username, Bio = new string('x', bioLength) });

        Assert.Equal(expectedStatus, result.Status());
    }

    [Fact]
    public async Task UpdateProfile_WithTakenUsername_Returns409_ButOwnNameIsFine()
    {
        var user = await AddUserAsync("marek");
        await AddUserAsync("ania");

        Assert.Equal(409, (await Controller(user).UpdateProfile(new() { Username = "ANIA" })).Status());
        Assert.Equal(200, (await Controller(user).UpdateProfile(new() { Username = "Marek" })).Status());
    }

    // ZNANY BŁĄD: sprawdzenie pomija usunięte konta, ale unikalny indeks w bazie już nie -> wyjątek i HTTP 500.
    // Test NIE PRZECHODZI, dopóki ProfileController nie zostanie poprawiony.
    [Fact]
    public async Task UpdateProfile_WithUsernameOfDeletedUser_Returns409()
    {
        var user = await AddUserAsync("marek");
        await AddUserAsync("usuniety", deletedAt: DateTime.UtcNow);

        Assert.Equal(409, (await Controller(user).UpdateProfile(new() { Username = "usuniety" })).Status());
    }

    // ZNANY BŁĄD: rejestracja pozwala tylko na litery, cyfry i _, a edycja profilu na dowolne znaki.
    // Logowanie przyjmuje nick ALBO e-mail, więc gdy ktoś ze starszym kontem ustawi sobie jako nick cudzy adres,
    // właściciel adresu nie zaloguje się już e-mailem. Test NIE PRZECHODZI, dopóki ProfileController nie zostanie poprawiony.
    [Fact]
    public async Task UpdateProfile_WithSomeoneElsesEmailAsUsername_Returns400()
    {
        var user = await AddUserAsync("marek");
        var victim = await AddUserAsync("ania");

        Assert.Equal(400, (await Controller(user).UpdateProfile(new() { Username = victim.Email })).Status());
    }

    // ===== awatar =====

    [Fact]
    public async Task UploadAvatar_DetectsTypeFromContentNotFromName()
    {
        var user = await AddUserAsync();

        foreach (var (bytes, extension) in new[] { (Png, ".png"), (Jpg, ".jpg"), (Webp, ".webp") })
        {
            var result = await Controller(user).UploadAvatar(Upload(bytes));

            Assert.Equal(200, result.Status());
            Assert.EndsWith(extension, result.Text("avatarFilename"));
        }
    }

    [Fact]
    public async Task UploadAvatar_ReplacesPreviousFile()
    {
        var user = await AddUserAsync();
        await Controller(user).UploadAvatar(Upload(Png));
        var first = Assert.Single(SavedAvatars());

        await Controller(user).UploadAvatar(Upload(Jpg));

        var second = Assert.Single(SavedAvatars());
        Assert.NotEqual(first, second);
        Assert.Equal(Path.GetFileName(second), (await NewDb().Users.SingleAsync()).AvatarFilename);
    }

    [Fact]
    public async Task UploadAvatar_RejectsMissingEmptyTooBigAndNonImageFiles()
    {
        var user = await AddUserAsync();
        var tooBig = new byte[2 * 1024 * 1024 + 1];
        Png.CopyTo(tooBig, 0);

        foreach (var request in new[]
                 {
                     new AvatarUploadRequest(), Upload([]), Upload(tooBig), Upload("<script>alert(1)</script>"u8.ToArray())
                 })
            Assert.Equal(400, (await Controller(user).UploadAvatar(request)).Status());

        Assert.Empty(SavedAvatars());
    }

    [Fact]
    public async Task GetAvatar_ReturnsUploadedImage()
    {
        var user = await AddUserAsync();
        await Controller(user).UploadAvatar(Upload(Png));

        var result = Assert.IsType<PhysicalFileResult>(await Controller(null).GetAvatar(user.Id));

        Assert.Equal("image/png", result.ContentType);
        Assert.Equal(Png, await File.ReadAllBytesAsync(result.FileName));
    }

    [Fact]
    public async Task GetAvatar_WithoutAvatarOrWithMissingOrUnsafeFile_Returns404()
    {
        var user = await AddUserAsync();
        Assert.Equal(404, (await Controller(null).GetAvatar(user.Id)).Status());

        await File.WriteAllTextAsync(Path.Combine(_root, "appsettings.json"), "{}");
        foreach (var filename in new[] { "nie-ma-takiego.png", "../../appsettings.json" })
        {
            await NewDb().Users.ExecuteUpdateAsync(s => s.SetProperty(u => u.AvatarFilename, filename));
            Assert.Equal(404, (await Controller(null).GetAvatar(user.Id)).Status());
        }
    }

    // ===== historia =====

    [Fact]
    public async Task GetMyPosts_ReturnsOwnVisiblePostsWithScore()
    {
        var user = await AddUserAsync("marek");
        var other = await AddUserAsync("ania");
        var post = await AddPostAsync(user, title: "mój");
        await AddPostAsync(user, title: "usunięty", deletedAt: DateTime.UtcNow);
        await AddPostAsync(other, title: "cudzy");
        await RatePostAsync(post, other, -1);

        var result = await Controller(user).GetMyPosts();

        Assert.Equal(["mój"], result.Column("title"));
        Assert.Equal(-1, result.Body()[0].GetProperty("score").GetInt32());
    }

    [Fact]
    public async Task GetMyComments_HidesDeletedOnesAndThoseUnderDeletedPosts()
    {
        var user = await AddUserAsync("marek");
        var post = await AddPostAsync(user, title: "Temat");
        await AddCommentAsync(post, user, "widoczny");
        await AddCommentAsync(post, user, "usunięty", deletedAt: DateTime.UtcNow);
        await AddCommentAsync(await AddPostAsync(user, deletedAt: DateTime.UtcNow), user, "pod usuniętym postem");

        var result = await Controller(user).GetMyComments();

        Assert.Equal(["widoczny"], result.Column("content"));
        Assert.Equal(["Temat"], result.Column("postTitle"));
    }

    private class FakeEnvironment(string root) : IWebHostEnvironment
    {
        public string ContentRootPath { get; set; } = root;
        public string WebRootPath { get; set; } = root;
        public string EnvironmentName { get; set; } = "Testing";
        public string ApplicationName { get; set; } = "backend.Tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
