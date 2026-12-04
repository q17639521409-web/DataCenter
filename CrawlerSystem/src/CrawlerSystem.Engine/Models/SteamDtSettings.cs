namespace CrawlerSystem.Engine.Models;

/// <summary>SteamDT 开放平台配置</summary>
public class SteamDtSettings
{
    /// <summary>服务地址</summary>
    public string BaseUrl { get; set; } = "https://open.steamdt.com";

    /// <summary>个人中心-API管理 申请的 API_KEY</summary>
    public string ApiKey { get; set; } = string.Empty;

    /// <summary>两次请求最小间隔（毫秒），限流 60 次/分钟 → 1100ms 留余量</summary>
    public int RequestDelayMs { get; set; } = 1100;
}
