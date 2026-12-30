#if DEBUG
namespace BossMod.Dev.Tools;

// command-line tools, started by running the debug executable with tool name as the first argument
// to add a new one, just add it to the list below; output meant for the caller should go to the supplied stream, console is used for diagnostics
public static class DevTools
{
    private sealed record class Tool(string Name, string Description, Func<string[], System.IO.Stream, int> Run);

    private static readonly Tool[] _tools = [
        new("replay-dump", "Print replay contents as JSON lines", ReplayDump.Run),
        new("arena-bounds", "Calculate arena bounds from zone collision", ArenaBoundsTool.Run),
        new("sheet-dump", "Print rows of game data sheets as JSON lines", SheetDump.Run),
    ];

    public static int Run(string[] args)
    {
        // dalamock and serilog write to console, keep that away from actual output
        using var output = Console.OpenStandardOutput();
        Console.SetOut(Console.Error);

        if (_tools.FirstOrDefault(t => t.Name == args[0]) is { } tool)
            return tool.Run(args[1..], output);

        var isHelp = args[0] is "help" or "--help" or "-h";
        if (!isHelp)
            Console.Error.WriteLine($"Unknown tool '{args[0]}'");
        Console.Error.WriteLine("Usage: BossMod.exe [<tool> <args>]; without arguments, starts standalone plugin UI");
        foreach (var t in _tools)
            Console.Error.WriteLine($"  {t.Name,-16} {t.Description}");
        return isHelp ? 0 : 2;
    }
}
#endif
