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
    private readonly CancellationTokenSource Source = new();
    private readonly Channel<UploadReplay> Queue = Channel.CreateUnbounded<UploadReplay>();
    private readonly HttpClient Client = new();

    public Task StartAsync(CancellationToken cancellationToken)
    {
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
        {
            pluginLog.Info($"Anonymizing replay in-place is not supported yet, skipping");
            return;
        }

        using var replayData = File.Open(replay, FileMode.Open, FileAccess.Read);

        var req = new HttpRequestMessage(HttpMethod.Put, new Uri($"http://browse.amixan.com/upload"))
        {
            Content = new StreamContent(replayData)
        };

        var response = await Client.SendAsync(req, token).ConfigureAwait(true);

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
