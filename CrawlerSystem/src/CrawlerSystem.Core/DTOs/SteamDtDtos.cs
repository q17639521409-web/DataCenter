namespace CrawlerSystem.Core.DTOs;

/// <summary>SteamDT 开放平台统一响应</summary>
public class SteamDtResponse<T>
{
    public bool Success { get; set; }
    public T? Data { get; set; }
    public int ErrorCode { get; set; }
    public string? ErrorMsg { get; set; }
}

/// <summary>饰品基础信息</summary>
public class BaseInfoVO
{
    public string? Name { get; set; }
    public string? MarketHashName { get; set; }
    public List<PlatformBaseInfoVO>? PlatformList { get; set; }
}

/// <summary>平台基础信息</summary>
public class PlatformBaseInfoVO
{
    public string? Name { get; set; }
    public string? ItemId { get; set; }
}

/// <summary>单平台价格</summary>
public class PlatformPriceVO
{
    public string? Platform { get; set; }
    public string? PlatformItemId { get; set; }
    public decimal? SellPrice { get; set; }
    public int? SellCount { get; set; }
    public decimal? BiddingPrice { get; set; }
    public int? BiddingCount { get; set; }
    public long? UpdateTime { get; set; }
}
