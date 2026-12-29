using System.Collections.Concurrent;
using System.Reflection;
using System.Runtime.Loader;

namespace BossMod.Tests;

public sealed class TestConfig : ConfigNode
{
    public int Number = 1;
    public float Float = float.NaN;
    public DayOfWeek Enum = DayOfWeek.Sunday;
    public List<string> List = [];
}

[TestClass]
public sealed class ConfigRootTest
{
    // config code logs through dalamud, which isn't available in tests
    public class LogProxy : DispatchProxy
    {
        public static readonly ConcurrentQueue<string> Messages = [];

        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
        {
            foreach (var msg in args?.OfType<string>() ?? [])
                Messages.Enqueue(msg);
            return null;
        }
    }

    private static readonly Assembly[] _self = [typeof(TestConfig).Assembly];

    private DirectoryInfo _dir = null!;

    // note: FileInfo caches Exists, so always use a new one
    private FileInfo ConfigFile => new(Path.Join(_dir.FullName, "config.json"));

    [ClassInitialize]
    public static void ClassInit(TestContext _)
    {
        var log = typeof(Service).GetProperty("PluginLog")!;
        log.SetValue(null, DispatchProxy.Create(log.PropertyType, typeof(LogProxy)));
    }

    [TestInitialize]
    public void Init() => _dir = Directory.CreateTempSubdirectory("bossmod-test");

    [TestCleanup]
    public void Cleanup() => _dir.Delete(true);

    private ConfigRoot Load()
    {
        var root = new ConfigRoot(ConfigFile);
        root.Reload([], _self);
        return root;
    }

    private void AssertNoSaveErrors() => Assert.IsFalse(LogProxy.Messages.Any(m => m.Contains(_dir.FullName, StringComparison.Ordinal)), "Config failed to save");

    [TestMethod]
    public void MissingFileGivesDefaults()
    {
        using var root = Load();
        Assert.AreEqual(1, root.Get<TestConfig>().Number);
    }

    [TestMethod]
    public void CorruptFileGivesDefaults()
    {
        File.WriteAllText(ConfigFile.FullName, "{ nope");
        using var root = Load();
        Assert.AreEqual(1, root.Get<TestConfig>().Number);
    }

    [TestMethod]
    public void SaveRoundTrip()
    {
        using (var root = Load())
        {
            var cfg = root.Get<TestConfig>();
            cfg.Number = 5;
            cfg.Enum = DayOfWeek.Friday;
            cfg.List.Add("x");
            root.SaveToFile(ConfigFile);
            AssertNoSaveErrors();
        }

        using var root2 = Load();
        var cfg2 = root2.Get<TestConfig>();
        Assert.AreEqual(5, cfg2.Number);
        Assert.IsTrue(float.IsNaN(cfg2.Float));
        Assert.AreEqual(DayOfWeek.Friday, cfg2.Enum);
        Assert.AreEqual("x", string.Join(",", cfg2.List));
    }

    [TestMethod]
    public void UnsavedChangeSurvivesReload()
    {
        using var root = Load();
        var before = root.Get<TestConfig>();
        before.Number = 5;
        root.Reload(_self, _self);

        var after = root.Get<TestConfig>();
        Assert.AreNotSame(before, after);
        Assert.AreEqual(5, after.Number);
    }

    [TestMethod]
    public void ChangeAfterSaveSurvivesReload()
    {
        using var root = Load();
        root.Get<TestConfig>().Number = 5;
        root.SaveToFile(ConfigFile);
        AssertNoSaveErrors();
        root.Get<TestConfig>().Number = 6;
        root.Reload(_self, _self);
        Assert.AreEqual(6, root.Get<TestConfig>().Number);
    }

    [TestMethod]
    public void ReloadWithoutAccessKeepsValue()
    {
        using var root = Load();
        root.Get<TestConfig>().Number = 5;
        for (var i = 0; i < 3; i++)
            root.Reload(_self, _self);
        Assert.AreEqual(5, root.Get<TestConfig>().Number);
    }

    [TestMethod]
    public void SaveWhileUnloadedKeepsValue()
    {
        using (var root = Load())
        {
            root.Get<TestConfig>().Number = 5;
            root.Reload(_self, []);
            root.SaveToFile(ConfigFile);
        }

        // type is never registered here
        using (var root = new ConfigRoot(ConfigFile))
            root.SaveToFile(ConfigFile);

        AssertNoSaveErrors();
        using var last = Load();
        Assert.AreEqual(5, last.Get<TestConfig>().Number);
    }

    [TestMethod]
    public void ModifiedIsForwardedOnlyFromLoadedNode()
    {
        using var root = Load();
        var count = 0;
        using var _ = root.Modified.Subscribe(() => ++count);

        var before = root.Get<TestConfig>();
        before.Modified.Fire();
        Assert.AreEqual(1, count);

        root.Reload(_self, _self);
        before.Modified.Fire();
        Assert.AreEqual(1, count);
        root.Get<TestConfig>().Modified.Fire();
        Assert.AreEqual(2, count);
    }

    // same as actual hot reload: old and new config types have the same name, but come from different assemblies
    [TestMethod]
    public void ChangeSurvivesAssemblyReplacement()
    {
        static Type loadCopy()
        {
            using var stream = new MemoryStream(File.ReadAllBytes(typeof(TestConfig).Assembly.Location));
            return new AssemblyLoadContext(null, true).LoadFromStream(stream).GetType(typeof(TestConfig).FullName!, true)!;
        }

        var (t1, t2) = (loadCopy(), loadCopy());
        Assert.AreNotSame(t1, t2);

        using var root = new ConfigRoot(ConfigFile);
        root.Reload([], [t1.Assembly]);
        t1.GetField(nameof(TestConfig.Number))!.SetValue(root.Get<ConfigNode>(t1), 5);
        root.Reload([t1.Assembly], [t2.Assembly]);

        var after = root.Get<ConfigNode>(t2);
        Assert.AreSame(t2, after.GetType());
        Assert.AreEqual(5, t2.GetField(nameof(TestConfig.Number))!.GetValue(after));
    }

    [TestMethod]
    public void ConcurrentSaveAndReload()
    {
        using var root = Load();
        root.Get<TestConfig>().Number = 5;

        using var done = new CancellationTokenSource();
        Task loop(Action action) => Task.Run(() =>
        {
            while (!done.IsCancellationRequested)
                action();
        });

        Task[] others = [
            loop(() => root.Reload(_self, _self)),
            loop(() => _ = root.Nodes.Count())
        ];

        try
        {
            Parallel.For(0, 200, new() { MaxDegreeOfParallelism = 2 }, _ => root.SaveToFile(ConfigFile));
        }
        finally
        {
            done.Cancel();
        }
        Task.WaitAll(others);

        AssertNoSaveErrors();
        Assert.AreEqual(5, root.Get<TestConfig>().Number);
        using var root2 = Load();
        Assert.AreEqual(5, root2.Get<TestConfig>().Number);
    }
}
