using System.Net;
using System.Net.Sockets;
using System.Text;
using EmailsNotificator.Domain.Emails;
using EmailsNotificator.Infrastructure.Smtp;
using EmailsNotificator.Options;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace EmailsNotificator.Tests;

public class SmtpEmailSenderTests
{
    [Fact]
    public async Task Sends_text_attachment_and_hides_bcc()
    {
        using var server = new FakeSmtpServer();
        byte[] file = [0, 1, 2, 255];
        var message = TestData.Message(DateTimeOffset.UtcNow,
            recipients: [TestData.Recipient("to@example.com"), TestData.Recipient("bcc@example.com", RecipientType.Bcc)],
            attachments: [EmailAttachment.Create("résumé.bin", "not mime", file)]);

        await CreateSender(server.Port).SendAsync(message, CancellationToken.None);

        var received = await MimeMessage.LoadAsync(new MemoryStream(Encoding.Latin1.GetBytes(Assert.Single(server.Messages))));
        Assert.Equal("Café", received.Subject);
        Assert.Equal("Naïve text", received.TextBody?.Trim());
        Assert.Empty(received.Bcc);
        Assert.Contains(server.Recipients, r => r.Contains("bcc@example.com"));

        var attachment = Assert.IsType<MimePart>(Assert.Single(received.Attachments));
        using var content = new MemoryStream();
        await attachment.Content!.DecodeToAsync(content);
        Assert.Equal("résumé.bin", attachment.FileName);
        Assert.Equal(file, content.ToArray());
    }

    [Fact]
    public async Task Rejected_recipient_prevents_delivery_to_everyone()
    {
        using var server = new FakeSmtpServer(rejected: "bad@example.com");
        var message = TestData.Message(DateTimeOffset.UtcNow,
            recipients: [TestData.Recipient("good@example.com"), TestData.Recipient("bad@example.com")]);

        await Assert.ThrowsAsync<SmtpCommandException>(
            () => CreateSender(server.Port).SendAsync(message, CancellationToken.None));
        Assert.Empty(server.Messages);
    }

    [Fact]
    public async Task Rejected_login_reports_server_reason()
    {
        // Gmail closes the connection after a rejection: a second login attempt would hide the reason.
        using var server = new FakeSmtpServer(rejectLogin: true);

        var error = await Assert.ThrowsAsync<AuthenticationException>(() => CreateSender(server.Port, "user", "wrong")
            .SendAsync(TestData.Message(DateTimeOffset.UtcNow), CancellationToken.None));

        Assert.Contains("bad credentials", error.Message);
        Assert.Empty(server.Messages);
    }

    private static SmtpEmailSender CreateSender(int port, string? username = null, string? password = null) => new(new OptionsWrapper<SmtpOptions>(new SmtpOptions
    {
        Username = username,
        Password = password,
        Host = "127.0.0.1",
        Port = port,
        Security = SmtpSecurity.None,
        FromAddress = "noreply@example.com"
    }));

    /// <summary>Minimal SMTP server for a single connection.</summary>
    private sealed class FakeSmtpServer : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly string? _rejected;
        private readonly bool _rejectLogin;

        public List<string> Messages { get; } = [];
        public List<string> Recipients { get; } = [];
        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;

        public FakeSmtpServer(string? rejected = null, bool rejectLogin = false)
        {
            _rejectLogin = rejectLogin;
            _rejected = rejected;
            _listener.Start();
            _ = ServeAsync();
        }

        public void Dispose() => _listener.Stop();

        private async Task ServeAsync()
        {
            using var client = await _listener.AcceptTcpClientAsync();
            using var reader = new StreamReader(client.GetStream(), Encoding.Latin1);
            await using var writer = new StreamWriter(client.GetStream(), Encoding.Latin1) { NewLine = "\r\n", AutoFlush = true };
            await writer.WriteLineAsync("220 test");

            while (await reader.ReadLineAsync() is { } line)
            {
                if (line.StartsWith("RCPT", StringComparison.OrdinalIgnoreCase))
                {
                    var reject = _rejected is not null && line.Contains(_rejected);
                    if (!reject)
                        Recipients.Add(line);
                    await writer.WriteLineAsync(reject ? "550 no such user" : "250 ok");
                }
                else if (_rejectLogin && line.StartsWith("EHLO", StringComparison.OrdinalIgnoreCase))
                {
                    await writer.WriteLineAsync("250-test");
                    await writer.WriteLineAsync("250 AUTH LOGIN PLAIN");
                }
                else if (_rejectLogin && line.StartsWith("AUTH", StringComparison.OrdinalIgnoreCase))
                {
                    await writer.WriteLineAsync("535 bad credentials");
                    return;
                }
                else if (line.StartsWith("DATA", StringComparison.OrdinalIgnoreCase))
                {
                    await writer.WriteLineAsync("354 go");
                    var data = new StringBuilder();
                    while (await reader.ReadLineAsync() is { } text && text != ".")
                        data.Append(text.StartsWith("..") ? text[1..] : text).Append("\r\n");
                    Messages.Add(data.ToString());
                    await writer.WriteLineAsync("250 accepted");
                }
                else if (line.StartsWith("QUIT", StringComparison.OrdinalIgnoreCase))
                {
                    await writer.WriteLineAsync("221 bye");
                    return;
                }
                else
                {
                    await writer.WriteLineAsync("250 ok");
                }
            }
        }
    }
}
