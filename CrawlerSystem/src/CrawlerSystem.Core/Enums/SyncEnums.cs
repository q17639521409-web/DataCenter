namespace CrawlerSystem.Core.Enums;

/// <summary>采集运行类型</summary>
public enum SyncRunType
{
    /// <summary>同步饰品基础信息</summary>
    Base = 0,

    /// <summary>同步价格</summary>
    Price = 1,
}

/// <summary>采集运行状态</summary>
public enum SyncRunStatus
{
    Queued = 0,
    Running = 1,
    Success = 2,
    Failed = 3,
}
