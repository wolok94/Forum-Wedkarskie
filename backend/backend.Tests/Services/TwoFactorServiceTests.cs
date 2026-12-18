using backend.Entities;
using backend.Entities.Enums;
using backend.Services;
using backend.Services.Interfaces;
using backend.Tests.TestInfrastructure;
using Microsoft.EntityFrameworkCore;

namespace backend.Tests.Services;

public class TwoFactorServiceTests : DatabaseTest
{
    private Task<TwoFactorIssueResult> IssueAsync(User user, TwoFactorPurpose purpose = TwoFactorPurpose.Login,
        string? target = null) =>
        TwoFactor().IssueCodeAsync(user.Id, target ?? user.Email, purpose, user.Username, Ip, target);

    private Task ExpireCodesAsync() => NewDb().TwoFactorCodes.ExecuteUpdateAsync(s =>
        s.SetProperty(c => c.ExpiresAt, DateTime.UtcNow.AddMinutes(-1)));

    // ===== wysyłanie kodu =====

    [Fact]
    public async Task IssueCode_SendsSixDigitCodeAndStoresOnlyItsHash()
    {
        var user = await AddUserAsync();

        var result = await IssueAsync(user);

        Assert.True(result.Success);
        var code = Emails.LastCodeFor(user.Email);
        Assert.Matches(@"^\d{6}$", code);

        var entity = await NewDb().TwoFactorCodes.SingleAsync();
        Assert.Equal(result.ChallengeId, entity.Id);
        Assert.NotEqual(code, entity.CodeHash);
        Assert.True(BCrypt.Net.BCrypt.Verify(code, entity.CodeHash));
        Assert.Equal(entity.CreatedAt.AddMinutes(10), entity.ExpiresAt);
        Assert.Equal([SecurityEventTypes.TwoFactorCodeSent], await EventsOfAsync(user.Id));
    }

    [Fact]
    public async Task IssueCode_DuringCooldown_IsRejectedWithRemainingTime()
    {
        var user = await AddUserAsync();
        await IssueAsync(user);

        var second = await IssueAsync(user);

        Assert.False(second.Success);
        Assert.InRange(second.RetryAfterSeconds!.Value, 1, 60);
        Assert.Single(Emails.Sent);
    }

    [Fact]
    public async Task IssueCode_CooldownIsSeparateForEachPurpose()
    {
        var user = await AddUserAsync();
        await IssueAsync(user, TwoFactorPurpose.ChangeEmail);

        Assert.True((await IssueAsync(user, TwoFactorPurpose.ConfirmNewEmail)).Success);
    }

    [Fact]
    public async Task IssueCode_InvalidatesPreviousCodeOfSamePurpose()
    {
        var user = await AddUserAsync();
        var first = await IssueAsync(user);
        var firstCode = Emails.LastCodeFor(user.Email);
        await SkipCooldownAsync();
        await IssueAsync(user);

        Assert.False((await TwoFactor().VerifyChallengeAsync(first.ChallengeId, firstCode, Ip)).Success);
    }

    [Fact]
    public async Task IssueCode_WhenEmailFails_RemovesCodeSoUserCanRetryImmediately()
    {
        var user = await AddUserAsync();
        Emails.ShouldFail = true;

        var failed = await IssueAsync(user);

        Assert.False(failed.Success);
        Assert.Equal(0, await NewDb().TwoFactorCodes.CountAsync());

        Emails.ShouldFail = false;
        Assert.True((await IssueAsync(user)).Success);
    }

    // ===== sprawdzanie kodu logowania =====

    [Fact]
    public async Task VerifyChallenge_WithCorrectCode_SucceedsOnlyOnce()
    {
        var user = await AddUserAsync();
        var issued = await IssueAsync(user);
        var code = Emails.LastCodeFor(user.Email);

        var first = await TwoFactor().VerifyChallengeAsync(issued.ChallengeId, $" {code} ", Ip);
        var second = await TwoFactor().VerifyChallengeAsync(issued.ChallengeId, code, Ip);

        Assert.True(first.Success);
        Assert.Equal(user.Id, first.UserId);
        Assert.False(second.Success);
        Assert.Contains(SecurityEventTypes.TwoFactorOk, await EventsOfAsync(user.Id));
    }

    [Fact]
    public async Task VerifyChallenge_WithWrongCode_CountsAttemptAndTellsHowManyAreLeft()
    {
        var user = await AddUserAsync();
        var issued = await IssueAsync(user);

        var result = await TwoFactor().VerifyChallengeAsync(issued.ChallengeId, Emails.WrongCodeFor(user.Email), Ip);

        Assert.False(result.Success);
        Assert.Contains("Pozostałe próby: 2", result.Error);
        Assert.Equal(1, (await NewDb().TwoFactorCodes.SingleAsync()).FailedAttempts);
        Assert.Contains(SecurityEventTypes.TwoFactorFailed, await EventsOfAsync(user.Id));
    }

