using BossMod.Dev.Tools;

namespace BossMod.Tests;

[TestClass]
public sealed class ReplayRecorderTest
{
    private static readonly ActorType[] _namedTypes = [ActorType.Player, ActorType.Chocobo, ActorType.Retainer];

    private DirectoryInfo _dir = null!;

    [ClassInitialize]
    public static void ClassInit(TestContext _) => HeadlessHost.LoadModules();

    [TestInitialize]
    public void Init() => _dir = Directory.CreateTempSubdirectory("bossmod-test");

    [TestCleanup]
    public void Cleanup() => _dir.Delete(true);

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void AnonymousReplayHasNoPlayerData(bool anonymous)
    {
        const string name = "Test Player";
        var ws = new WorldState(1, "test");
        string path;
        using (var recorder = new ReplayRecorder(ws, ReplayLogFormat.BinaryUncompressed, false, _dir, "test", anonymous))
        {
            path = recorder.OutputPath;
            ws.Execute(new WorldState.OpFrameStart(new() { Timestamp = new(2026, 1, 1) }, default, default, default));
            foreach (var (i, type) in _namedTypes.Index())
                ws.Execute(new ActorState.OpCreate((ulong)i + 1, 0, i, 0, name, 0, type, Class.WAR, 100, default, 0.5f, new(1, 1, 0, 0, 0), true, true, 0, 0));
            ws.Execute(new NetworkState.OpServerIPC(new(default, 1, 0, 1, default, System.Text.Encoding.UTF8.GetBytes(name))));
        }

        var replay = HeadlessHost.ParseReplay(path);
        var names = replay.Ops.OfType<ActorState.OpCreate>().Select(op => op.Name).ToList();
        Assert.HasCount(_namedTypes.Length, names);
        Assert.IsTrue(names.All(n => n == name != anonymous), string.Join(", ", names));
        Assert.AreEqual(anonymous ? 0 : 1, replay.Ops.OfType<NetworkState.OpServerIPC>().Count());
        Assert.AreEqual(!anonymous, File.ReadAllBytes(path).AsSpan().IndexOf("Test Player"u8) >= 0);
    }
}
