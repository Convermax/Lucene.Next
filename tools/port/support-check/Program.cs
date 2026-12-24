using System.Globalization;

namespace SupportCheck;

internal static class Program
{
    private static readonly (string Name, Action<CheckOut> Run)[] Groups =
    [
        ("group1", Group1Collections.Run),
        ("group2", Group2Numbers.Run),
        ("group3", Group3BuffersFiles.Run),
        ("group4", Group4TextsTime.Run),
        ("group5", Group5StreamsOptional.Run),
        ("group6", Group6Threads.Run),
    ];

    public static int Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;

        if (args.Length == 1 && args[0] == "--bench-arrays")
        {
            Group2Numbers.BenchArrays();
            return 0;
        }
        if (args.Length == 1 && args[0] == "--bench-group3")
        {
            Group3BuffersFiles.BenchHotPaths();
            return 0;
        }
        if (args.Length == 1 && args[0] == "--bench-group4")
        {
            Group4TextsTime.BenchHotPaths();
            return 0;
        }

        var requested = args.Length == 0 || (args.Length == 1 && args[0] == "all")
            ? Groups.Select(g => g.Name).ToArray()
            : args;

        var map = Groups.ToDictionary(g => g.Name, g => g.Run, StringComparer.Ordinal);
        var output = new CheckOut();
        foreach (string name in requested)
        {
            if (!map.TryGetValue(name, out var run))
            {
                Console.Error.WriteLine($"Unknown group: {name}");
                return 2;
            }
            run(output);
        }
        return 0;
    }
}
