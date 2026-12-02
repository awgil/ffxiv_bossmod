using DalaMock.Host.Mediator;
using Dalamud.Plugin.Services;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.IO;
using System.Net.Http;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace BossMod.Services;

public sealed class UploadService(IPluginLog pluginLog, ILogger<DisposableMediatorSubscriberBase> logger, MediatorService mediatorService) : DisposableMediatorSubscriberBase(logger, mediatorService), IHostedService
{
    private CancellationTokenSource Source = new();
    private readonly Channel<UploadReplay> Queue = Channel.CreateUnbounded<UploadReplay>();
    private readonly HttpClient Client = new();

    public Task StartAsync(CancellationToken cancellationToken)
    {
        Source = new();

        var token = Source.Token;
        Task.Run(async () =>
        {
            while (!token.IsCancellationRequested)
            {
                try
                {
                    await UploadNext().ConfigureAwait(true);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (Exception ex)
                {
                    pluginLog.Warning(ex, "Failure during upload");
                }
            }
        }, token);

        MediatorService.Subscribe(this, (UploadReplay r) =>
        {
            Queue.Writer.TryWrite(r);
        });

        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await Source.CancelAsync().ConfigureAwait(true);
    }

    private async Task UploadNext()
    {
        var token = Source.Token;

        await Queue.Reader.WaitToReadAsync(token).ConfigureAwait(true);

        var (replay, anon) = await Queue.Reader.ReadAsync(token).ConfigureAwait(true);

        // TODO: anonymize replay into temp file
        if (!anon)
            return;

        var bn = Path.GetFileName(replay);
#pragma warning disable CA5394 // fuck off
        var id = Random.Shared.NextInt64();
#pragma warning restore CA5394
        var bb = Path.GetFileName(Path.GetDirectoryName(replay));

        var path = $"{bb}/{id}-{bn}";

        pluginLog.Debug($"Uploading {bn} as {path}");

        using var replayData = File.Open(replay, FileMode.Open, FileAccess.Read);
        var response = await Client.PostAsync(new Uri($"http://logs.amixan.com/{path}"), new StreamContent(replayData), token).ConfigureAwait(true);

        response.EnsureSuccessStatusCode();

        pluginLog.Debug($"Status: {response.StatusCode}");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);

        Source.Dispose();
        Client.Dispose();
    }
}
