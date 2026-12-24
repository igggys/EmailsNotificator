using EmailsNotificator.Application.Abstractions;
using EmailsNotificator.Domain.Emails;
using EmailsNotificator.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EmailsNotificator.Application.Emails;

/// <summary>Performs a single email delivery attempt.</summary>
public sealed class DeliverEmailHandler(
    IEmailMessageRepository repository,
    IUnitOfWork unitOfWork,
    IEmailSender sender,
    IOptions<EmailDeliveryOptions> options,
    TimeProvider timeProvider,
    ILogger<DeliverEmailHandler> logger)
{
    public async Task HandleAsync(Guid messageId, CancellationToken cancellationToken)
    {
        var settings = options.Value;

        if (await repository.GetAsync(messageId, cancellationToken) is not { } message)
            return;

        var started = message.TryBeginAttempt(timeProvider.GetUtcNow(), settings.AttemptLease);

        try
        {
            // The attempt is recorded before sending: the row version check guarantees
            // that only one service instance takes the email.
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ConcurrencyConflictException)
        {
            logger.LogDebug("Email {MessageId} is already being processed by another instance", messageId);
            return;
        }

        if (!started)
            return;

        // A delivery in progress is not interrupted on shutdown, otherwise its outcome would remain unknown.
        var error = await SendAsync(message, settings.SendTimeout);
        var now = timeProvider.GetUtcNow();

        if (error is null)
        {
            message.MarkSent(now);
            logger.LogInformation("Email {MessageId} was sent on attempt {Attempt}", messageId, message.AttemptCount);
        }
        else
        {
            message.MarkAttemptFailed(now, error.Message, new RetryBackoff(settings.InitialRetryDelay, settings.MaxRetryDelay));

            // Only a final failure is an error: a retry will fix intermediate ones.
            var level = message.Status == EmailStatus.Failed ? LogLevel.Error : LogLevel.Warning;
            logger.Log(level, error,
                "Email {MessageId}: attempt {Attempt} of {Total} failed, status {Status}, next attempt {NextAttemptAt}",
                messageId, message.AttemptCount, message.MaxRetries + 1, message.Status, message.NextAttemptAt);
        }

        await unitOfWork.SaveChangesAsync(CancellationToken.None);
    }

    private async Task<Exception?> SendAsync(EmailMessage message, TimeSpan timeout)
    {
        using var timeoutSource = new CancellationTokenSource(timeout);

        try
        {
            await sender.SendAsync(message, timeoutSource.Token);
            return null;
        }
        catch (OperationCanceledException exception) when (timeoutSource.IsCancellationRequested)
        {
            return new TimeoutException($"The SMTP server did not respond within {timeout.TotalSeconds:0} s.", exception);
        }
        catch (Exception exception)
        {
            return exception;
        }
    }
}
