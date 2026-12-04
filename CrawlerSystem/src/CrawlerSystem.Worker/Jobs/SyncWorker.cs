using CrawlerSystem.Core.Enums;
using CrawlerSystem.Core.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CrawlerSystem.Worker.Jobs;

/// <summary>
/// 后台采集执行器：从队列取任务 → 串行执行（单并发，控制对 SteamDT 的压力）
/// → 更新运行状态与日志。任一任务失败不影响后续任务。
/// </summary>
public class SyncWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ISyncQueue _queue;
    private readonly ILogger<SyncWorker> _logger;

    public SyncWorker(IServiceScopeFactory scopeFactory, ISyncQueue queue, ILogger<SyncWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _queue = queue;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("采集后台服务已启动");
        while (!stoppingToken.IsCancellationRequested)
        {
            SyncJob job;
            try
            {
                job = await _queue.DequeueAsync(stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }

            using var scope = _scopeFactory.CreateScope();
            var store = scope.ServiceProvider.GetRequiredService<IDataStore>();
            var run = await store.GetRunAsync(job.RunId);

            try
            {
                job.Cts.Token.ThrowIfCancellationRequested();

                if (run != null)
                {
                    run.Status = SyncRunStatus.Running;
                    run.StartedAt = DateTime.Now;
                    await store.UpdateRunAsync(run);
                }

                switch (job.RunType)
                {
                    case SyncRunType.Base:
                    {
                        var itemService = scope.ServiceProvider.GetRequiredService<IItemService>();
                        var count = await itemService.SyncBaseAsync(job.RunId, job.Cts.Token);
                        if (run != null) run.ItemCount = count;
                        break;
                    }
                    case SyncRunType.Price:
                    {
                        var priceService = scope.ServiceProvider.GetRequiredService<IPriceSyncService>();
                        if (string.IsNullOrWhiteSpace(job.MarketHashName))
                            await priceService.SyncAllPricesAsync(job.RunId, job.Cts.Token);
                        else
                            await priceService.SyncOneAsync(job.MarketHashName, job.RunId, job.Cts.Token);
                        break;
                    }
                }

                if (run != null) run.Status = SyncRunStatus.Success;
            }
            catch (OperationCanceledException)
            {
                _logger.LogWarning("任务 {RunId} 已被取消", job.RunId);
                await store.AddLogAsync(job.RunId, "Warn", "任务已取消");
                if (run != null)
                {
                    run.Status = SyncRunStatus.Failed;
                    run.ErrorMsg = "已手动取消";
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "任务 {RunId} 执行失败", job.RunId);
                await store.AddLogAsync(job.RunId, "Error", $"执行失败：{ex.Message}");
                if (run != null)
                {
                    run.Status = SyncRunStatus.Failed;
                    run.ErrorMsg = ex.Message.Length > 1900 ? ex.Message[..1900] : ex.Message;
                }
            }
            finally
            {
                if (run != null)
                {
                    run.FinishedAt = DateTime.Now;
                    await store.UpdateRunAsync(run);
                }
                _queue.Complete(job.RunId);
            }
        }
        _logger.LogInformation("采集后台服务已停止");
    }
}
