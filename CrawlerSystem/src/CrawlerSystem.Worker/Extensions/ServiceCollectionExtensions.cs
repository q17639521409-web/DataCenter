using CrawlerSystem.Core.Interfaces;
using CrawlerSystem.Worker.Jobs;
using CrawlerSystem.Worker.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CrawlerSystem.Worker.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCrawlerWorker(this IServiceCollection services)
    {
        services.AddSingleton<ISyncQueue, SyncQueue>();
        services.AddHostedService<SyncWorker>();
        return services;
    }
}
