using eCommerceOnWeb.Backend.Application.Common.Outbox;
using eCommerceOnWeb.Backend.Domain.Common;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace eCommerceOnWeb.Backend.Persistence.Outbox;

/// <summary>
/// Фоновый процессор transactional outbox: раз в <see cref="Interval"/>
/// читает необработанные <see cref="OutboxMessage"/> (FOR UPDATE SKIP LOCKED),
/// десериализует в <see cref="DomainEvent"/> и публикует через MediatR
/// (<see cref="IPublisher.Publish(object, CancellationToken)"/>).
///
/// At-least-once: при падении handler'а — retry (RetryCount++); после
/// MaxRetries — dead-letter (retry_count &gt;= MaxRetries — не выбирается).
/// </summary>
public sealed class OutboxProcessor : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    /// <summary>Максимум попыток обработки сообщения.</summary>
    public const int MaxRetries = 5;

    /// <summary>Размер батча за итерацию.</summary>
    private const int BatchSize = 20;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxProcessor> _logger;

    public OutboxProcessor(
        IServiceScopeFactory scopeFactory,
        ILogger<OutboxProcessor> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "OutboxProcessor started (interval {IntervalSec}s, batch {BatchSize}, max retries {MaxRetries})",
            Interval.TotalSeconds, BatchSize, MaxRetries);

        using PeriodicTimer timer = new(Interval);

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                int processed = await ProcessBatchAsync(cancellationToken);

                if (processed > 0)
                    _logger.LogDebug(
                        "OutboxProcessor: {Count} message(s) processed", processed);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "OutboxProcessor iteration failed");
            }

            try
            {
                await timer.WaitForNextTickAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }

        _logger.LogInformation("OutboxProcessor stopped");
    }

    /// <summary>
    /// Обрабатывает один батч необработанных outbox-сообщений.
    /// <c>public</c> — для интеграционных тестов (<see cref="BackgroundService.ExecuteAsync"/>
    /// не стартует в <c>ServiceProvider</c> без <c>IHost</c>).
    /// Возвращает размер взятого батча (0, если нечего обрабатывать).
    /// </summary>
    public async Task<int> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();

        ECommerceDbContext db =
            scope.ServiceProvider.GetRequiredService<ECommerceDbContext>();
        IPublisher publisher =
            scope.ServiceProvider.GetRequiredService<IPublisher>();

        // Явная транзакция: без неё PostgreSQL снимает строкную блокировку
        // FOR UPDATE SKIP LOCKED сразу после SELECT — до того, как мы обновим
        // ProcessedOnUtc/RetryCount.
        await using IDbContextTransaction transaction =
            await db.Database.BeginTransactionAsync(cancellationToken);

        // FromSqlInterpolated + ToListAsync — без композиции (EF Core не оборачивает
        // в subquery; FOR UPDATE SKIP LOCKED валиден в Postgres только в верхнем уровне).
        List<OutboxMessage> batch = await db.OutboxMessages
            .FromSqlInterpolated($"""
                SELECT * FROM outbox_messages
                WHERE processed_on_utc IS NULL
                  AND retry_count < {MaxRetries}
                ORDER BY occurred_on_utc
                LIMIT {BatchSize}
                FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(cancellationToken);

        if (batch.Count == 0)
        {
            await transaction.CommitAsync(cancellationToken);
            return 0;
        }

        foreach (OutboxMessage message in batch)
        {
            try
            {
                DomainEvent domainEvent = message.ToDomainEvent();
                await publisher.Publish(domainEvent, cancellationToken);

                message.MarkProcessed(DateTime.UtcNow);

                OutboxMetrics.MessagesHandled.Add(1,
                    new KeyValuePair<string, object?>("result", "processed"));
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                // Shutdown — не помечаем как failed; транзакция откатится на dispose
                // (CommitAsync не вызван) — все Processed/Failed за батч пропадут.
                throw;
            }
            catch (Exception ex)
            {
                message.MarkFailed(ex.Message);

                bool isDeadLetter = message.RetryCount >= MaxRetries;
                string resultTag = isDeadLetter ? "dead_lettered" : "failed";

                OutboxMetrics.MessagesHandled.Add(1,
                    new KeyValuePair<string, object?>("result", resultTag));

                _logger.LogError(ex,
                    "Outbox message {MessageId} (type {Type}) failed — attempt {Attempt}/{Max}{DeadLetterNote}",
                    message.Id,
                    message.Type,
                    message.RetryCount,
                    MaxRetries,
                    isDeadLetter ? " [MOVED TO DEAD-LETTER]" : string.Empty);
            }
        }

        // Один SaveChangesAsync на батч: Update для MarkProcessed/MarkFailed.
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return batch.Count;
    }
}
