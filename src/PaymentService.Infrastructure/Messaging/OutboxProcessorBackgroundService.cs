using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PaymentService.Application.Abstractions;
using PaymentService.Infrastructure.Persistence;

namespace PaymentService.Infrastructure.Messaging;

public class OutboxProcessorBackgroundService : BackgroundService
{
    private static readonly TimeSpan PollingInterval = TimeSpan.FromSeconds(5);
    private const int BatchSize = 50;
    private const int MaxRetryCount = 5;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<OutboxProcessorBackgroundService> _logger;

    public OutboxProcessorBackgroundService(        
        IServiceScopeFactory scopeFactory, 
        ILogger<OutboxProcessorBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessBatchAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "خطای غیرمنتظره در پردازش Outbox");
            }

            try
            {
                await Task.Delay(PollingInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    private async Task ProcessBatchAsync(CancellationToken stoppingToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<PaymentDbContext>();
        var publisher = scope.ServiceProvider.GetRequiredService<IMessagePublisher>();

        await using var tx = await dbContext.Database.BeginTransactionAsync(stoppingToken);

        var pendingMessages = await dbContext.OutboxMessage
            .FromSqlRaw(@"
            SELECT TOP (@p0) *
            FROM OutboxMessage WITH (UPDLOCK, READPAST, ROWLOCK)
            WHERE PublishedAt IS NULL AND RetryCount < @p1
            ORDER BY CreatedAt", BatchSize, MaxRetryCount)
            .ToListAsync(stoppingToken);

        foreach (var message in pendingMessages)
        {
            if (stoppingToken.IsCancellationRequested)
                break;   // بقیه batch برای دفعه بعد؛ آنچه منتشر شده ذخیره می‌شود

            try
            {
                await publisher.PublishAsync(message.EventType, message.PayloadJson, stoppingToken);
                message.MarkPublished();
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;   // شکست حساب نمی‌شود
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "انتشار پیام {MessageId} از نوع {EventType} ناموفق بود (تلاش {Attempt})",
                    message.OutboxMessageId, message.EventType, message.RetryCount + 1);

                message.MarkFailedAttempt(ex.Message);

                if (message.RetryCount >= MaxRetryCount)
                    _logger.LogCritical(
                        "پیام {MessageId} به سقف تلاش رسید و دیگر ارسال نمی‌شود", message.OutboxMessageId);
            }
        }

        if (pendingMessages.Count > 0)
        {
            await dbContext.SaveChangesAsync(CancellationToken.None);
            await tx.CommitAsync(CancellationToken.None);
        }
    }
}