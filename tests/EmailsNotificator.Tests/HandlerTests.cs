using EmailsNotificator.Application.Abstractions;
using EmailsNotificator.Application.Emails;
using EmailsNotificator.Domain.Emails;
using EmailsNotificator.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace EmailsNotificator.Tests;

public class HandlerTests
{
    private readonly FakeStore _store = new();
    private readonly FakeSender _sender = new();
    private readonly EmailDeliveryOptions _options = new() { DefaultMaxRetries = 7, SendTimeout = TimeSpan.FromMilliseconds(50) };

    [Theory]
    [InlineData(null, 7)]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    public async Task Default_retries_are_used_only_when_not_specified(int? requested, int expected)
    {
        await Queue(requested);

        Assert.Equal(expected, Assert.Single(_store.Messages).MaxRetries);
    }

    [Fact]
    public async Task Same_idempotency_key_does_not_create_duplicate()
    {
        var first = await Queue(null, "key");
        var second = await Queue(null, "key");

        Assert.Equal(first, second);
        Assert.Single(_store.Messages);
    }

    [Fact]
    public async Task Parallel_request_with_same_key_returns_saved_message()
    {
        var winner = Guid.NewGuid();
        _store.OnSave = () =>
        {
            _store.WinnerId = winner;
            throw new UniqueConflictException(new Exception());
        };

        Assert.Equal(winner, await Queue(null, "key"));
    }

    [Fact]
    public async Task Successful_delivery_marks_message_sent()
    {
        await Queue(1);
        await Deliver();

        Assert.Equal(EmailStatus.Sent, _store.Messages[0].Status);
        Assert.Equal(1, _sender.Calls);
    }

    [Fact]
    public async Task Sender_error_schedules_retry()
    {
        _sender.Behavior = _ => throw new IOException("no connection");
        await Queue(1);
        await Deliver();

        var message = _store.Messages[0];
        Assert.Equal(EmailStatus.Pending, message.Status);
        Assert.Equal("no connection", message.Attempts[0].Error);
        Assert.True(message.NextAttemptAt > DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Hung_server_is_treated_as_failed_attempt()
    {
        _sender.Behavior = token => Task.Delay(Timeout.Infinite, token);
        await Queue(0);
        await Deliver();

        Assert.Equal(EmailStatus.Failed, _store.Messages[0].Status);
    }

    [Fact]
    public async Task Message_taken_by_another_instance_is_not_sent()
    {
        await Queue(0);
        _store.OnSave = () => throw new ConcurrencyConflictException(new Exception());
        await Deliver();

        Assert.Equal(0, _sender.Calls);
    }

    private Task<Guid> Queue(int? maxRetries, string? key = null) =>
        new QueueEmailHandler(_store, _store, new OptionsWrapper<EmailDeliveryOptions>(_options), TimeProvider.System).HandleAsync(
            new QueueEmailCommand("service", key, ["user@example.com"], [], [], "Café", "Naïve text", false, maxRetries, []),
            CancellationToken.None);

    private Task Deliver() =>
        new DeliverEmailHandler(_store, _store, _sender, new OptionsWrapper<EmailDeliveryOptions>(_options), TimeProvider.System,
            NullLogger<DeliverEmailHandler>.Instance).HandleAsync(_store.Messages[0].Id, CancellationToken.None);

    private sealed class FakeSender : IEmailSender
    {
        public int Calls { get; private set; }
        public Func<CancellationToken, Task> Behavior { get; set; } = _ => Task.CompletedTask;

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            Calls++;
            return Behavior(cancellationToken);
        }
    }

    private sealed class FakeStore : IEmailMessageRepository, IUnitOfWork
    {
        public List<EmailMessage> Messages { get; } = [];
        public Action OnSave { get; set; } = () => { };
        public Guid? WinnerId { get; set; }

        public void Add(EmailMessage message) => Messages.Add(message);

        public Task<EmailMessage?> GetAsync(Guid id, CancellationToken cancellationToken) =>
            Task.FromResult(Messages.SingleOrDefault(m => m.Id == id));

        public Task<Guid?> FindIdByIdempotencyKeyAsync(string clientId, string key, CancellationToken cancellationToken) =>
            Task.FromResult(WinnerId ?? Messages.FirstOrDefault(m => m.ClientId == clientId && m.IdempotencyKey == key)?.Id);

        public Task<IReadOnlyList<Guid>> GetDueIdsAsync(DateTimeOffset now, int limit, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task SaveChangesAsync(CancellationToken cancellationToken)
        {
            OnSave();
            return Task.CompletedTask;
        }
    }
}
