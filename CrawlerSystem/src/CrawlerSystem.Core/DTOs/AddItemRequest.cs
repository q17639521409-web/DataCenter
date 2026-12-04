namespace CrawlerSystem.Core.DTOs;

/// <summary>手动新增饰品请求</summary>
public class AddItemRequest
{
    /// <summary>Steam 市场哈希名，如 "AK-47 | Redline (Field-Tested)"</summary>
    public string MarketHashName { get; set; } = string.Empty;

    /// <summary>显示名称（可选，默认用 MarketHashName）</summary>
    public string? Name { get; set; }
}
