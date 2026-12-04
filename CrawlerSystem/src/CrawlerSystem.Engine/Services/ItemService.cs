using CrawlerSystem.Core.Constants;
using CrawlerSystem.Core.DTOs;
using CrawlerSystem.Core.Entities;
using CrawlerSystem.Core.Interfaces;

namespace CrawlerSystem.Engine.Services;

/// <summary>饰品基础信息服务：同步 SteamDT /base 全量饰品、清单管理</summary>
public class ItemService : IItemService
{
    private readonly IDataStore _store;
    private readonly ISteamDtClient _steamDt;

    public ItemService(IDataStore store, ISteamDtClient steamDt)
    {
        _store = store;
        _steamDt = steamDt;
    }

    public async Task<int> SyncBaseAsync(long runId, CancellationToken ct)
    {
        var baseList = await _steamDt.GetBaseAsync(ct);
        var items = baseList
            .Where(b => !string.IsNullOrWhiteSpace(b.MarketHashName))
            .Select(b => new CsPropMstr
            {
                CpId = b.MarketHashName!,
                CpName = b.Name,
                CpPlatform = CrawlerConstants.PlatformInfo,
                CpIsActive = false,
                Revision = 0,
                CreatedTime = DateTime.Now,
            })
            .ToList();

        await _store.AddLogAsync(runId, "Info", $"从 SteamDT 获取到 {items.Count} 个饰品基础信息");
        await _store.SaveBaseItemsAsync(items);
        await _store.AddLogAsync(runId, "Info", "基础信息落库完成（已存在行仅更新名称，不覆盖价格与启用标记）");
        return items.Count;
    }

    public Task<PagedResult<CsPropMstr>> QueryItemsAsync(string? keyword, bool? isActive, int page, int pageSize)
        => _store.QueryItemsAsync(keyword, isActive, page, pageSize);

    public Task AddItemAsync(string marketHashName, string? name)
        => _store.SaveBaseItemsAsync(new List<CsPropMstr>
        {
            new()
            {
                CpId = marketHashName,
                CpName = name ?? marketHashName,
                CpPlatform = CrawlerConstants.PlatformInfo,
                CpIsActive = false,
                Revision = 0,
                CreatedTime = DateTime.Now,
            },
        });

    public Task SetActiveAsync(string cpId, bool active)
        => _store.SetItemActiveAsync(cpId, active);

    public Task DeleteAsync(string cpId)
        => _store.DeleteItemAsync(cpId);
}
