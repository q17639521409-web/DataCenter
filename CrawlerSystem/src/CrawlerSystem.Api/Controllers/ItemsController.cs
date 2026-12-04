using CrawlerSystem.Core.DTOs;
using CrawlerSystem.Core.Entities;
using CrawlerSystem.Core.Enums;
using CrawlerSystem.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace CrawlerSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ItemsController : ControllerBase
{
    private readonly IDataStore _store;
    private readonly IItemService _itemService;
    private readonly ISyncQueue _queue;

    public ItemsController(IDataStore store, IItemService itemService, ISyncQueue queue)
    {
        _store = store;
        _itemService = itemService;
        _queue = queue;
    }

    /// <summary>饰品清单分页（仅 info 行，含启用状态）</summary>
    [HttpGet]
    public Task<PagedResult<CsPropMstr>> Get(
        [FromQuery] string? keyword,
        [FromQuery] bool? isActive,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
        => _itemService.QueryItemsAsync(keyword, isActive, page, pageSize);

    /// <summary>从 SteamDT 同步全部饰品基础信息（每天限 1 次，异步执行）</summary>
    [HttpPost("sync-base")]
    public async Task<IActionResult> SyncBase()
    {
        var run = await _store.CreateRunAsync(SyncRunType.Base);
        _queue.Enqueue(new SyncJob(SyncRunType.Base, run.Id, null, new CancellationTokenSource()));
        return Accepted(new { runId = run.Id });
    }

    /// <summary>手动新增一个饰品（marketHashName）</summary>
    [HttpPost]
    public async Task<IActionResult> Add([FromBody] AddItemRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.MarketHashName))
            return BadRequest("marketHashName 不能为空");
        await _itemService.AddItemAsync(request.MarketHashName.Trim(), request.Name);
        return Ok();
    }

    /// <summary>启用/停用某饰品的每日价格采集</summary>
    [HttpPut("{cpId}/active")]
    public async Task<IActionResult> SetActive(string cpId, [FromQuery] bool active)
    {
        await _itemService.SetActiveAsync(Uri.UnescapeDataString(cpId), active);
        return Ok();
    }

    /// <summary>删除饰品（含价格历史）</summary>
    [HttpDelete("{cpId}")]
    public async Task<IActionResult> Delete(string cpId)
    {
        await _itemService.DeleteAsync(Uri.UnescapeDataString(cpId));
        return Ok();
    }

    /// <summary>查看某饰品各平台最新价</summary>
    [HttpGet("{cpId}/prices")]
    public Task<List<CsPropMstr>> GetPrices(string cpId)
        => _store.GetItemPricesAsync(Uri.UnescapeDataString(cpId));
}
