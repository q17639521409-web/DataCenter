using CrawlerSystem.Core.DTOs;
using CrawlerSystem.Core.Entities;
using CrawlerSystem.Core.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace CrawlerSystem.Api.Controllers;

[ApiController]
[Route("api/sync-runs")]
public class SyncRunsController : ControllerBase
{
    private readonly IDataStore _store;
    private readonly ISyncQueue _queue;

    public SyncRunsController(IDataStore store, ISyncQueue queue)
    {
        _store = store;
        _queue = queue;
    }

    /// <summary>采集运行记录分页</summary>
    [HttpGet]
    public Task<PagedResult<SyncRun>> Get([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        => _store.QueryRunsAsync(page, pageSize);

    /// <summary>某次运行的日志</summary>
    [HttpGet("{id:long}/logs")]
    public Task<List<SyncLog>> GetLogs(long id)
        => _store.QueryLogsAsync(id);

    /// <summary>取消某次正在运行的采集任务</summary>
    [HttpPost("{id:long}/cancel")]
    public IActionResult Cancel(long id)
    {
        var ok = _queue.TryCancel(id);
        return ok ? Ok(new { cancelled = true }) : NotFound(new { cancelled = false, message = "未找到运行中的任务或任务已结束" });
    }
}
