using CrawlerSystem.Core.DTOs;
using CrawlerSystem.Core.Entities;
using CrawlerSystem.Core.Constants;
using CrawlerSystem.Core.Enums;
using CrawlerSystem.Core.Interfaces;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SqlSugar;

namespace CrawlerSystem.Infrastructure.Data;

/// <summary>
/// 基于 SqlSugar 的双库实现：写操作双写所有已启用库，读操作只读主库。
/// </summary>
public class SqlSugarDataStore : IDataStore
{
    private readonly DatabaseSettings _settings;
    private readonly ILogger<SqlSugarDataStore> _logger;
    private readonly Dictionary<string, SqlSugarClient> _dbs = new();
    private readonly SqlSugarClient _primary;

    public SqlSugarDataStore(IOptions<DatabaseSettings> options, ILogger<SqlSugarDataStore> logger)
    {
        _settings = options.Value;
        _logger = logger;

        foreach (var conn in _settings.Connections.Where(c => c.Enabled))
        {
            var dbType = MapDbType(conn.DbType);
            var client = new SqlSugarClient(new ConnectionConfig
            {
                DbType = dbType,
                ConnectionString = conn.ConnectionString,
                IsAutoCloseConnection = true,
                ConfigId = conn.Key,
            });
            _dbs[conn.Key] = client;
        }

        if (!_dbs.TryGetValue(_settings.Primary, out var primary))
            primary = _dbs.Values.FirstOrDefault();
        _primary = primary ?? throw new InvalidOperationException("没有可用的数据库连接，请检查 Database 配置");

        // 启动时自动建表
        InitializeTables();
    }

    private static DbType MapDbType(string type) => type.ToLowerInvariant() switch
    {
        "postgresql" or "pgsql" or "postgres" => DbType.PostgreSQL,
        "sqlite" => DbType.Sqlite,
        _ => DbType.Sqlite,
    };

