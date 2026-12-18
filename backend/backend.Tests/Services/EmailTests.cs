using System.Net;
using backend.Options;
using backend.Services;
using backend.Tests.TestInfrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace backend.Tests.Services;

public class EmailTests
{
    private readonly FakeEmailSender _emails = new();
    private AccountNotifier Notifier => new(_emails, NullLogger<AccountNotifier>.Instance);

    [Fact]
    public async Task Notifier_SendsMatchingMessageForEachChange()
    {
        await Notifier.TwoFactorEnabledAsync("a@forum.test");
        await Notifier.TwoFactorDisabledAsync("a@forum.test");
        await Notifier.PasswordChangedAsync("a@forum.test");

        Assert.Collection(_emails.Sent,
            m => Assert.Contains("włączono weryfikację", m.Subject),
            m => Assert.Contains("WYŁĄCZONO weryfikację", m.Subject),
            m => Assert.Contains("zmieniono hasło", m.Subject));
        Assert.All(_emails.Sent, m => Assert.Equal("a@forum.test", m.To));
    }

    [Fact]
    public async Task Notifier_EmailChanged_WarnsOldAddressWithoutRevealingFullNewOne()
    {
        await Notifier.EmailChangedAsync("stary@forum.test", "nowy@forum.test");

        Assert.Equal(["stary@forum.test", "nowy@forum.test"], _emails.Sent.Select(m => m.To));
        Assert.Contains("no***@forum.test", _emails.Sent[0].Body);
        Assert.DoesNotContain("nowy@forum.test", _emails.Sent[0].Body);
    }

    [Fact]
    public async Task Notifier_WhenEmailServerFails_DoesNotThrow()
    {
        _emails.ShouldFail = true;

        await Notifier.PasswordChangedAsync("a@forum.test");   // wyjątek oznaczałby błąd testu
    }

    [Fact]
    public async Task ConsoleEmailSender_WritesWholeMessageToLog()
    {
        var logger = new ListLogger();

        await new ConsoleEmailSender(logger).SendAsync("a@forum.test", "Temat", "Kod: 123456");

        var entry = Assert.Single(logger.Entries);
        Assert.Contains("a@forum.test", entry);
        Assert.Contains("Kod: 123456", entry);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("  ", false)]
    [InlineData("smtp.example.com", true)]
    public void SmtpOptions_AreConfigured_OnlyWithHost(string host, bool expected) =>
        Assert.Equal(expected, new SmtpOptions { Host = host }.IsConfigured);

    [Fact]
    public void GetClientIp_ReturnsAddressOrUnknown()
    {
        var context = new DefaultHttpContext();
        Assert.Equal("unknown", context.GetClientIp());

        context.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.7");
        Assert.Equal("10.0.0.7", context.GetClientIp());
    }

    private class ListLogger : ILogger<ConsoleEmailSender>
    {
        public List<string> Entries { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? ex,
            Func<TState, Exception?, string> formatter) => Entries.Add(formatter(state, ex));
    }
}
