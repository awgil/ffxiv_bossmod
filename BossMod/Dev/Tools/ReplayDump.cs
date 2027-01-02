#if DEBUG
using System.Globalization;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace BossMod.Dev.Tools;

// prints replays as JSON lines, either as a summary of everything seen in each encounter or as a filtered list of events
public sealed class ReplayDump
{
    private const string Usage = """
        Usage: BossMod.exe replay-dump <file or directory>... [options]
        Output is one JSON object per line. Each replay starts with a 'replay' line; 'r' in other lines refers to its index.
        Without filters, prints a 'summary' line per encounter: every object, action, status, tether, icon, etc. that was seen.
        With any of the filters marked with *, prints matching events instead.

          --type <list>       * event types: cast, action, status, tether, icon, director, mapeffect, incoming, yell, state, error, marker, position, hp
                                (position and hp are every recorded change, only printed if listed here; combine with --actor)
          --action <list>     * action IDs or names (casts, actions, incoming effects)
          --status <list>     * status IDs or names (statuses, and actions that try to apply or remove them, including resists)
          --effect <list>     * action effect types, e.g. Knockback,FullResistStatus (actions, incoming effects)
          --oid <list>        * hex object IDs of source or target
          --actor <list>      * hex instance IDs of source or target
          --from, --to <sec>  * time range, relative to pull (or to replay start, outside encounters)
          --events            * print all events (this is a lot)
          --encounter <text>    only encounters with this index, or with this text in the module name
          --players             include actions and statuses from players in summary
          --limit <n>           stop after this many events (default 10000, 0 for no limit)
          --jobs <n>            number of replays to process at the same time (default 4)
          --out <file>          write to file instead of stdout
          --verbose             print plugin log to stderr

        Lists are comma-separated. If both --action and --status are used, events that match either are printed; other filters are combined.
        Events have 't' (seconds since pull, or since replay start outside encounters), 'rt' (seconds since replay start) and 'enc' (encounter index).
        Exit code is 1 if any replay can't be read, 2 if arguments are wrong.
        """;

    private static readonly string[] _eventTypes = ["cast", "action", "status", "tether", "icon", "director", "mapeffect", "incoming", "yell", "state", "error", "marker", "position", "hp"];
    private static readonly JsonSerializerOptions _json = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // names have a lot of apostrophes
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    // keeps insertion order and skips missing values
    private sealed class Obj : Dictionary<string, object>
    {
        public Obj With(string key, object? value)
        {
            if (value != null)
                this[key] = value;
            return this;
        }
    }

    private sealed class UsageException(string message) : Exception(message);

    private readonly List<string> _paths = [];
    private readonly HashSet<string> _types = [];
    private readonly HashSet<string> _actions = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _statuses = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<ActionEffectType> _effects = [];
    private readonly HashSet<uint> _oids = [];
    private readonly HashSet<ulong> _actors = [];
    private float _from = float.MinValue;
    private float _to = float.MaxValue;
    private bool _events;
    private string? _encounter;
    private bool _players;
    private int _limit = 10000;
    private int _jobs = 4;
    private string? _out;

    private int _numEvents;
    private bool LimitReached => _limit > 0 && Volatile.Read(ref _numEvents) >= _limit;

    public static int Run(string[] args, Stream output)
    {
        if (args.Length == 0 || args.Any(a => a is "--help" or "-h"))
        {
            Console.Error.WriteLine(Usage);
            return args.Length == 0 ? 2 : 0;
        }

        try
        {
            var dump = new ReplayDump(args);
            var files = dump.FindFiles();
            HeadlessHost.LoadDevModules();
            return dump.Execute(files, output);
        }
        catch (UsageException e)
        {
            Console.Error.WriteLine($"{e.Message}; use --help for the list of options");
            return 2;
        }
    }

