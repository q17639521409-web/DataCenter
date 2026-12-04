using CrawlerSystem.Core.DTOs;
using CrawlerSystem.Core.Entities;
using CrawlerSystem.Core.Enums;

namespace CrawlerSystem.Core.Interfaces;

/// <summary>待执行的采集任务</summary>
public record SyncJob(SyncRunType RunType, long RunId, string? MarketHashName, CancellationTokenSource Cts);

/// <summary>SteamDT 开放平台客户端</summary>
public interface ISteamDtClient
{
    /// <summary>获取全部饰品基础信息（每日限 1 次）</summary>
    Task<List<BaseInfoVO>> GetBaseAsync(CancellationToken ct = default);

    /// <summary>查询单个饰品全平台价格</summary>
    Task<List<PlatformPriceVO>> GetPriceAsync(string marketHashName, CancellationToken ct = default);
}

/// <summary>饰品基础信息服务</summary>
public interface IItemService
{
    /// <summary>从 SteamDT 拉取并落库全部饰品基础信息</summary>
    Task<int> SyncBaseAsync(long runId, CancellationToken ct);

    Task<PagedResult<CsPropMstr>> QueryItemsAsync(string? keyword, bool? isActive, int page, int pageSize);
    Task AddItemAsync(string marketHashName, string? name);
    Task SetActiveAsync(string cpId, bool active);
    Task DeleteAsync(string cpId);
}

/// <summary>价格采集服务</summary>
public interface IPriceSyncService
{
    /// <summary>采集所有启用饰品的价格</summary>
    Task SyncAllPricesAsync(long runId, CancellationToken ct);

    /// <summary>采集单个饰品价格</summary>
    Task SyncOneAsync(string marketHashName, long runId, CancellationToken ct);
}

/// <summary>采集任务队列（内存 Channel）</summary>
public interface ISyncQueue
{
    void Enqueue(SyncJob job);
    Task<SyncJob> DequeueAsync(CancellationToken ct);
    bool TryCancel(long runId);

    /// <summary>任务处理完成后清理取消令牌</summary>
    void Complete(long runId);
}