    [Fact]
    public async Task VerifyChallenge_AfterTooManyAttempts_RejectsEvenCorrectCode()
    {
        var user = await AddUserAsync();
        var issued = await IssueAsync(user);
        for (var i = 0; i < TwoFactorSettings.MaxAttempts; i++)
            await TwoFactor().VerifyChallengeAsync(issued.ChallengeId, Emails.WrongCodeFor(user.Email), Ip);

        var result = await TwoFactor().VerifyChallengeAsync(issued.ChallengeId, Emails.LastCodeFor(user.Email), Ip);

        Assert.False(result.Success);
        Assert.Contains("Zbyt wiele nieudanych prób", result.Error);
    }

    [Fact]
    public async Task VerifyChallenge_WithExpiredCode_Fails()
    {
        var user = await AddUserAsync();
        var issued = await IssueAsync(user);
        await ExpireCodesAsync();

        Assert.False((await TwoFactor()
            .VerifyChallengeAsync(issued.ChallengeId, Emails.LastCodeFor(user.Email), Ip)).Success);
    }

    [Fact]
    public async Task VerifyChallenge_DoesNotAcceptCodeIssuedForOtherPurpose()
    {
        var user = await AddUserAsync();
        var issued = await IssueAsync(user, TwoFactorPurpose.ChangePassword);

        Assert.False((await TwoFactor()
            .VerifyChallengeAsync(issued.ChallengeId, Emails.LastCodeFor(user.Email), Ip)).Success);
    }

    // ===== sprawdzanie kodu operacji na koncie =====

    [Fact]
    public async Task VerifyLatest_WithoutConsume_LeavesCodeUsable()
    {
        var user = await AddUserAsync();
        await IssueAsync(user, TwoFactorPurpose.ChangeEmail);
        var code = Emails.LastCodeFor(user.Email);

        var check = await TwoFactor().VerifyLatestAsync(user.Id, TwoFactorPurpose.ChangeEmail, code, Ip, consume: false);

        Assert.True(check.Success);
        Assert.True(await TwoFactor().ConsumeAsync(check.CodeId));
        Assert.False(await TwoFactor().ConsumeAsync(check.CodeId));
    }

    [Fact]
    public async Task VerifyLatest_WorksOnlyForAddressTheCodeWasSentTo()
    {
        var user = await AddUserAsync();
        await IssueAsync(user, TwoFactorPurpose.ConfirmNewEmail, target: "nowy@forum.test");
        var code = Emails.LastCodeFor("nowy@forum.test");

        Task<TwoFactorVerifyResult> Verify(string target) => TwoFactor()
            .VerifyLatestAsync(user.Id, TwoFactorPurpose.ConfirmNewEmail, code, Ip, target);

        Assert.False((await Verify("podmieniony@forum.test")).Success);
        Assert.True((await Verify("NOWY@forum.test")).Success);
    }

    [Fact]
    public async Task Consume_WhenOneOfCodesIsInvalid_ConsumesNone()
    {
        var user = await AddUserAsync();
        var valid = (await IssueAsync(user, TwoFactorPurpose.ChangeEmail)).ChallengeId;

        Assert.False(await TwoFactor().ConsumeAsync(valid, Guid.NewGuid()));

        Assert.Null((await NewDb().TwoFactorCodes.SingleAsync()).UsedAt);
    }

    [Fact]
    public async Task InvalidateActiveCodes_WithPurpose_LeavesOtherPurposes()
    {
        var user = await AddUserAsync();
        await IssueAsync(user, TwoFactorPurpose.ChangeEmail);
        await IssueAsync(user, TwoFactorPurpose.ChangePassword);

        await TwoFactor().InvalidateActiveCodesAsync(user.Id, TwoFactorPurpose.ChangeEmail);

        var active = await NewDb().TwoFactorCodes.SingleAsync(c => c.UsedAt == null);
        Assert.Equal(TwoFactorPurpose.ChangePassword, active.Purpose);

        await TwoFactor().InvalidateActiveCodesAsync(user.Id);
        Assert.False(await NewDb().TwoFactorCodes.AnyAsync(c => c.UsedAt == null));
    }

    // ===== StepUp: "potwierdź operację kodem" =====

    [Fact]
    public async Task StepUp_WithoutCodeSendsIt_WithCodeVerifiesIt()
    {
        var user = await AddUserAsync("marek");
        Task<StepUpResult> StepUp(string? code) => TwoFactor()
            .StepUpAsync(user.Id, user.Email, user.Username, TwoFactorPurpose.ChangePassword, code, Ip);

        var sent = await StepUp(null);
        Assert.Equal(StepUpStatus.CodeSent, sent.Status);
        Assert.Equal("ma***@forum.test", sent.MaskedEmail);

        Assert.Equal(StepUpStatus.Failed, (await StepUp(Emails.WrongCodeFor(user.Email))).Status);
        Assert.Equal(StepUpStatus.Verified, (await StepUp(Emails.LastCodeFor(user.Email))).Status);
    }

    [Theory]
    [InlineData("marek@forum.test", "ma***@forum.test")]
    [InlineData("ab@forum.test", "a***@forum.test")]
    [InlineData("a@forum.test", "a***@forum.test")]
    [InlineData("@forum.test", "***")]
    [InlineData("bez-malpy", "***")]
    public void MaskEmail_HidesLocalPart(string email, string expected) =>
        Assert.Equal(expected, TwoFactorService.MaskEmail(email));
}
