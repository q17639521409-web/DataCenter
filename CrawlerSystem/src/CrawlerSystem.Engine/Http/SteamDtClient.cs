using System.Text.Json;
using CrawlerSystem.Core.DTOs;
using CrawlerSystem.Core.Interfaces;
using CrawlerSystem.Engine.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CrawlerSystem.Engine.Http;

/// <summary>
/// SteamDT 开放平台客户端：统一响应解析、限流（RequestDelayMs）、失败重试（指数退避）。
/// </summary>
public class SteamDtClient : ISteamDtClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly SteamDtSettings _settings;
    private readonly ILogger<SteamDtClient> _logger;

    /// <summary>限流闸门：保证任意两次请求间隔不小于 RequestDelayMs</summary>
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTime _lastRequestAt = DateTime.MinValue;

    public SteamDtClient(HttpClient httpClient, IOptions<SteamDtSettings> options, ILogger<SteamDtClient> logger)
    {
        _httpClient = httpClient;
        _settings = options.Value;
        _logger = logger;
    }

    public Task<List<BaseInfoVO>> GetBaseAsync(CancellationToken ct = default)
        => SendAsync<List<BaseInfoVO>>("open/cs2/v1/base", ct);

    public Task<List<PlatformPriceVO>> GetPriceAsync(string marketHashName, CancellationToken ct = default)
        => SendAsync<List<PlatformPriceVO>>(
            $"open/cs2/v1/price/single?marketHashName={Uri.EscapeDataString(marketHashName)}", ct);

    private async Task<T?> SendAsync<T>(string relativeUrl, CancellationToken ct)
    {
        const int maxRetries = 2;
        Exception? lastError = null;

        for (var attempt = 0; attempt <= maxRetries; attempt++)
        {
            try
            {
                await ThrottleAsync(ct);
                using var resp = await _httpClient.GetAsync(relativeUrl, ct);
                resp.EnsureSuccessStatusCode();

                var body = await resp.Content.ReadAsStringAsync(ct);
                var result = JsonSerializer.Deserialize<SteamDtResponse<T>>(body, JsonOptions);
                if (result is null || !result.Success)
                {
                    var msg = result?.ErrorMsg ?? "未知错误";
                    throw new InvalidOperationException($"SteamDT 接口返回失败：[{result?.ErrorCode}] {msg}");
                }
                return result.Data;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                lastError = ex;
                _logger.LogWarning(ex, "请求 {Url} 第 {Attempt} 次失败", relativeUrl, attempt + 1);
                if (attempt < maxRetries)
                    await Task.Delay(TimeSpan.FromSeconds(1 << attempt), ct); // 1s、2s 指数退避
            }
        }

        throw lastError!;
    }

    /// <summary>限流：控制对 SteamDT 的请求频率，避免超出 60 次/分钟</summary>
    private async Task ThrottleAsync(CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var elapsed = DateTime.UtcNow - _lastRequestAt;
            var minDelay = TimeSpan.FromMilliseconds(_settings.RequestDelayMs);
            if (elapsed < minDelay)
                await Task.Delay(minDelay - elapsed, ct);
            _lastRequestAt = DateTime.UtcNow;
        }
        finally
        {
            _gate.Release();
        }
    }
}