    private ReplayDump(string[] args)
    {
        for (var i = 0; i < args.Length; ++i)
        {
            var opt = args[i];
            if (!opt.StartsWith("--", StringComparison.Ordinal))
            {
                _paths.Add(opt);
                continue;
            }

            string value() => ++i < args.Length ? args[i] : throw new UsageException($"{opt} needs a value");
            string[] list() => value().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            float seconds() => float.TryParse(value(), CultureInfo.InvariantCulture, out var v) ? v : throw new UsageException($"{opt} needs a number");
            int count() => int.TryParse(value(), out var v) && v >= 0 ? v : throw new UsageException($"{opt} needs a non-negative number");

            switch (opt)
            {
                case "--type":
                    foreach (var t in list())
                        _types.Add(_eventTypes.Contains(t) ? t : throw new UsageException($"Unknown event type '{t}'"));
                    break;
                case "--action":
                    _actions.UnionWith(list());
                    break;
                case "--status":
                    _statuses.UnionWith(list());
                    break;
                case "--effect":
                    foreach (var e in list())
                        _effects.Add(Enum.TryParse<ActionEffectType>(e, true, out var v) ? v : throw new UsageException($"Unknown effect type '{e}'"));
                    break;
                case "--oid":
                    foreach (var o in list())
                        _oids.Add(uint.TryParse(o.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? o[2..] : o, NumberStyles.HexNumber, null, out var v) ? v : throw new UsageException($"Bad object ID '{o}'"));
                    break;
                case "--actor":
                    foreach (var a in list())
                        _actors.Add(ulong.TryParse(a.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? a[2..] : a, NumberStyles.HexNumber, null, out var v) ? v : throw new UsageException($"Bad instance ID '{a}'"));
                    break;
                case "--from":
                    _from = seconds();
                    break;
                case "--to":
                    _to = seconds();
                    break;
                case "--events":
                    _events = true;
                    break;
                case "--encounter":
                    _encounter = value();
                    break;
                case "--players":
                    _players = true;
                    break;
                case "--limit":
                    _limit = count();
                    break;
                case "--jobs":
                    _jobs = Math.Max(1, count());
                    break;
                case "--out":
                    _out = value();
                    break;
                case "--verbose":
                    HeadlessHost.Verbose = true;
                    break;
                default:
                    throw new UsageException($"Unknown option {opt}");
            }
        }

        _events |= _types.Count > 0 || _actions.Count > 0 || _statuses.Count > 0 || _effects.Count > 0 || _oids.Count > 0 || _actors.Count > 0 || _from != float.MinValue || _to != float.MaxValue;
    }

    private List<string> FindFiles()
    {
        List<string> res = [];
        foreach (var p in _paths)
        {
            if (Directory.Exists(p))
                res.AddRange(Directory.EnumerateFiles(p, "*.log", SearchOption.AllDirectories).Order());
            else if (File.Exists(p))
                res.Add(p);
            else
                throw new UsageException($"'{p}' does not exist");
        }
        return res.Count > 0 ? res : throw new UsageException("No replays found");
    }

    private int Execute(List<string> files, Stream output)
    {
        using var file = _out != null ? File.Create(_out) : null;
        using var writer = new StreamWriter(file ?? output);
        var failed = 0;
        var skipped = 0;
        Parallel.For(0, files.Count, new() { MaxDegreeOfParallelism = _jobs }, i =>
        {
            if (LimitReached)
            {
                Interlocked.Increment(ref skipped);
                return;
            }

            Replay replay;
            try
            {
                replay = HeadlessHost.ParseReplay(files[i]);
                if (replay.Ops.Count == 0)
                    throw new InvalidDataException($"{files[i]} is empty");
            }
            catch (InvalidDataException e)
            {
                Interlocked.Increment(ref failed);
                Console.Error.WriteLine(e.Message);
                return;
            }

            // each replay is written in one go, so that they aren't interleaved
            var lines = new StringWriter();
            new Dumper(this, replay, i, lines).Dump();
            lock (writer)
                writer.Write(lines.ToString());
        });
        writer.Flush();

        if (LimitReached)
            Console.Error.WriteLine($"Output is incomplete: stopped after {_limit} events, {skipped} replays were not read; use --limit to change");
        if (failed > 0)
            Console.Error.WriteLine($"{failed} of {files.Count} replays could not be read");
        return failed > 0 ? 1 : 0;
    }

