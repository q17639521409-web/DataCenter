using CrawlerSystem.Core.Entities;
using CrawlerSystem.Core.Enums;
using CrawlerSystem.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace CrawlerSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PricesController : ControllerBase
{
    private readonly IDataStore _store;
    private readonly ISyncQueue _queue;

    public PricesController(IDataStore store, ISyncQueue queue)
    {
        _store = store;
        _queue = queue;
    }

    /// <summary>某饰品的价格历史（支持平台/时间过滤）</summary>
    [HttpGet]
    public Task<List<CsPropPriceHistory>> GetHistory(
        [FromQuery(Name = "cpId")] string rawCpId,
        [FromQuery] string? platform,
        [FromQuery] DateTime? from,
        [FromQuery] DateTime? to)
    => _store.QueryHistoryAsync(Uri.UnescapeDataString(rawCpId), platform, from, to);

    /// <summary>触发全部启用饰品的价格采集（异步执行）</summary>
    [HttpPost("sync")]
    public async Task<IActionResult> SyncAll()
    {
        var run = await _store.CreateRunAsync(SyncRunType.Price);
        _queue.Enqueue(new SyncJob(SyncRunType.Price, run.Id, null, new CancellationTokenSource()));
        return Accepted(new { runId = run.Id });
    }

    /// <summary>采集单个饰品价格（异步执行）</summary>
    [HttpPost("sync/{cpId}")]
    public async Task<IActionResult> SyncOne(string cpId)
    {
        var marketHashName = Uri.UnescapeDataString(cpId);
        var run = await _store.CreateRunAsync(SyncRunType.Price);
        _queue.Enqueue(new SyncJob(SyncRunType.Price, run.Id, marketHashName, new CancellationTokenSource()));
        return Accepted(new { runId = run.Id, marketHashName });
    }
}
