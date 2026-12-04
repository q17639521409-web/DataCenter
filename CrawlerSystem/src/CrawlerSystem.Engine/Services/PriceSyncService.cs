using CrawlerSystem.Core.Constants;
using CrawlerSystem.Core.Entities;
using CrawlerSystem.Core.Interfaces;

namespace CrawlerSystem.Engine.Services;

/// <summary>
/// 价格采集服务：遍历启用饰品 → SteamDT price/single（限流 1.1s/次）
/// → 每平台写 mstr 最新价 + 当日历史快照（幂等）。
/// </summary>
public class PriceSyncService : IPriceSyncService
{
    private readonly IDataStore _store;
    private readonly ISteamDtClient _steamDt;

    public PriceSyncService(IDataStore store, ISteamDtClient steamDt)
    {
        _store = store;
        _steamDt = steamDt;
    }

    public async Task SyncAllPricesAsync(long runId, CancellationToken ct)
    {
        var items = await _store.GetActiveItemsAsync();
        await _store.AddLogAsync(runId, "Info", $"待采集饰品数：{items.Count}");

        var ok = 0;
        var fail = 0;
        foreach (var item in items)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                await SyncOneInternalAsync(item.CpId, runId, ct);
                ok++;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                fail++;
                await _store.AddLogAsync(runId, "Error", $"饰品 {item.CpId} 采集失败：{ex.Message}");
            }
        }

        await _store.AddLogAsync(runId, "Info", $"价格采集完成：成功 {ok}，失败 {fail}");
    }

    public async Task SyncOneAsync(string marketHashName, long runId, CancellationToken ct)
    {
        await SyncOneInternalAsync(marketHashName, runId, ct);
        await _store.AddLogAsync(runId, "Info", $"饰品 {marketHashName} 价格采集完成");
    }

    private async Task SyncOneInternalAsync(string marketHashName, long runId, CancellationToken ct)
    {
        var prices = await _steamDt.GetPriceAsync(marketHashName, ct);
        var now = DateTime.Now;
        var today = now.Date;

        // 名称优先取已有 info 行，避免 mstr 各平台行丢名称
        var info = await _store.GetItemAsync(marketHashName, CrawlerConstants.PlatformInfo);
        var name = info?.CpName ?? marketHashName;

        foreach (var p in prices.Where(p => !string.IsNullOrWhiteSpace(p.Platform)))
        {
            var latest = new CsPropMstr
            {
                CpId = marketHashName,
                CpName = name,
                CpPlatform = p.Platform!,
                CpMinSalePrice = p.SellPrice,
                CpSaleNum = p.SellCount,
                CpMaxWantPrice = p.BiddingPrice,
                CpWantNum = p.BiddingCount,
                CpCollectionTime = now,
                CpIsActive = false,
                Revision = 0,
                CreatedTime = now,
                UpdatedTime = now,
            };

            var history = new CsPropPriceHistory
            {
                CpId = marketHashName,
                CpPlatform = p.Platform!,
                CpMinSalePrice = p.SellPrice,
                CpSaleNum = p.SellCount,
                CpMaxWantPrice = p.BiddingPrice,
                CpWantNum = p.BiddingCount,
                CpCollectionTime = today,
            };

            await _store.SavePriceAsync(latest, history);
        }
    }
}
