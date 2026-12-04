using CrawlerSystem.Core.DTOs;
using CrawlerSystem.Core.Entities;
using CrawlerSystem.Core.Enums;

namespace CrawlerSystem.Core.Interfaces;

/// <summary>
/// 统一数据访问接口。写操作双写所有已启用库，读操作只读主库。
/// </summary>
public interface IDataStore
{
    // ===== 饰品（读主库）=====
    Task<List<CsPropMstr>> GetActiveItemsAsync();
    /// <summary>饰品清单分页（仅 platform=info 行）</summary>
    Task<PagedResult<CsPropMstr>> QueryItemsAsync(string? keyword, bool? isActive, int page, int pageSize);
    Task<CsPropMstr?> GetItemAsync(string cpId, string platform);
    /// <summary>某饰品各平台最新价行（排除 info 行）</summary>
    Task<List<CsPropMstr>> GetItemPricesAsync(string cpId);

    // ===== 写入（双写）=====
    /// <summary>同步基础信息：批量 upsert 饰品主表（价格字段留空）</summary>
    Task SaveBaseItemsAsync(List<CsPropMstr> items);

    /// <summary>更新某饰品某平台最新价（mstr upsert），并追加一条当日历史（已存在则跳过）</summary>
    Task SavePriceAsync(CsPropMstr latest, CsPropPriceHistory history);

    Task SetItemActiveAsync(string cpId, bool active);
    Task DeleteItemAsync(string cpId);

    // ===== 价格历史（读主库）=====
    Task<List<CsPropPriceHistory>> QueryHistoryAsync(string cpId, string? platform, DateTime? from, DateTime? to);

    // ===== 运行记录 / 日志 =====
    Task<SyncRun> CreateRunAsync(SyncRunType runType);
    Task<SyncRun?> GetRunAsync(long runId);
    Task UpdateRunAsync(SyncRun run);
    Task AddLogAsync(long runId, string level, string message);
    Task<PagedResult<SyncRun>> QueryRunsAsync(int page, int pageSize);
    Task<List<SyncLog>> QueryLogsAsync(long runId);
}
