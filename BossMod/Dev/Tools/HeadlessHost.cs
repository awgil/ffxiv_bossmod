#if DEBUG
using DalaMock.Core.Configuration;
using DalaMock.Core.Mocks.DalamudServices;
using DalaMock.Core.Plugin;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace BossMod.Dev.Tools;

// minimal environment for command-line tools and tests: game data and boss modules, but no window
// this intentionally doesn't start the real plugin: it would install modules to appdata, and use whatever config is there
// requires the game to be installed
public static class HeadlessHost
{
    public static bool Verbose;

    // everything logged by bossmod; can be called from any thread
    public static event Action<string>? Logged;

    // same, but only errors, and with exception details
    public static event Action<string>? ErrorLogged;

    private static readonly Lazy<bool> _started = new(StartPlugin);

    // provides dalamud services, can be called multiple times
    public static void Start() => _ = _started.Value;

    // plugin state is static, so modules are shared by everything in the process
    public static void LoadModules(params IEnumerable<Assembly> modules)
    {
        Start();

        // file doesn't exist, so everything has default value; it is never saved
        List<Assembly> all = [typeof(Service).Assembly, .. modules];
        var config = new ConfigRoot(new(Path.Join(Path.GetTempPath(), $"vbm-headless-{Guid.NewGuid()}.json")));
        config.Reload([], all);
        Service.Config = config;
        BossModuleRegistry.Reload([], all);
    }

    // load whatever was built last, debug builds of module packs are copied here
    public static void LoadDevModules()
    {
        Start();

        var dir = new DirectoryInfo(Path.Join(Plugin.GetStorageDir(), "modules-dev"));
        // load from memory, so that running a tool doesn't block builds
        List<Assembly> modules = dir.Exists ? [.. dir.EnumerateFiles("*.dll").Select(f => AssemblyLoadContext.Default.LoadFromStream(new MemoryStream(File.ReadAllBytes(f.FullName))))] : [];
        if (modules.Count == 0)
            Console.Error.WriteLine($"No modules found in {dir.FullName}, encounters will be missing");
        LoadModules(modules);
    }

    public static Replay ParseReplay(string path)
    {
        var progress = 0f;
        var replay = ReplayParserLog.Parse(path, ref progress, default);
        // parser logs the reason and returns empty replay
        return replay.Path.Length > 0 ? replay : throw new InvalidDataException($"Failed to read {path}, see log for details");
    }

    private static bool StartPlugin()
    {
        var gamePath = FindGame();

        var dir = Directory.CreateTempSubdirectory("vbm-headless");
        try
        {
            var container = new MockContainer(new() { CreateWindow = false, GamePathString = gamePath, PluginSavePathString = dir.FullName }, askPath: false);
            var loader = container.GetPluginLoader();
            if (!loader.StartPlugin(loader.AddPlugin(typeof(ServicePlugin))).GetAwaiter().GetResult())
                throw new InvalidOperationException("Failed to start mock plugin");
        }
        finally
        {
            try
            {
                dir.Delete(true);
            }
            catch (IOException) { } // something is still in use, it's in temp anyway
        }
        return true;
    }

    // returns sqpack directory
    public static string FindGame()
    {
        var path = FindGamePath();
        // dalamock terminates the process if path is wrong
        return Directory.Exists(Path.Join(path, "ffxiv")) ? path : throw new DirectoryNotFoundException($"Game not found at '{path}', set EXD_DATA_DIR to sqpack directory");
    }

    private static string FindGamePath()
    {
        // same variable is used by dalamock
        if (Environment.GetEnvironmentVariable("EXD_DATA_DIR") is { Length: > 0 } dataDir)
            return dataDir;

        var launcherConfig = Path.Join(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XIVLauncher", "launcherConfigV3.json");
        using var json = JsonDocument.Parse(File.ReadAllText(launcherConfig));
        return Path.Join(json.RootElement.GetProperty("GamePath").GetString(), "game", "sqpack");
    }

    public sealed class ServicePlugin(IDalamudPluginInterface dalamud, IDataManager data, IUnlockState unlocks) : IAsyncDalamudPlugin
    {
        public Task LoadAsync(CancellationToken cancellationToken)
        {
            // objects passed here have priority over dalamock's services
            dalamud.Create<Service>(new MockPluginLog(new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(new LogSink()).CreateLogger()));
            Service.IsMock = true;
            Service.PluginInterface = dalamud;
            Service.LuminaGameData = data.GameData;
            Service.LuminaGameData.Options.RsvResolver = Service.LuminaRSV.TryGetValue;
            MockUnlocks.UnlockAll(unlocks, data.GameData);
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class LogSink : ILogEventSink
    {
        public void Emit(LogEvent logEvent)
        {
            var msg = logEvent.RenderMessage();
            Logged?.Invoke(msg);
            if (logEvent.Level >= LogEventLevel.Error)
                ErrorLogged?.Invoke(logEvent.Exception != null ? $"{msg}: {logEvent.Exception}" : msg);
            // parse failures are only logged as debug messages
            if (Verbose || logEvent.Level >= LogEventLevel.Error || msg.StartsWith("Failed to read", StringComparison.Ordinal))
                Console.Error.WriteLine(msg);
        }
    }
}
#endif
