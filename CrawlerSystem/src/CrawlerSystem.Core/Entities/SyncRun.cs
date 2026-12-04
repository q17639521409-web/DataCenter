using CrawlerSystem.Core.Enums;
using SqlSugar;

namespace CrawlerSystem.Core.Entities;

/// <summary>采集运行记录</summary>
[SugarTable("cs_sync_run")]
public class SyncRun
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true, ColumnDataType = "INTEGER")]
    public long Id { get; set; }

    /// <summary>运行类型：0=基础信息 1=价格</summary>
    [SugarColumn(ColumnName = "run_type")]
    public SyncRunType RunType { get; set; }

    /// <summary>状态：0=排队 1=运行 2=成功 3=失败</summary>
    [SugarColumn(ColumnName = "status")]
    public SyncRunStatus Status { get; set; }

    [SugarColumn(ColumnName = "item_count", IsNullable = true)]
    public int? ItemCount { get; set; }

    [SugarColumn(ColumnName = "started_at", IsNullable = true)]
    public DateTime? StartedAt { get; set; }

    [SugarColumn(ColumnName = "finished_at", IsNullable = true)]
    public DateTime? FinishedAt { get; set; }

    [SugarColumn(ColumnName = "error_msg", Length = 2000, IsNullable = true)]
    public string? ErrorMsg { get; set; }
}

/// <summary>采集运行日志</summary>
[SugarTable("cs_sync_log")]
public class SyncLog
{
    [SugarColumn(ColumnName = "id", IsPrimaryKey = true, IsIdentity = true, ColumnDataType = "INTEGER")]
    public long Id { get; set; }

    [SugarColumn(ColumnName = "run_id")]
    public long RunId { get; set; }

    /// <summary>Info / Warn / Error</summary>
    [SugarColumn(ColumnName = "level", Length = 16)]
    public string Level { get; set; } = "Info";

    [SugarColumn(ColumnName = "message", Length = 2000)]
    public string Message { get; set; } = string.Empty;

    [SugarColumn(ColumnName = "created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