    private sealed class Dumper(ReplayDump options, Replay replay, int index, TextWriter output)
    {
        private readonly DateTime _start = replay.Ops[0].Timestamp;
        private readonly DateTime _end = replay.Ops[^1].Timestamp;
        private readonly BossModuleRegistry.Info?[] _modules = [.. replay.Encounters.Select(e => BossModuleRegistry.FindByOID(e.OID))];
        private readonly Dictionary<ulong, List<Replay.Participant>> _participants = replay.Participants.GroupBy(p => p.InstanceID).ToDictionary(g => g.Key, g => g.ToList());

        public void Dump()
        {
            // when looking for something in a lot of replays, don't list ones that don't have it
            var headerWritten = false;
            void write(Obj line)
            {
                if (!headerWritten)
                {
                    WriteLine(Header());
                    headerWritten = true;
                }
                WriteLine(line);
            }

            if (options._events)
            {
                foreach (var (_, line) in Events().OrderBy(e => e.Time))
                {
                    if (options._limit > 0 && Interlocked.Increment(ref options._numEvents) > options._limit)
                        return;
                    write(line);
                }
            }
            else
            {
                if (options._encounter == null)
                {
                    WriteLine(Header());
                    headerWritten = true;
                }
                for (var i = 0; i < replay.Encounters.Count; ++i)
                    if (EncounterMatches(i))
                        write(Summary(i));
            }
        }

        private void WriteLine(Obj line) => output.WriteLine(JsonSerializer.Serialize(line, _json));

        private Obj Header() => new Obj()
            .With("type", "replay")
            .With("r", index)
            .With("file", replay.Path)
            .With("version", replay.GameVersion)
            .With("start", _start.ToString("O"))
            .With("duration", Seconds(_end - _start))
            .With("encounters", replay.Encounters.Select((e, i) => new Obj()
                .With("enc", i)
                .With("module", _modules[i]?.ModuleType.FullName)
                .With("oid", e.OID.ToString("X"))
                .With("zone", e.Zone)
                .With("rt", Seconds(e.Time.Start - _start))
                .With("duration", Seconds(e.Time.End - e.Time.Start))
                .With("errors", e.Errors.Count)));

        private bool EncounterMatches(int enc) => options._encounter == null
            || enc >= 0 && (int.TryParse(options._encounter, out var i) ? i == enc : _modules[enc]?.ModuleType.FullName?.Contains(options._encounter, StringComparison.OrdinalIgnoreCase) == true);

        // if there are several at the same time, use the one that was pulled last
        private int EncounterAt(DateTime t) => replay.Encounters.FindLastIndex(e => e.Time.Contains(t));

        private Replay.Participant? Find(ulong instanceID, DateTime t)
        {
            var all = _participants.GetValueOrDefault(instanceID);
            return all?.FirstOrDefault(p => p.EffectiveExistence.Contains(t)) ?? all?[^1];
        }

        private static double Seconds(TimeSpan t) => Math.Round(t.TotalSeconds, 3);
        private static float[] Pos(Vector3 v) => [Round(v.X), Round(v.Y), Round(v.Z)];
        private static float Round(float v) => MathF.Round(v, 3);
        private static string? NonEmpty(string? s) => s?.Length > 0 ? s : null;
        private static string? EnumName(Type? type, uint id) => type != null ? Enum.GetName(type, Enum.ToObject(type, id)) : null;
        private static string? StatusName(uint id) => NonEmpty(Service.LuminaRow<Lumina.Excel.Sheets.Status>(id)?.Name.ToString());

        // note: player names are never printed
        private Obj? ActorInfo(Replay.Participant? p, DateTime t, int enc, bool position = true) => p == null ? null : new Obj()
            .With("id", p.InstanceID.ToString("X"))
            .With("type", p.Type.ToString())
            .With("oid", p.OID != 0 ? p.OID.ToString("X") : null)
            .With("enum", p.OID != 0 ? EnumName(Module(enc)?.ObjectIDType, p.OID) : null)
            .With("name", ActorName(p, t))
            .With("pos", position ? PosRot(p.PosRotAt(t)) : null);

