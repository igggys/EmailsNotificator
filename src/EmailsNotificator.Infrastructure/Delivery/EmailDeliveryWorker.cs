using EmailsNotificator.Application.Emails;
using EmailsNotificator.Domain.Emails;
using EmailsNotificator.Options;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace EmailsNotificator.Infrastructure.Delivery;

/// <summary>Periodically picks up emails that are due from the database. Can run in several instances.</summary>
internal sealed class EmailDeliveryWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<EmailDeliveryOptions> options,
    TimeProvider timeProvider,
    ILogger<EmailDeliveryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;

        while (!stoppingToken.IsCancellationRequested)
        {
            var processed = 0;

            try
            {
                processed = await ProcessBatchAsync(settings, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Failed to process the email queue");
            }

            // A full batch means there are probably more emails in the queue.
            if (processed < settings.BatchSize)
                await Task.Delay(settings.PollingInterval, timeProvider, stoppingToken)
                    .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    /// <returns>Number of emails processed without internal errors.</returns>
    private async Task<int> ProcessBatchAsync(EmailDeliveryOptions settings, CancellationToken stoppingToken)
    {
        IReadOnlyList<Guid> ids;
        await using (var scope = scopeFactory.CreateAsyncScope())
        {
            var repository = scope.ServiceProvider.GetRequiredService<IEmailMessageRepository>();
            ids = await repository.GetDueIdsAsync(timeProvider.GetUtcNow(), settings.BatchSize, stoppingToken);
        }

        var processed = 0;
        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = settings.MaxParallelism,
            CancellationToken = stoppingToken
        };

        await Parallel.ForEachAsync(ids, parallelOptions, async (id, cancellationToken) =>
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<DeliverEmailHandler>().HandleAsync(id, cancellationToken);
                Interlocked.Increment(ref processed);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // A failure on one email must not stop the others.
                logger.LogError(exception, "Internal error while processing email {MessageId}", id);
            }
        });

        return processed;
    }
}
