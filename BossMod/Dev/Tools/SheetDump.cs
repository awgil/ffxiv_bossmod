#if DEBUG
using Lumina;
using Lumina.Data;
using Lumina.Excel;
using Lumina.Excel.Exceptions;
using Lumina.Text.ReadOnly;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace BossMod.Dev.Tools;

// prints rows of game data sheets as JSON lines
// doesn't use anything from bossmod, so it opens game data directly instead of starting headless host, which is much faster
public sealed partial class SheetDump : IDisposable
{
    private const string Usage = """
        Usage: BossMod.exe sheet-dump <sheet> [options]
               BossMod.exe sheet-dump --list [text]
        Prints one JSON object per row. 'row' is row ID, or 'row.subrow' for sheets that have subrows.

          --list [text]         list sheets, optionally only ones with this text in the name
          --schema              list fields of the sheet instead of rows
          --id <list>           only these row IDs, e.g. 1,5,100-200
          --where <condition>   only rows that match, e.g. "LevelItem>=700"; can be repeated, all have to match
          --fields <list>       print only these fields, e.g. Name,ItemAction.Data[1]
          --all                 print empty fields too; by default, zeroes, false, empty text and links to row 0 are skipped (unless --fields is used)
          --raw                 use column indices instead of field names; this is automatic for sheets that don't have a definition
          --lang <code>         en (default), ja, de, fr
          --limit <n>           stop after this many rows (default 1000, 0 for no limit)
          --out <file>          write to file instead of stdout

        Fields are case-insensitive, and can go through links and arrays:
          ClassJobCategory.Name         field of the linked row
          Params[0].Max                 array element
          Params.Max                    list with this field from every element
          ItemAction.Data[1]@ItemFood   use a plain number as a link to row in this sheet

        Conditions are <field><operator><value>:
          =, !=                         equal to any of (or none of) comma-separated values; links are compared by row ID or name
          >, >=, <, <=                  compare numbers
          ~                             contains text, ignoring case; for links, checks the name
        If field is a list, it's enough for one element to match (for !=, none should be equal).
        Quote conditions, since shells treat < and > as redirection.

        Exit code is 1 if data can't be read, 2 if arguments are wrong.
        """;