        private static string? ActorName(Replay.Participant p, DateTime t) => p.Type is ActorType.Enemy or ActorType.EventObj or ActorType.Helper ? NonEmpty(p.NameAt(t).name) : null;
        private static float[] PosRot(Vector4 v) => [Round(v.X), Round(v.Y), Round(v.Z), MathF.Round(v.W.Radians().Deg, 1)];

        private BossModuleRegistry.Info? Module(int enc) => enc >= 0 ? _modules[enc] : null;

        private Obj ActionInfo(ActionID action, int enc) => new Obj()
            .With("id", action.ID)
            .With("kind", action.Type != ActionType.Spell ? action.Type.ToString() : null)
            .With("name", NonEmpty(action.Name()))
            .With("enum", action.Type == ActionType.Spell ? EnumName(Module(enc)?.ActionIDType, action.ID) : null);

        private Obj StatusInfo(uint id, int enc) => new Obj()
            .With("id", id)
            .With("name", StatusName(id))
            .With("enum", EnumName(Module(enc)?.StatusIDType, id));

        private static uint? EffectStatus(ActionEffect eff) => eff.Type is ActionEffectType.ApplyStatusEffectTarget or ActionEffectType.ApplyStatusEffectSource or ActionEffectType.RecoveredFromStatusEffect
            or ActionEffectType.LoseStatusEffectTarget or ActionEffectType.LoseStatusEffectSource or ActionEffectType.StatusNoEffect or ActionEffectType.FullResistStatus ? eff.Value : null;

        private static Obj[] EffectsInfo(ActionEffects effects) => [.. effects.Select(eff => new Obj()
            .With("type", eff.Type.ToString())
            .With("value", eff.Type is ActionEffectType.Damage or ActionEffectType.BlockedDamage or ActionEffectType.ParriedDamage or ActionEffectType.Heal ? eff.DamageHealValue : eff.Value)
            .With("params", $"{eff.Param0:X2}{eff.Param1:X2}{eff.Param2:X2}{eff.Param3:X2}{eff.Param4:X2}")
            .With("atSource", eff.AtSource ? true : null)
            .With("fromTarget", eff.FromTarget ? true : null)
            .With("desc", NonEmpty(ActionEffectParser.DescribeFields(eff))))];

        private bool MatchesAction(ActionID action, int enc) => options._actions.Count > 0
            && (options._actions.Contains(action.ID.ToString(CultureInfo.InvariantCulture)) || options._actions.Contains(action.Name()) || EnumName(Module(enc)?.ActionIDType, action.ID) is { } name && options._actions.Contains(name));
        private bool MatchesStatus(uint id, int enc) => options._statuses.Count > 0
            && (options._statuses.Contains(id.ToString(CultureInfo.InvariantCulture)) || options._statuses.Contains(StatusName(id) ?? "") || EnumName(Module(enc)?.StatusIDType, id) is { } name && options._statuses.Contains(name));

        private bool Matches(int enc, ActionID action = default, uint status = 0, IEnumerable<ActionEffect>? effects = null, params IEnumerable<Replay.Participant?> actors)
        {
            if (options._effects.Count > 0 && effects?.Any(e => options._effects.Contains(e.Type)) != true)
                return false;
            if (options._oids.Count > 0 && !actors.Any(a => a != null && options._oids.Contains(a.OID)))
                return false;
            if (options._actors.Count > 0 && !actors.Any(a => a != null && options._actors.Contains(a.InstanceID)))
                return false;
            if (options._actions.Count == 0 && options._statuses.Count == 0)
                return true;
            return action && MatchesAction(action, enc)
                || status != 0 && MatchesStatus(status, enc)
                || options._statuses.Count > 0 && effects?.Any(e => EffectStatus(e) is { } s && MatchesStatus(s, enc)) == true;
        }

