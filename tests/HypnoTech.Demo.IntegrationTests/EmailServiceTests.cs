using System;
using System.IO;
using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using HypnoTech.Common.Dal.Repositories;
using HypnoTech.Common.Emails;
using HypnoTech.Common.Models;
using HypnoTech.Common.Models.Settings;
using Xunit;

namespace HypnoTech.Demo.IntegrationTests;

public sealed class EmailServiceTests
{
    [Theory]
    [InlineData(false, "MAIL FROM:")]
    [InlineData(true, "STARTTLS")]
    public async Task SendEmailAsync_uses_the_configured_port_and_tls_mode(bool useStartTls, string expectedCommand)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var settings = new Settings(new EmailConfig
        {
            EnableEmails = true,
            Sender = "sender@example.test",
            SmtpServer = IPAddress.Loopback.ToString(),
            SmtpPort = ((IPEndPoint)listener.LocalEndpoint).Port,
            UseStartTls = useStartTls
        });

        var command = ReadCommandAsync(listener, timeout.Token);
        var service = new EmailService(settings, settings);
        await Assert.ThrowsAnyAsync<SmtpException>(() => service.SendEmailAsync(
            "recipient@example.test", "SmtpTest", "SmtpTest", new Message(), timeout.Token));

        Assert.StartsWith(expectedCommand, await command);
    }

    private static async Task<string> ReadCommandAsync(TcpListener listener, CancellationToken token)
    {
        using var connection = await listener.AcceptTcpClientAsync(token);
        await using var stream = connection.GetStream();
        using var reader = new StreamReader(stream);
        await using var writer = new StreamWriter(stream) { NewLine = "\r\n", AutoFlush = true };
        await writer.WriteLineAsync("220 relay.example.test ready");
        Assert.StartsWith("EHLO ", await reader.ReadLineAsync(token));
        await writer.WriteLineAsync("250-relay.example.test\r\n250 STARTTLS");
        var command = await reader.ReadLineAsync(token);
        // Stop before any certificate, credentials or message data are exchanged.
        await writer.WriteLineAsync("554 Test complete");
        return command;
    }

    private sealed class Settings(EmailConfig email) : IConfigAdminRepository, IEmailTemplateRepository
    {
        public Task<Config> GetConfigAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new Config { MainSite = new MainSiteConfig(), Email = email });

        public Task SetConfigAsync(Config config, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<EmailTemplate> GetEmailTemplateAsync(string type, CancellationToken cancellationToken = default) =>
            Task.FromResult(new EmailTemplate { Subject = "Test", Body = "Example" });
    }

    private sealed class Message : BaseEmailViewModel
    {
        public override void AfterApply() { }
    }
}