    private static readonly JsonSerializerOptions _json = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // names have a lot of apostrophes
        NumberHandling = System.Text.Json.Serialization.JsonNumberHandling.AllowNamedFloatingPointLiterals,
    };

    private sealed class UsageException(string message) : Exception(message);

    // link to another row; type is null if sheet is not known
    private readonly record struct Link(uint Row, Sheet? Target);

    private sealed record class Step(string? Field, int? Index, Sheet? Target);
    private sealed record class Condition(List<Step> Path, string Op, string Value, string[] Values);

    [GeneratedRegex(@"^(?<name>\w+)?(\[(?<index>\d+)\])?(@(?<sheet>[\w/]+))?$")]
    private static partial Regex StepRegex();
    [GeneratedRegex(@"^(?<path>[^!=<>~]+)(?<op>!=|>=|<=|=|>|<|~)(?<value>.*)$", RegexOptions.Singleline)]
    private static partial Regex ConditionRegex();

    private string? _sheetName;
    private bool _list;
    private bool _schema;
    private bool _all;
    private bool _raw;
    private int _limit = 1000;
    private string? _out;
    private Language _language = Language.English;
    private readonly List<(uint First, uint Last)> _ids = [];
    private readonly List<string> _fields = [];
    private readonly List<string> _where = [];

    private GameData _data = null!; // opened after arguments are checked
    private readonly Dictionary<(string Name, bool Raw), Sheet> _sheets = [];
    private readonly Dictionary<Type, Sheet> _sheetsByType = []; // finding sheet by name is too slow to do for every link

    public static int Run(string[] args, Stream output)
    {
        if (args.Length == 0 || args.Any(a => a is "--help" or "-h"))
        {
            Console.Error.WriteLine(Usage);
            return args.Length == 0 ? 2 : 0;
        }

        try
        {
            using var dump = new SheetDump(args);
            dump.Execute(output);
            return 0;
        }
        catch (UsageException e)
        {
            Console.Error.WriteLine($"{e.Message}; use --help for the list of options");
            return 2;
        }
        catch (IOException e)
        {
            Console.Error.WriteLine(e.Message);
            return 1;
        }
    }

    private SheetDump(string[] args)
    {
        for (var i = 0; i < args.Length; ++i)
        {
            var opt = args[i];
            if (!opt.StartsWith("--", StringComparison.Ordinal))
            {
                _sheetName = _sheetName == null ? opt : throw new UsageException($"Only one sheet can be printed, got both '{_sheetName}' and '{opt}'");
                continue;
            }

            string value() => ++i < args.Length ? args[i] : throw new UsageException($"{opt} needs a value");
            string[] list() => value().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            switch (opt)
            {
                case "--list":
                    _list = true;
                    break;
                case "--schema":
                    _schema = true;
                    break;
                case "--id":
                    foreach (var range in list())
                    {
                        var parts = range.Split('-');
                        if (parts.Length > 2 || !uint.TryParse(parts[0], out var first) || !uint.TryParse(parts[^1], out var last) || last < first)
                            throw new UsageException($"'{range}' is not a row ID or a range");
                        _ids.Add((first, last));
                    }
                    break;
                case "--where":
                    _where.Add(value());
                    break;
                case "--fields":
                    _fields.AddRange(list());
                    break;
                case "--all":
                    _all = true;
                    break;
                case "--raw":
                    _raw = true;
                    break;
                case "--lang":
                    var code = value();
                    _language = code switch
                    {
                        "en" => Language.English,
                        "ja" => Language.Japanese,
                        "de" => Language.German,
                        "fr" => Language.French,
                        _ => throw new UsageException($"Unknown language '{code}'")
                    };
                    break;
                case "--limit":
                    _limit = int.TryParse(value(), out var limit) && limit >= 0 ? limit : throw new UsageException($"{opt} needs a non-negative number");
                    break;
                case "--out":
                    _out = value();
                    break;
                default:
                    throw new UsageException($"Unknown option {opt}");
            }
        }

        if (_sheetName == null && !_list)
            throw new UsageException("Sheet name is required");
    }

    public void Dispose() => _data?.Dispose();

    private void Execute(Stream output)
    {
        _data = new(HeadlessHost.FindGame(), new LuminaOptions() { DefaultExcelLanguage = _language });

        if (_list)
        {
            using var listWriter = OpenOutput(output);
            foreach (var name in _data.Excel.SheetNames.Where(n => _sheetName == null || n.Contains(_sheetName, StringComparison.OrdinalIgnoreCase)).Order(StringComparer.OrdinalIgnoreCase))
                listWriter.WriteLine(name);
            return;
        }

        // check all arguments before creating output file
        var sheet = GetSheet(_sheetName!, _raw);
        var fields = _fields.Select(f => (Name: f, Path: ParsePath(sheet, f))).ToList();
        var conditions = _where.Select(w => ParseCondition(sheet, w)).ToList();

        using var writer = OpenOutput(output);
        if (_schema)
        {
            foreach (var line in sheet.Schema())
                WriteLine(writer, line);
            return;
        }

        var count = 0;
        foreach (var (id, subrow, row) in sheet.Rows())
        {
            if (_ids.Count > 0 && !_ids.Any(r => id >= r.First && id <= r.Last) || !conditions.All(c => Matches(row, c)))
                continue;

            if (_limit > 0 && count == _limit)
            {
                Console.Error.WriteLine($"Output is incomplete: stopped after {_limit} rows; use --limit to change");
                return;
            }
            ++count;

            Dictionary<string, object?> line = new() { ["row"] = subrow != null ? $"{id}.{subrow}" : id };
            if (fields.Count > 0)
            {
                foreach (var (name, path) in fields)
                    line[name] = ToJson(Evaluate(row, path, 0));
            }
            else
            {
                foreach (var (name, value) in GetFields(row))
                    if (_all || !IsEmpty(value))
                        line[name] = ToJson(value);
            }
            WriteLine(writer, line);
        }

        if (count == 0)
            Console.Error.WriteLine("No rows found");
    }

    private StreamWriter OpenOutput(Stream output) => new(_out != null ? File.Create(_out) : output);

    private static void WriteLine(StreamWriter writer, Dictionary<string, object?> line) => writer.WriteLine(JsonSerializer.Serialize(line, _json));

    #region sheets

    // sheets are generic, this hides row type
    private abstract class Sheet(string name, Type? rowType)
    {
        public readonly string Name = name;
        public readonly Type? RowType = rowType; // null if raw

        public abstract IEnumerable<(uint Row, ushort? Subrow, object Data)> Rows();
        public abstract object? Find(uint row); // list, if sheet has subrows
        public abstract int NumColumns { get; }
        public abstract string ColumnType(int index);

        public IEnumerable<Dictionary<string, object?>> Schema()
        {
            if (RowType == null)
                return Enumerable.Range(0, NumColumns).Select(i => new Dictionary<string, object?>() { ["field"] = i.ToString(CultureInfo.InvariantCulture), ["type"] = ColumnType(i) });
            return DescribeFields(RowType, Rows().Select(r => r.Data).FirstOrDefault(), "");
        }

        // array size is not part of the type, so an example is needed
        private static IEnumerable<Dictionary<string, object?>> DescribeFields(Type type, object? example, string prefix)
        {
            foreach (var p in Properties(type).Values)
            {
                var field = prefix + p.Name;
                var value = example != null ? p.GetValue(example) : null;
                var valueType = p.PropertyType;
                if (ElementType(valueType) is { } element)
                {
                    field += $"[{(value as ICollection)?.Count ?? (value as IEnumerable)?.Cast<object>().Count()}]";
                    value = (value as IEnumerable)?.Cast<object>().FirstOrDefault();
                    valueType = element;
                }

                if (IsStruct(valueType))
                {
                    foreach (var line in DescribeFields(valueType, value, field + "."))
                        yield return line;
                    continue;
                }

                Dictionary<string, object?> res = new() { ["field"] = field, ["type"] = IsLink(valueType) ? "link" : valueType == typeof(ReadOnlySeString) ? "string" : valueType.Name };
                if (IsLink(valueType))
                    res["sheet"] = valueType.IsGenericType ? SheetName(valueType.GenericTypeArguments[0]) : "depends on row";
                yield return res;
            }
        }
    }

    private sealed class RowSheet<T>(string name, Type? rowType, ExcelSheet<T> sheet) : Sheet(name, rowType) where T : struct, IExcelRow<T>
    {
        public override IEnumerable<(uint, ushort?, object)> Rows() => sheet.Select(r => (r.RowId, (ushort?)null, (object)r));
        public override object? Find(uint row) => sheet.GetRowOrDefault(row);
        public override int NumColumns => sheet.Columns.Count;
        public override string ColumnType(int index) => sheet.Columns[index].Type.ToString();
    }

    private sealed class SubrowSheet<T>(string name, Type? rowType, SubrowExcelSheet<T> sheet) : Sheet(name, rowType) where T : struct, IExcelSubrow<T>
    {
        public override IEnumerable<(uint, ushort?, object)> Rows() => sheet.SelectMany(r => r.Select(s => (s.RowId, (ushort?)s.SubrowId, (object)s)));
        public override object? Find(uint row) => sheet.HasRow(row) ? sheet[row] : null;
        public override int NumColumns => sheet.Columns.Count;
        public override string ColumnType(int index) => sheet.Columns[index].Type.ToString();
    }

    private static readonly Dictionary<string, Type> _rowTypes = typeof(Lumina.Excel.Sheets.Item).Assembly.GetExportedTypes()
        .Where(t => t.Namespace == typeof(Lumina.Excel.Sheets.Item).Namespace && t.GetCustomAttribute<SheetAttribute>()?.Name != null)
        .GroupBy(SheetName, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

    private static string SheetName(Type rowType) => rowType.GetCustomAttribute<SheetAttribute>()?.Name ?? rowType.Name;

    private Sheet GetSheet(Type rowType)
    {
        if (!_sheetsByType.TryGetValue(rowType, out var sheet))
            _sheetsByType[rowType] = sheet = GetSheet(SheetName(rowType));
        return sheet;
    }

    private Sheet GetSheet(string name, bool raw = false)
    {
        name = _data.Excel.SheetNames.FirstOrDefault(n => n.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new UsageException($"There is no sheet named '{name}', use --list to find it");
        if (_sheets.TryGetValue((name, raw), out var sheet))
            return sheet;

        if (!raw && _rowTypes.TryGetValue(name, out var type))
        {
            try
            {
                var isSubrow = type.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IExcelSubrow<>));
                sheet = (Sheet)Activator.CreateInstance((isSubrow ? typeof(SubrowSheet<>) : typeof(RowSheet<>)).MakeGenericType(type), name, type, _data.Excel.GetBaseSheet(type, null, name))!;
            }
            catch (MismatchedColumnHashException)
            {
                Console.Error.WriteLine($"Definition of {name} doesn't match game version, using column indices");
            }
        }

        sheet ??= _data.Excel.GetRawSheet(name) is RawSubrowExcelSheet
            ? new SubrowSheet<RawSubrow>(name, null, _data.Excel.GetSubrowSheet<RawSubrow>(null, name))
            : new RowSheet<RawRow>(name, null, _data.Excel.GetSheet<RawRow>(null, name));
        return _sheets[(name, raw)] = sheet;
    }

    #endregion

    #region values

    private static readonly Dictionary<Type, Dictionary<string, PropertyInfo>> _properties = [];

    private static Dictionary<string, PropertyInfo> Properties(Type type)
    {
        if (!_properties.TryGetValue(type, out var res))
            _properties[type] = res = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(p => p.GetIndexParameters().Length == 0 && p.Name is not ("ExcelPage" or "RowOffset" or "RowId" or "SubrowId"))
                .ToDictionary(p => p.Name, StringComparer.OrdinalIgnoreCase);
        return res;
    }

    private static bool IsLink(Type t) => t == typeof(RowRef) || t.IsGenericType && (t.GetGenericTypeDefinition() == typeof(RowRef<>) || t.GetGenericTypeDefinition() == typeof(SubrowRef<>));
    private static Type? ElementType(Type t) => t.IsGenericType && t.GetGenericTypeDefinition() == typeof(Collection<>) ? t.GenericTypeArguments[0] : null;
    private static bool IsStruct(Type t) => t.IsValueType && !t.IsPrimitive && !t.IsEnum && !IsLink(t) && t != typeof(ReadOnlySeString);

    // converts everything to one of: null, number, bool, string, link, list, or something with fields
    private object? Normalize(object? value)
    {
        if (value is ReadOnlySeString s)
            return s.ExtractText();
        if (value is string or null)
            return value;
        if (value is IEnumerable e)
            return e.Cast<object?>().Select(Normalize).ToList();
        var type = value.GetType();
        if (!IsLink(type))
            return value;
        var target = (Type?)type.GetProperty(nameof(RowRef.RowType))!.GetValue(value);
        return new Link((uint)type.GetProperty(nameof(RowRef.RowId))!.GetValue(value)!, target != null ? GetSheet(target) : null);
    }

    private IEnumerable<(string Name, object? Value)> GetFields(object row) => row switch
    {
        RawRow r => Enumerable.Range(0, r.Columns.Count).Select(i => (i.ToString(CultureInfo.InvariantCulture), Normalize(r.ReadColumn(i)))),
        RawSubrow r => Enumerable.Range(0, r.Columns.Count).Select(i => (i.ToString(CultureInfo.InvariantCulture), Normalize(r.ReadColumn(i)))),
        _ => Properties(row.GetType()).Values.Select(p => (p.Name, Normalize(p.GetValue(row))))
    };

    private object? GetField(object row, string name)
    {
        switch (row)
        {
            case RawRow r:
                return int.TryParse(name, out var i) && i < r.Columns.Count ? Normalize(r.ReadColumn(i)) : null;
            case RawSubrow r:
                return int.TryParse(name, out var j) && j < r.Columns.Count ? Normalize(r.ReadColumn(j)) : null;
            default:
                return Properties(row.GetType()).TryGetValue(name, out var p) ? Normalize(p.GetValue(row)) : null;
        }
    }

    private static bool IsNumber(object? value) => value is byte or sbyte or short or ushort or int or uint or long or ulong or float or double;

    private static bool IsEmpty(object? value) => value switch
    {
        null or false or "" or Link { Row: 0 } => true,
        List<object?> l => l.All(IsEmpty),
        _ => IsNumber(value) && Convert.ToDouble(value, CultureInfo.InvariantCulture) == 0
    };

    private object? Resolve(Link link) => Normalize(link.Target?.Find(link.Row));

    // some sheets don't have a name, and some have several
    private string? LinkName(Link link) => Resolve(link) is { } row and not List<object?> && link.Target?.RowType != null
        ? new[] { "Name", "Singular", "Text" }.Select(f => GetField(row, f)).OfType<string>().FirstOrDefault(s => s.Length > 0)
        : null;

    private object? ToJson(object? value)
    {
        switch (value)
        {
            case null or string or bool:
                return value;
            case List<object?> l:
                return l.Select(ToJson).ToList();
            case Link link:
                Dictionary<string, object?> res = new() { ["row"] = link.Row };
                if (link.Target != null)
                    res["sheet"] = link.Target.Name;
                if (LinkName(link) is { } name)
                    res["name"] = name;
                return res;
            default:
                return IsNumber(value) ? value : value.GetType().Namespace == typeof(RowRef).Namespace || IsStruct(value.GetType()) ? GetFields(value).ToDictionary(f => f.Name, f => ToJson(f.Value)) : value.ToString();
        }
    }

    #endregion

    #region paths and conditions

    private List<Step> ParsePath(Sheet sheet, string path)
    {
        List<Step> res = [];
        var type = sheet.RowType; // null if not known, in this case fields can't be checked
        var raw = sheet.RowType == null ? sheet : null;
        foreach (var part in path.Split('.'))
        {
            var match = StepRegex().Match(part.Trim());
            var name = match.Groups["name"].Value;
            if (!match.Success || name.Length == 0)
                throw new UsageException($"Can't parse field '{path}'");

            // go through links automatically
            if (type != null && IsLink(type) && !name.Equals("RowId", StringComparison.OrdinalIgnoreCase))
            {
                var target = type.IsGenericType ? GetSheet(type.GenericTypeArguments[0]) : null;
                type = target?.RowType;
                raw = target is { RowType: null } ? target : null;
            }

            if (raw != null)
            {
                if (!name.Equals("RowId", StringComparison.OrdinalIgnoreCase) && (!int.TryParse(name, out var column) || column >= raw.NumColumns))
                    throw new UsageException($"{raw.Name} has no column '{name}', use index from 0 to {raw.NumColumns - 1}");
                type = null;
            }
            else if (type != null)
            {
                if (name.Equals("RowId", StringComparison.OrdinalIgnoreCase))
                    type = typeof(uint);
                else if (Properties(type).TryGetValue(name, out var p))
                    type = p.PropertyType;
                else
                    throw new UsageException($"{type.Name} has no field '{name}', use --schema to list them");
            }
            raw = null;

            int? index = match.Groups["index"].Success ? int.Parse(match.Groups["index"].Value, CultureInfo.InvariantCulture) : null;
            if (type != null && index != null && ElementType(type) == null)
                throw new UsageException($"'{name}' in '{path}' is not an array");
            // fields of array elements can be used without index
            if (type != null)
                type = ElementType(type) ?? type;

            Sheet? link = null;
            if (match.Groups["sheet"].Success)
            {
                link = GetSheet(match.Groups["sheet"].Value);
                type = link.RowType;
                raw = type == null ? link : null;
            }
            res.Add(new(name, index, link));
        }
        return res;
    }

    private object? Evaluate(object? value, List<Step> path, int index)
    {
        if (value == null || index == path.Count)
            return value;

        // apply to each element
        if (value is List<object?> list)
            return list.Select(v => Evaluate(v, path, index)).ToList();

        var step = path[index];
        object? next;
        if (step.Field!.Equals("RowId", StringComparison.OrdinalIgnoreCase))
        {
            next = value is Link l ? l.Row : value.GetType().GetProperty("RowId")?.GetValue(value);
        }
        else if (value is Link link)
        {
            return Evaluate(Resolve(link), path, index);
        }
        else
        {
            next = GetField(value, step.Field);
        }

        if (step.Index is { } i)
            next = next is List<object?> elements && i < elements.Count ? elements[i] : null;
        if (step.Target != null)
            next = ToLink(next, step.Target);
        return Evaluate(next, path, index + 1);
    }

    private static object? ToLink(object? value, Sheet target) => value switch
    {
        List<object?> l => l.Select(v => ToLink(v, target)).ToList(),
        Link l => new Link(l.Row, target),
        _ => IsNumber(value) && Convert.ToDouble(value, CultureInfo.InvariantCulture) is >= 0 and <= uint.MaxValue ? new Link(Convert.ToUInt32(value, CultureInfo.InvariantCulture), target) : null
    };

    private Condition ParseCondition(Sheet sheet, string text)
    {
        var match = ConditionRegex().Match(text);
        if (!match.Success)
            throw new UsageException($"Can't parse condition '{text}'");
        var op = match.Groups["op"].Value;
        var value = match.Groups["value"].Value.Trim();
        if (op is ">" or ">=" or "<" or "<=" && ParseNumber(value) == null)
            throw new UsageException($"'{value}' in condition '{text}' is not a number");
        return new(ParsePath(sheet, match.Groups["path"].Value.Trim()), op, value, value.Split(',', StringSplitOptions.TrimEntries));
    }

    private static decimal? ParseNumber(string text)
    {
        if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return ulong.TryParse(text[2..], NumberStyles.HexNumber, null, out var hex) ? hex : null;
        return decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
    }

    private bool Matches(object row, Condition cond)
    {
        var value = Evaluate(row, cond.Path, 0);
        return cond.Op == "!=" ? !AnyMatches(value, cond) : AnyMatches(value, cond);
    }

    private bool AnyMatches(object? value, Condition cond)
    {
        if (value is List<object?> list)
            return list.Any(v => AnyMatches(v, cond));

        if (cond.Op == "~")
            return (value is Link l ? LinkName(l) : value as string)?.Contains(cond.Value, StringComparison.OrdinalIgnoreCase) == true;

        decimal? number = value switch
        {
            bool b => b ? 1 : 0,
            Link link => link.Row,
            float f when !float.IsFinite(f) => null,
            _ => IsNumber(value) ? Convert.ToDecimal(value, CultureInfo.InvariantCulture) : null
        };

        return cond.Op switch
        {
            "=" or "!=" => cond.Values.Any(v => IsEqual(value, number, v)),
            ">" => number > ParseNumber(cond.Value),
            ">=" => number >= ParseNumber(cond.Value),
            "<" => number < ParseNumber(cond.Value),
            "<=" => number <= ParseNumber(cond.Value),
            _ => false
        };
    }

    private bool IsEqual(object? value, decimal? number, string expected)
    {
        if (value is bool b && bool.TryParse(expected, out var expectedBool))
            return b == expectedBool;
        if (number != null && ParseNumber(expected) is { } expectedNumber)
            return number == expectedNumber;
        return (value is Link link ? LinkName(link) : value as string)?.Equals(expected, StringComparison.OrdinalIgnoreCase) == true;
    }

    #endregion
}
#endif