        private IEnumerable<(DateTime Time, Obj Line)> Events()
        {
            // cheap checks first, there are a lot of events
            bool wanted(string type) => options._types.Count == 0 || options._types.Contains(type);
            bool inRange(DateTime t, out int enc)
            {
                enc = EncounterAt(t);
                var rel = (t - (enc >= 0 ? replay.Encounters[enc].Time.Start : _start)).TotalSeconds;
                return rel >= options._from && rel <= options._to && EncounterMatches(enc);
            }
            (DateTime, Obj) line(string type, DateTime t, int enc, Action<Obj> fill)
            {
                var res = new Obj()
                    .With("type", type)
                    .With("r", index)
                    .With("enc", enc >= 0 ? enc : null)
                    .With("t", Seconds(t - (enc >= 0 ? replay.Encounters[enc].Time.Start : _start)))
                    .With("rt", Seconds(t - _start));
                fill(res);
                return (t, res);
            }

            if (wanted("cast"))
                foreach (var p in replay.Participants)
                    foreach (var c in p.Casts)
                        if (inRange(c.Time.Start, out var enc) && Matches(enc, action: c.ID, actors: [p, c.Target]))
                            yield return line("cast", c.Time.Start, enc, o => o
                                .With("action", ActionInfo(c.ID, enc))
                                .With("source", ActorInfo(p, c.Time.Start, enc))
                                .With("target", ActorInfo(c.Target, c.Time.Start, enc))
                                .With("location", Pos(c.Location))
                                .With("rotation", MathF.Round(c.Rotation.Deg, 1))
                                .With("castTime", Round(c.ExpectedCastTime))
                                .With("duration", Round(c.Time.Duration))
                                .With("interruptible", c.Interruptible ? true : null));

            if (wanted("action"))
                foreach (var a in replay.Actions)
                    if (inRange(a.Timestamp, out var enc) && Matches(enc, action: a.ID, effects: a.Targets.SelectMany(t => t.Effects), actors: [a.Source, a.MainTarget, .. a.Targets.Select(t => t.Target)]))
                        yield return line("action", a.Timestamp, enc, o => o
                            .With("action", ActionInfo(a.ID, enc))
                            .With("seq", a.GlobalSequence)
                            .With("source", ActorInfo(a.Source, a.Timestamp, enc))
                            .With("mainTarget", a.MainTarget?.InstanceID.ToString("X"))
                            .With("location", Pos(a.TargetPos))
                            .With("rotation", MathF.Round(a.Rotation.Deg, 1))
                            .With("targets", a.Targets.Select(t => new Obj()
                                .With("target", ActorInfo(t.Target, a.Timestamp, enc))
                                .With("confirmedAfter", t.ConfirmationTarget != default ? Seconds(t.ConfirmationTarget - a.Timestamp) : null)
                                .With("effects", EffectsInfo(t.Effects)))));

            if (wanted("status"))
                foreach (var s in replay.Statuses)
                    if (inRange(s.Time.Start, out var enc) && Matches(enc, status: s.ID, actors: [s.Source, s.Target]))
                        yield return line("status", s.Time.Start, enc, o => o
                            .With("status", StatusInfo(s.ID, enc))
                            .With("source", ActorInfo(s.Source, s.Time.Start, enc))
                            .With("target", ActorInfo(s.Target, s.Time.Start, enc))
                            .With("extra", s.StartingExtra.ToString("X"))
                            .With("initialDuration", Round(s.InitialDuration))
                            .With("duration", Round(s.Time.Duration)));

            if (wanted("tether"))
                foreach (var x in replay.Tethers)
                    if (inRange(x.Time.Start, out var enc) && Matches(enc, actors: [x.Source, x.Target]))
                        yield return line("tether", x.Time.Start, enc, o => o
                            .With("id", x.ID)
                            .With("enum", EnumName(Module(enc)?.TetherIDType, x.ID))
                            .With("source", ActorInfo(x.Source, x.Time.Start, enc))
                            .With("target", ActorInfo(x.Target, x.Time.Start, enc))
                            .With("duration", Round(x.Time.Duration)));

            if (wanted("icon"))
                foreach (var x in replay.Icons)
                    if (inRange(x.Timestamp, out var enc) && Matches(enc, actors: [x.Source, x.Target]))
                        yield return line("icon", x.Timestamp, enc, o => o
                            .With("id", x.ID)
                            .With("enum", EnumName(Module(enc)?.IconIDType, x.ID))
                            .With("source", ActorInfo(x.Source, x.Timestamp, enc))
                            .With("target", ActorInfo(x.Target, x.Timestamp, enc)));

            if (wanted("director"))
                foreach (var x in replay.DirectorUpdates)
                    if (inRange(x.Timestamp, out var enc) && Matches(enc))
                        yield return line("director", x.Timestamp, enc, o => o
                            .With("director", x.DirectorID.ToString("X8"))
                            .With("update", x.UpdateID.ToString("X8"))
                            .With("params", new[] { x.Param1, x.Param2, x.Param3, x.Param4 }.Select(p => p.ToString("X"))));

            if (wanted("mapeffect"))
                foreach (var x in replay.MapEffects)
                    if (inRange(x.Timestamp, out var enc) && Matches(enc))
                        yield return line("mapeffect", x.Timestamp, enc, o => o
                            .With("index", x.Index.ToString("X2"))
                            .With("state", x.State.ToString("X8")));

            if (wanted("incoming") || wanted("yell"))
            {
                // an entry is active until its slot is cleared or reused
                Dictionary<(ulong, int), ActorState.OpIncomingEffect> active = [];
                foreach (var op in replay.Ops)
                {
                    if (op is ActorState.OpIncomingEffect add && wanted("incoming"))
                    {
                        if (active.Remove((add.InstanceID, add.Index), out var prev) && incoming(prev, add.Timestamp) is { } l)
                            yield return l;
                        if (add.Value.GlobalSequence != 0)
                            active[(add.InstanceID, add.Index)] = add;
                    }
                    else if (op is ActorState.OpEventNpcYell yell && wanted("yell") && inRange(yell.Timestamp, out var enc) && Matches(enc, actors: [Find(yell.InstanceID, yell.Timestamp)]))
                    {
                        yield return line("yell", yell.Timestamp, enc, o => o
                            .With("id", yell.Message)
                            .With("text", NonEmpty(Service.LuminaRow<Lumina.Excel.Sheets.NpcYell>(yell.Message)?.Text.ToString()))
                            .With("source", ActorInfo(Find(yell.InstanceID, yell.Timestamp), yell.Timestamp, enc)));
                    }
                }
                foreach (var op in active.Values)
                    if (incoming(op, null) is { } l)
                        yield return l;

                (DateTime, Obj)? incoming(ActorState.OpIncomingEffect op, DateTime? cleared)
                {
                    var t = op.Timestamp;
                    if (!inRange(t, out var enc))
                        return null;
                    var source = Find(op.Value.SourceInstanceId, t);
                    var target = Find(op.InstanceID, t);
                    if (!Matches(enc, action: op.Value.Action, effects: op.Value.Effects, actors: [source, target]))
                        return null;
                    return line("incoming", t, enc, o => o
                        .With("action", ActionInfo(op.Value.Action, enc))
                        .With("seq", op.Value.GlobalSequence)
                        .With("slot", op.Index)
                        .With("source", ActorInfo(source, t, enc))
                        .With("target", ActorInfo(target, t, enc))
                        .With("effects", EffectsInfo(op.Value.Effects))
                        .With("clearedAfter", cleared != null ? Seconds(cleared.Value - t) : null));
                }
            }

            for (var i = 0; i < replay.Encounters.Count; ++i)
            {
                var e = replay.Encounters[i];
                if (wanted("state"))
                {
                    var enter = e.Time.Start;
                    foreach (var s in e.States)
                    {
                        // use encounter that owns the state, even if there are others at the same time
                        if (inEncounter(enter, i) && Matches(i))
                        {
                            var duration = Seconds(s.Exit - enter);
                            yield return line("state", enter, i, o => o
                                .With("id", s.ID.ToString("X"))
                                .With("name", NonEmpty(s.Name))
                                .With("comment", NonEmpty(s.Comment))
                                .With("expected", Round(s.ExpectedDuration))
                                .With("duration", duration));
                        }
                        enter = s.Exit;
                    }
                }
                if (wanted("error"))
                    foreach (var x in e.Errors)
                        if (inEncounter(x.Timestamp, i) && Matches(i))
                            yield return line("error", x.Timestamp, i, o => o
                                .With("component", x.CompType?.FullName)
                                .With("message", x.Message));
            }

            if (wanted("marker"))
                foreach (var (t, text) in replay.UserMarkers)
                    if (inRange(t, out var enc) && Matches(enc))
                        yield return line("marker", t, enc, o => o.With("text", text));

            if (options._types.Contains("position"))
                foreach (var p in replay.Participants)
                    foreach (var (t, pos) in p.PosRotHistory)
                        if (inRange(t, out var enc) && Matches(enc, actors: [p]))
                            yield return line("position", t, enc, o => o
                                .With("actor", p.InstanceID.ToString("X"))
                                .With("pos", PosRot(pos)));

            if (options._types.Contains("hp"))
                foreach (var p in replay.Participants)
                    foreach (var (t, hp) in p.HPMPHistory)
                        if (inRange(t, out var enc) && Matches(enc, actors: [p]))
                            yield return line("hp", t, enc, o => o
                                .With("actor", p.InstanceID.ToString("X"))
                                .With("hp", hp.CurHP)
                                .With("maxHP", hp.MaxHP)
                                .With("shield", hp.Shield)
                                .With("mp", hp.CurMP));

            bool inEncounter(DateTime t, int enc)
            {
                var rel = (t - replay.Encounters[enc].Time.Start).TotalSeconds;
                return rel >= options._from && rel <= options._to && EncounterMatches(enc);
            }
        }

