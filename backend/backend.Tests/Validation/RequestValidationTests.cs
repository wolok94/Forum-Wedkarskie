using System.ComponentModel.DataAnnotations;
using backend.DTOs.Account;
using backend.DTOs.Auth;
using backend.DTOs.Moderation;
using backend.DTOs.Reports;
using backend.DTOs.TwoFactor;
using backend.Entities.Enums;

namespace backend.Tests.Validation;

// Reguły z atrybutów [Required], [RegularExpression] itd. oraz z metod Validate().
public class RequestValidationTests
{
    private static List<string> Errors(object request)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        return [.. results.SelectMany(r => r.MemberNames)];
    }

    private static RegisterRequest Registration(string username = "marek_99", string email = "a@forum.test",
        string password = "Haslo123") => new() { Username = username, Email = email, Password = password };

    [Theory]
    [InlineData("marek_99", true)]
    [InlineData("abc", true)]
    [InlineData("ab", false)]
    [InlineData("abcdefghijabcdefghijabcdefghijk", false)]   // 31 znaków
    [InlineData("marek nowak", false)]
    [InlineData("żółw", false)]
    [InlineData("a@b.pl", false)]
    [InlineData("", false)]
    public void Register_Username(string username, bool valid) =>
        Assert.Equal(valid, Errors(Registration(username: username)).Count == 0);

    [Theory]
    [InlineData("a@forum.test", true)]
    [InlineData("bez-malpy", false)]
    [InlineData("", false)]
    public void Register_Email(string email, bool valid) =>
        Assert.Equal(valid, Errors(Registration(email: email)).Count == 0);

    public static TheoryData<string, bool> Passwords => new()
    {
        { "Haslo123", true },
        { "żółwie12", true },                    // litery spoza ASCII też się liczą
        { "Haslo12", false },                    // 7 znaków
        { "samelitery", false },
        { "1234567890", false },
        { new string('a', 71) + "1", true },     // dokładnie 72 bajty – limit BCrypta
        { new string('a', 72) + "1", false },
        { new string('ż', 36) + "1", false },    // 37 znaków, ale 73 bajty
        { "", false }
    };

    [Theory]
    [MemberData(nameof(Passwords))]
    public void RegisterAndChangePassword_HaveTheSamePasswordRules(string password, bool valid)
    {
        Assert.Equal(valid, Errors(Registration(password: password)).Count == 0);
        Assert.Equal(valid, Errors(new ChangePasswordRequest { CurrentPassword = "x", NewPassword = password }).Count == 0);
    }

    [Theory]
    [InlineData("123456", true)]
    [InlineData(" 123456 ", true)]
    [InlineData("12345", false)]
    [InlineData("1234567", false)]
    [InlineData("12a456", false)]
    public void Codes_MustHaveSixDigits(string code, bool valid)
    {
        object[] requests =
        [
            new TwoFactorLoginRequest { ChallengeId = Guid.NewGuid(), Code = code },
            new ConfirmCodeRequest { Code = code },
            new DisableTwoFactorRequest { Password = "x", Code = code },
            new ChangePasswordRequest { CurrentPassword = "x", NewPassword = "Haslo123", Code = code },
            new ChangeEmailRequest { NewEmail = "a@forum.test", Password = "x", NewEmailCode = code, CurrentEmailCode = code }
        ];

        Assert.All(requests, r => Assert.Equal(valid, Errors(r).Count == 0));
    }

    [Fact]
    public void Codes_CanBeOmitted_WhenAskingForThem()
    {
        Assert.Empty(Errors(new DisableTwoFactorRequest { Password = "x" }));
        Assert.Empty(Errors(new ChangeEmailRequest { NewEmail = "a@forum.test", Password = "x" }));
    }

    [Fact]
    public void Login_RequiresLoginAndPassword() =>
        Assert.Equal(["Login", "Password"], Errors(new LoginRequest()));

    [Fact]
    public void Report_MustPointToExactlyOneTarget()
    {
        Assert.Empty(Errors(new CreateReportRequest { PostId = Guid.NewGuid(), Reason = ReportReason.Spam }));
        Assert.Empty(Errors(new CreateReportRequest { CommentId = Guid.NewGuid(), Reason = ReportReason.Spam }));
        Assert.NotEmpty(Errors(new CreateReportRequest { Reason = ReportReason.Spam }));
        Assert.NotEmpty(Errors(new CreateReportRequest
        {
            PostId = Guid.NewGuid(), CommentId = Guid.NewGuid(), Reason = ReportReason.Spam
        }));
    }

    [Fact]
    public void Report_RequiresReason() =>
        Assert.Equal(["Reason"], Errors(new CreateReportRequest { PostId = Guid.NewGuid() }));

    [Theory]
    [InlineData(ReportReason.Spam, null, true)]
    [InlineData(ReportReason.Other, null, false)]
    [InlineData(ReportReason.Other, "  ", false)]
    [InlineData(ReportReason.Other, "Podszywa się pod kogoś", true)]
    public void Report_OtherReason_RequiresDescription(ReportReason reason, string? description, bool valid) =>
        Assert.Equal(valid, Errors(new CreateReportRequest
        {
            PostId = Guid.NewGuid(), Reason = reason, Description = description
        }).Count == 0);

    [Theory]
    [InlineData("Spam", null, true)]
    [InlineData("Spam", 1, true)]
    [InlineData("Spam", 525600, true)]
    [InlineData("Spam", 0, false)]
    [InlineData("Spam", 525601, false)]
    [InlineData("", null, false)]
    public void Sanction_RequiresReasonAndSensibleDuration(string reason, int? minutes, bool valid) =>
        Assert.Equal(valid, Errors(new ApplySanctionRequest
        {
            SanctionTypeId = Guid.NewGuid(), Reason = reason, DurationMinutes = minutes
        }).Count == 0);
}
