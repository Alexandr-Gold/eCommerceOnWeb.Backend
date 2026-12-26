using eCommerceOnWeb.Backend.Application.Common.Outbox;
using eCommerceOnWeb.Backend.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace eCommerceOnWeb.Backend.Persistence.Outbox;

/// <summary>
/// Фоновая служба очистки обработанных записей outbox старше <see cref="RetentionPeriod"/>.
///
/// ВАЖНО: сообщения в статусе dead-letter (<c>ProcessedOnUtc == null</c>
/// и <c>RetryCount &gt;= OutboxProcessor.MaxRetries</c>) НЕ удаляются автоматически
/// и остаются в таблице для ручного разбора.
/// </summary>
public sealed class OutboxCleanupService : BackgroundService
{
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromHours(1);
    private static readonly TimeSpan RetentionPeriod = TimeSpan.FromDays(7);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxCleanupService> _logger;

    public OutboxCleanupService(
        IServiceScopeFactory scopeFactory,
        ILogger<OutboxCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation(
            "OutboxCleanupService started (interval {IntervalHours}h, retention {RetentionDays}d)",
            CleanupInterval.TotalHours,
            RetentionPeriod.TotalDays);

        using PeriodicTimer timer = new(CleanupInterval);

        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                int deleted = await CleanupAsync(cancellationToken);

                if (deleted > 0)
                {
                    _logger.LogInformation(
                        "OutboxCleanupService: deleted {Count} processed message(s) older than {RetentionDays} days",
                        deleted,
                        RetentionPeriod.TotalDays);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "OutboxCleanupService iteration failed");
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

        _logger.LogInformation("OutboxCleanupService stopped");
    }

    /// <summary>
    /// Выполняет разовую очистку обработанных сообщений старше <see cref="RetentionPeriod"/>.
    /// Публичный метод для детерминированного вызова из интеграционных тестов.
    /// Возвращает количество удалённых строк.
    ///
    /// Удаляет только <c>ProcessedOnUtc != null &amp;&amp; ProcessedOnUtc &lt; cutoff</c>:
    /// - pending (<c>ProcessedOnUtc == null, RetryCount &lt; MaxRetries</c>) — не трогает;
    /// - dead-letter (<c>ProcessedOnUtc == null, RetryCount &gt;= MaxRetries</c>) — не трогает
    ///   (ручной review).
    /// </summary>
    public async Task<int> CleanupAsync(CancellationToken cancellationToken = default)
    {
        DateTime cutoffUtc = DateTime.UtcNow.Subtract(RetentionPeriod);

        await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
        ECommerceDbContext db = scope.ServiceProvider
            .GetRequiredService<ECommerceDbContext>();

        int deletedCount = await db.OutboxMessages
            .Where(m => m.ProcessedOnUtc != null && m.ProcessedOnUtc < cutoffUtc)
            .ExecuteDeleteAsync(cancellationToken);

        if (deletedCount > 0)
        {
            OutboxMetrics.MessagesCleanedUp.Add(deletedCount);
        }

        return deletedCount;
    }
}