        private Obj Summary(int enc)
        {
            var e = replay.Encounters[enc];
            var module = _modules[enc];
            bool relevant(Replay.Participant? p) => options._players || p?.Type is not (ActorType.Player or ActorType.Pet or ActorType.Chocobo);
            string oid(Replay.Participant? p) => p == null ? "none" : p.Type == ActorType.Player ? "player" : EnumName(module?.ObjectIDType, p.OID) ?? p.OID.ToString("X");
            string[] distinct(IEnumerable<string> values) => [.. values.Distinct().Order()];
            double[] times(IEnumerable<DateTime> values) => [.. values.Order().Take(20).Select(t => Seconds(t - e.Time.Start))]; // enough to see when something starts and how often it happens

            var casts = replay.Participants.Where(relevant).SelectMany(p => p.Casts.Where(c => e.Time.Contains(c.Time.Start)).Select(c => (Source: p, Cast: c))).ToLookup(c => c.Cast.ID);
            var actions = replay.EncounterActions(e).Where(a => relevant(a.Source)).ToLookup(a => a.ID);

            string targetKind(Replay.Participant source, Replay.Participant? target) => target == null ? "location" : target == source ? "self" : oid(target);

            return new Obj()
                .With("type", "summary")
                .With("r", index)
                .With("enc", enc)
                .With("module", module?.ModuleType.FullName)
                .With("duration", Seconds(e.Time.End - e.Time.Start))
                .With("party", e.PartyMembers.Select(p => $"{p.cls}{p.level}"))
                .With("objects", e.ParticipantsByOID.Where(kv => kv.Value.Any(p => p.Type != ActorType.Player && relevant(p))).OrderBy(kv => kv.Key).Select(kv => new Obj()
                    .With("oid", kv.Key.ToString("X"))
                    .With("enum", EnumName(module?.ObjectIDType, kv.Key))
                    .With("type", string.Join("/", distinct(kv.Value.Select(p => p.Type.ToString()))))
                    .With("name", kv.Value.SelectMany(p => p.NameHistory.Values).Select(n => NonEmpty(n.name)).FirstOrDefault(n => n != null && kv.Value.All(p => p.Type is ActorType.Enemy or ActorType.EventObj or ActorType.Helper)))
                    .With("count", kv.Value.Count)
                    .With("radius", Radius(kv.Value))
                    .With("spawns", times(kv.Value.SelectMany(p => p.WorldExistence).Select(w => w.Start).Where(t => t > e.Time.Start && t <= e.Time.End)) is { Length: > 0 } spawns ? spawns : null)))
                .With("actions", casts.Select(c => c.Key).Union(actions.Select(a => a.Key)).OrderBy(id => id.Raw).Select(id => ActionInfo(id, enc)
                    .With("sources", distinct(casts[id].Select(c => oid(c.Source)).Concat(actions[id].Select(a => oid(a.Source)))))
                    .With("targets", distinct(casts[id].Select(c => targetKind(c.Source, c.Cast.Target)).Concat(actions[id].Select(a => targetKind(a.Source, a.MainTarget)))))
                    .With("casts", casts[id].Count())
                    .With("events", actions[id].Count())
                    .With("castTimes", casts[id].Any() ? casts[id].Select(c => Round(c.Cast.ExpectedCastTime)).Distinct().Order() : null)
                    .With("interruptible", casts[id].Any(c => c.Cast.Interruptible) ? true : null)
                    .With("maxTargets", actions[id].Any() ? actions[id].Max(a => a.Targets.Count) : null)
                    .With("effects", distinct(actions[id].SelectMany(a => a.Targets).SelectMany(t => t.Effects).Select(eff => EffectStatus(eff) is { } s ? $"{eff.Type} {Utils.StatusString(s)}" : eff.Type.ToString())))
                    .With("times", times(casts[id].Any() ? casts[id].Select(c => c.Cast.Time.Start) : actions[id].Select(a => a.Timestamp)))))
                .With("statuses", replay.EncounterStatuses(e).Where(s => relevant(s.Source)).GroupBy(s => s.ID).OrderBy(g => g.Key).Select(g => StatusInfo(g.Key, enc)
                    .With("sources", distinct(g.Select(s => oid(s.Source))))
                    .With("targets", distinct(g.Select(s => oid(s.Target))))
                    .With("count", g.Count())
                    .With("extra", distinct(g.Select(s => s.StartingExtra.ToString("X"))))
                    .With("durations", g.Select(s => MathF.Round(s.InitialDuration)).Distinct().Order().Take(10))
                    .With("times", times(g.Select(s => s.Time.Start)))))
                .With("tethers", replay.EncounterTethers(e).GroupBy(x => x.ID).OrderBy(g => g.Key).Select(g => new Obj()
                    .With("id", g.Key)
                    .With("enum", EnumName(module?.TetherIDType, g.Key))
                    .With("sources", distinct(g.Select(x => oid(x.Source))))
                    .With("targets", distinct(g.Select(x => oid(x.Target))))
                    .With("count", g.Count())
                    .With("times", times(g.Select(x => x.Time.Start)))))
                .With("icons", replay.EncounterIcons(e).GroupBy(x => x.ID).OrderBy(g => g.Key).Select(g => new Obj()
                    .With("id", g.Key)
                    .With("enum", EnumName(module?.IconIDType, g.Key))
                    .With("sources", distinct(g.Select(x => oid(x.Source))))
                    .With("count", g.Count())
                    .With("times", times(g.Select(x => x.Timestamp)))))
                .With("mapEffects", replay.EncounterMapEffects(e).GroupBy(x => (x.Index, x.State)).OrderBy(g => g.Key).Select(g => new Obj()
                    .With("index", g.Key.Index.ToString("X2"))
                    .With("state", g.Key.State.ToString("X8"))
                    .With("count", g.Count())
                    .With("times", times(g.Select(x => x.Timestamp)))));
        }

        private static float[]? Radius(List<Replay.Participant> list)
        {
            var known = list.Where(p => p.MinRadius <= p.MaxRadius).ToList();
            return known.Count > 0 ? [.. new[] { Round(known.Min(p => p.MinRadius)), Round(known.Max(p => p.MaxRadius)) }.Distinct()] : null;
        }
    }
}
#endif