    /// <summary>对每个已启用库执行 CodeFirst 建表</summary>
    public void InitializeTables()
    {
        var types = new[]
        {
            typeof(CsPropMstr),
            typeof(CsPropPriceHistory),
            typeof(SyncRun),
            typeof(SyncLog),
        };
        foreach (var (key, db) in _dbs)
        {
            try
            {
                db.CodeFirst.InitTables(types);
                _logger.LogInformation("数据库 {Key} 表结构初始化完成", key);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "数据库 {Key} 表结构初始化失败", key);
            }
        }
    }

    /// <summary>对所有已启用库执行写入，单库失败不影响其他库</summary>
    private async Task ExecuteWriteAsync(Func<SqlSugarClient, Task> action)
    {
        foreach (var (key, db) in _dbs)
        {
            try
            {
                await action(db);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "写入数据库 {Key} 失败", key);
            }
        }
    }

    // ===== 饰品读（主库）=====

    public Task<List<CsPropMstr>> GetActiveItemsAsync()
        => _primary.Queryable<CsPropMstr>().Where(x => x.CpIsActive && x.CpPlatform == CrawlerConstants.PlatformInfo).ToListAsync();

    public async Task<PagedResult<CsPropMstr>> QueryItemsAsync(string? keyword, bool? isActive, int page, int pageSize)
    {
        var query = _primary.Queryable<CsPropMstr>().Where(x => x.CpPlatform == CrawlerConstants.PlatformInfo);
        if (!string.IsNullOrWhiteSpace(keyword))
            query = query.Where(x => x.CpName.Contains(keyword) || x.CpId.Contains(keyword));
        if (isActive.HasValue)
            query = query.Where(x => x.CpIsActive == isActive.Value);

        RefAsync<int> total = 0;
        var items = await query.OrderBy(x => x.CpName)
            .ToPageListAsync(page, pageSize, total);
        return new PagedResult<CsPropMstr> { Items = items, Total = total, Page = page, PageSize = pageSize };
    }

    public Task<CsPropMstr?> GetItemAsync(string cpId, string platform)
        => _primary.Queryable<CsPropMstr>().FirstAsync(x => x.CpId == cpId && x.CpPlatform == platform);

    public Task<List<CsPropMstr>> GetItemPricesAsync(string cpId)
        => _primary.Queryable<CsPropMstr>()
            .Where(x => x.CpId == cpId && x.CpPlatform != CrawlerConstants.PlatformInfo)
            .OrderBy(x => x.CpPlatform)
            .ToListAsync();

    // ===== 写入（双写）=====

    public Task SaveBaseItemsAsync(List<CsPropMstr> items)
        => ExecuteWriteAsync(async db =>
        {
            // 查已存在的 info 行 cp_id，只插入新增的，避免覆盖用户已启用标记与价格
            var existing = await db.Queryable<CsPropMstr>()
                .Where(x => x.CpPlatform == CrawlerConstants.PlatformInfo)
                .Select(x => x.CpId)
                .ToListAsync();
            var set = new HashSet<string>(existing);
            var toInsert = items.Where(i => !set.Contains(i.CpId)).ToList();
            if (toInsert.Count > 0)
                await db.Insertable(toInsert).ExecuteCommandAsync();
        });

    public Task SavePriceAsync(CsPropMstr latest, CsPropPriceHistory history)
        => ExecuteWriteAsync(async db =>
        {
            await db.Storageable(latest).ExecuteCommandAsync();
            var exists = await db.Queryable<CsPropPriceHistory>()
                .AnyAsync(h => h.CpId == history.CpId
                            && h.CpPlatform == history.CpPlatform
                            && h.CpCollectionTime == history.CpCollectionTime);
            if (!exists)
                await db.Insertable(history).ExecuteCommandAsync();
        });

    public Task SetItemActiveAsync(string cpId, bool active)
        => ExecuteWriteAsync(async db =>
        {
            await db.Updateable<CsPropMstr>()
                .SetColumns(x => x.CpIsActive == active)
                .SetColumns(x => x.UpdatedTime == DateTime.Now)
                .Where(x => x.CpId == cpId)
                .ExecuteCommandAsync();
        });

    public Task DeleteItemAsync(string cpId)
        => ExecuteWriteAsync(async db =>
        {
            await db.Deleteable<CsPropMstr>().Where(x => x.CpId == cpId).ExecuteCommandAsync();
            await db.Deleteable<CsPropPriceHistory>().Where(x => x.CpId == cpId).ExecuteCommandAsync();
        });

    // ===== 历史读（主库）=====

    public Task<List<CsPropPriceHistory>> QueryHistoryAsync(string cpId, string? platform, DateTime? from, DateTime? to)
    {
        var query = _primary.Queryable<CsPropPriceHistory>().Where(x => x.CpId == cpId);
        if (!string.IsNullOrWhiteSpace(platform))
            query = query.Where(x => x.CpPlatform == platform);
        if (from.HasValue)
            query = query.Where(x => x.CpCollectionTime >= from.Value);
        if (to.HasValue)
            query = query.Where(x => x.CpCollectionTime <= to.Value);
        return query.OrderBy(x => x.CpCollectionTime).ToListAsync();
    }

    // ===== 运行记录 / 日志 =====

    public async Task<SyncRun> CreateRunAsync(SyncRunType runType)
    {
        var run = new SyncRun { RunType = runType, Status = SyncRunStatus.Queued, StartedAt = DateTime.Now };
        run.Id = await _primary.Insertable(run).ExecuteReturnBigIdentityAsync();
        return run;
    }

    public Task<SyncRun?> GetRunAsync(long runId)
        => _primary.Queryable<SyncRun>().FirstAsync(x => x.Id == runId);

    public Task UpdateRunAsync(SyncRun run) => _primary.Updateable(run).ExecuteCommandAsync();

    public Task AddLogAsync(long runId, string level, string message)
        => _primary.Insertable(new SyncLog { RunId = runId, Level = level, Message = message, CreatedAt = DateTime.Now })
            .ExecuteCommandAsync();

    public async Task<PagedResult<SyncRun>> QueryRunsAsync(int page, int pageSize)
    {
        RefAsync<int> total = 0;
        var items = await _primary.Queryable<SyncRun>().OrderBy(x => x.Id, OrderByType.Desc)
            .ToPageListAsync(page, pageSize, total);
        return new PagedResult<SyncRun> { Items = items, Total = total, Page = page, PageSize = pageSize };
    }

    public Task<List<SyncLog>> QueryLogsAsync(long runId)
        => _primary.Queryable<SyncLog>().Where(x => x.RunId == runId).OrderBy(x => x.Id).ToListAsync();
}
