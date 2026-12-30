using DalaMock.Core.Configuration;
using DalaMock.Core.Mocks.DalamudServices;
using DalaMock.Core.Plugin;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json;

namespace BossMod.Tests;

// provides dalamud services to code that needs them, using dalamock; requires the game to be installed
// this intentionally doesn't start the real plugin: it would install modules to appdata and load whatever is there, instead of the ones referenced by tests
public static class MockHost
{
    // everything logged by bossmod
    public static readonly ConcurrentQueue<string> LogMessages = [];

    private static readonly Lazy<bool> _started = new(StartPlugin);

    public static void Start() => _ = _started.Value;

    // plugin state is static, so modules are shared by all tests
    public static void LoadModules(params Assembly[] modules)
    {
        Start();

        // file doesn't exist, so everything has default value; it is never saved
        var config = new ConfigRoot(new(Path.Join(Path.GetTempPath(), $"vbm-test-{Guid.NewGuid()}.json")));
        config.Reload([], [typeof(Service).Assembly, .. modules]);
        Service.Config = config;
        BossModuleRegistry.Reload([], modules);
    }

    public static Replay ParseReplay(string path)
    {
        var progress = 0f;
        var replay = ReplayParserLog.Parse(path, ref progress, default);
        // parser logs errors and returns empty replay
        return replay.Path.Length > 0 ? replay : throw new InvalidDataException(LogMessages.FirstOrDefault(m => m.Contains($"Failed to read {path}", StringComparison.Ordinal)) ?? $"Failed to read {path}");
    }

    private static bool StartPlugin()
    {
        var gamePath = FindGame();
        // dalamock terminates the process if path is wrong
        if (!Directory.Exists(Path.Join(gamePath, "ffxiv")))
            throw new DirectoryNotFoundException($"Game not found at '{gamePath}'");

        var dir = Directory.CreateTempSubdirectory("vbm-test");
        var container = new MockContainer(new() { CreateWindow = false, GamePathString = gamePath, PluginSavePathString = dir.FullName }, askPath: false);
        var loader = container.GetPluginLoader();
        if (!loader.StartPlugin(loader.AddPlugin(typeof(ServicePlugin))).GetAwaiter().GetResult())
            throw new InvalidOperationException("Failed to start mock plugin");
        return true;
    }

    private static string FindGame()
    {
        // same variable is used by dalamock
        if (Environment.GetEnvironmentVariable("EXD_DATA_DIR") is { Length: > 0 } dataDir)
            return dataDir;

        var launcherConfig = Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XIVLauncher", "launcherConfigV3.json");
        using var json = JsonDocument.Parse(File.ReadAllText(launcherConfig));
        return Path.Join(json.RootElement.GetProperty("GamePath").GetString(), "game", "sqpack");
    }

    public sealed class ServicePlugin(IDalamudPluginInterface dalamud, IDataManager data) : IAsyncDalamudPlugin
    {
        public Task LoadAsync(CancellationToken cancellationToken)
        {
            // objects passed here have priority over dalamock's services
            dalamud.Create<Service>(new MockPluginLog(new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(new LogSink()).CreateLogger()));
            Service.IsMock = true;
            Service.PluginInterface = dalamud;
            Service.LuminaGameData = data.GameData;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class LogSink : ILogEventSink
    {
        public void Emit(LogEvent logEvent) => LogMessages.Enqueue(logEvent.RenderMessage());
    }
}
