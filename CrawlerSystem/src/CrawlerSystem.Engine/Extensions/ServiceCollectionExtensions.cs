using System.Net.Http.Headers;
using CrawlerSystem.Core.Interfaces;
using CrawlerSystem.Engine.Http;
using CrawlerSystem.Engine.Models;
using CrawlerSystem.Engine.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CrawlerSystem.Engine.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCrawlerEngine(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<SteamDtSettings>(configuration.GetSection("SteamDt"));

        services.AddHttpClient<ISteamDtClient, SteamDtClient>((sp, client) =>
        {
            var settings = sp.GetRequiredService<IOptions<SteamDtSettings>>().Value;
            client.BaseAddress = new Uri(settings.BaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(30);
            if (!string.IsNullOrWhiteSpace(settings.ApiKey))
                client.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", settings.ApiKey);
        });

        services.AddTransient<IItemService, ItemService>();
        services.AddTransient<IPriceSyncService, PriceSyncService>();
        return services;
    }
}
