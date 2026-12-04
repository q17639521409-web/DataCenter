using System.Collections.Concurrent;
using System.Threading.Channels;
using CrawlerSystem.Core.Interfaces;

namespace CrawlerSystem.Worker.Services;

/// <summary>内存采集任务队列 + 取消令牌登记表</summary>
public class SyncQueue : ISyncQueue
{
    private readonly Channel<SyncJob> _channel = Channel.CreateUnbounded<SyncJob>();
    private readonly ConcurrentDictionary<long, CancellationTokenSource> _ctsMap = new();

    public void Enqueue(SyncJob job)
    {
        _ctsMap[job.RunId] = job.Cts;
        _channel.Writer.TryWrite(job);
    }

    public async Task<SyncJob> DequeueAsync(CancellationToken ct)
        => await _channel.Reader.ReadAsync(ct);

    public bool TryCancel(long runId)
    {
        if (_ctsMap.TryRemove(runId, out var cts))
        {
            cts.Cancel();
            cts.Dispose();
            return true;
        }
        return false;
    }

    public void Complete(long runId)
    {
        if (_ctsMap.TryRemove(runId, out var cts))
            cts.Dispose();
    }
}
