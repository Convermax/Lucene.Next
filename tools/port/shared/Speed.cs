global using static Speed;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

/// <summary>What the speed programs have in common, whichever Lucene they measure: the made-up products, what is asked, and how a time is taken.</summary>
static class Speed
{
    private const int Vocabulary = 60_000, Dimensions = 96;
    private static readonly string[] args = Environment.GetCommandLineArgs()[1..];
    private static readonly int loop = int.Parse(Option("--loop") ?? "0"), searching = int.Parse(Option("--threads") ?? "1");
    private static readonly List<string> results = [];

    public static readonly int Documents = int.Parse(Option("--docs") ?? "200000");
    public static readonly Regex Only = new(Option("--only") ?? "");

    /// <summary>Words, the most frequent first.</summary>
    public static readonly string[] Words = [.. Enumerable.Range(0, Vocabulary).Select(Word).Distinct()];
    private static readonly double[] shares = Shares();

    [ModuleInitializer]
    public static void WriteNumbersAsJavaDoes() => CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

    public static string? Option(string name) => Array.IndexOf(args, name) is var i and >= 0 ? args[i + 1] : null;

    public static bool Has(string name) => args.Contains(name);

    /// <summary>What a document is made of.</summary>
    public readonly record struct Product(int Price, string Text, string Brand, float[]? Vector);

    /// <summary>The same products every time, one in eight with a vector.</summary>
    public static IEnumerable<Product> Products(int count)
    {
        var random = new Random(7);
        for (int i = 0; i < count; i++) yield return new(random.Next(100_000), Text(random, 10, 60), Words[random.Next(3000)], i % 8 == 0 ? Point(random) : null);
    }

    /// <summary>What is asked, the same every time too: a page of text to take apart, and points to find the nearest vectors of.</summary>
    public static (string Page, float[][] Points) Questions()
    {
        var random = new Random(8);
        return (Text(random, 150, 151), [.. Enumerable.Range(0, 64).Select(_ => Point(random))]);
    }

    private static string Text(Random random, int from, int to) => string.Join(' ', Enumerable.Range(0, random.Next(from, to)).Select(_ => Pick(random)));

    private static string Pick(Random random) => Words[Math.Min(Words.Length - 1, Array.BinarySearch(shares, random.NextDouble() * shares[^1]) is var i && i < 0 ? ~i : i)];

    private static float[] Point(Random random) { var v = new float[Dimensions]; for (int i = 0; i < v.Length; i++) v[i] = random.NextSingle() - 0.5f; return v; }

    // deterministic, pronounceable, of the length words have
    private static string Word(int n) { string s = ""; for (long x = n * 2654435761L % 4294967296L | 1; s.Length < 4 + n % 7; x = x * 6364136223846793005L + 1442695040888963407L & long.MaxValue) s += "bcdfghklmnprstvz"[(int)(x >> 40 & 15)].ToString() + "aeiou"[(int)((x >> 33 & 1023) % 5)]; return s; }

    private static double[] Shares() { var shares = new double[Words.Length]; for (int i = 0; i < shares.Length; i++) shares[i] = (i == 0 ? 0 : shares[i - 1]) + 1 / Math.Pow(i + 2.7, 1.05); return shares; }

    /// <summary>To be called first. Stops if a part of the library is not optimized: once one was built as Debug, and nobody saw it in the numbers.</summary>
    public static void Begin(string library, params IEnumerable<System.Reflection.Assembly> parts)
    {
        if (parts.FirstOrDefault(part => part.GetCustomAttributes(false).OfType<DebuggableAttribute>().Any(a => a.IsJITOptimizerDisabled)) is { } slow)
            throw new InvalidOperationException($"{slow.GetName().Name} is not optimized, so there is nothing to measure");

        // ahead of what else runs here, and on Intel's hybrid processors on the fast cores
        if (OperatingSystem.IsWindows()) Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.High;
        Thread.CurrentThread.Priority = ThreadPriority.Highest;
        Console.WriteLine($"{library} on .NET {Environment.Version}, {Documents} documents, process {Environment.ProcessId}");
    }

    /// <summary>To be called last.</summary>
    public static void End()
    {
        if (Option("--out") is { } file) File.WriteAllLines(file, results);
    }

    /// <summary>Does a part of the work on each thread that was asked for: from which piece on, and every how manieth.</summary>
    public static void Together(Action<int, int> part)
    {
        var others = Enumerable.Range(1, searching - 1).Select(from => new Thread(() => part(from, searching))).ToList(); others.ForEach(thread => thread.Start());
        part(0, searching); others.ForEach(thread => thread.Join());
    }

    /// <summary>Warms up until the compiler has settled, then takes the fastest of fifteen rounds.</summary>
    public static void Measure(string name, Func<int> action)
    {
        if (!Only.IsMatch(name)) return;
        var clock = Stopwatch.StartNew(); int calls = 0, sink = 0;
        while (clock.Elapsed.TotalSeconds < 1.2 || calls < 60) { sink += action(); calls++; if (calls % 40 == 0 && clock.Elapsed.TotalSeconds < 1) Thread.Sleep(5); }
        for (clock.Restart(); clock.Elapsed.TotalSeconds < loop;) sink += action();
        bool stop = false; var others = Enumerable.Range(1, searching - 1).Select(_ => new Thread(() => { while (!Volatile.Read(ref stop)) action(); })).ToList(); others.ForEach(thread => thread.Start());
        clock.Restart(); sink += action(); int perRound = Math.Max(1, (int)(0.08 / clock.Elapsed.TotalSeconds));
        var rounds = new double[15]; long bytes = GC.GetAllocatedBytesForCurrentThread(), reads = Reads();
        for (int r = 0; r < rounds.Length; r++) { clock.Restart(); for (int i = 0; i < perRound; i++) sink += action(); rounds[r] = clock.Elapsed.TotalMicroseconds / perRound; }
        bytes = GC.GetAllocatedBytesForCurrentThread() - bytes; reads = Reads() - reads;
        Volatile.Write(ref stop, true); others.ForEach(thread => thread.Join());
        Report(name, rounds.Min(), (double)bytes / perRound / rounds.Length, (double)reads / perRound / rounds.Length);

        // an exception takes two microseconds, whoever catches it
        int thrown = 0; EventHandler<System.Runtime.ExceptionServices.FirstChanceExceptionEventArgs> count = (_, _) => thrown++;
        AppDomain.CurrentDomain.FirstChanceException += count; for (int i = 0; i < 10; i++) sink += action(); AppDomain.CurrentDomain.FirstChanceException -= count;
        if (thrown >= 10) Console.WriteLine($"{"",36}{thrown / 10,10} exceptions thrown and caught");
        if (sink == int.MinValue) Console.WriteLine();
    }

    public static void Report(string name, double microseconds, double bytes, double reads)
    {
        results.Add($"{name}\t{microseconds:f3}\t{bytes:f0}\t{reads:f1}");
        Console.WriteLine($"{name,-36}{microseconds,10:n1} us{bytes / 1024,10:n1} KB{reads,10:n1} reads");
    }

    /// <summary>How often this process has asked the system for a piece of a file.</summary>
    public static long Reads()
    {
        if (!OperatingSystem.IsWindows()) return long.Parse(File.ReadLines("/proc/self/io").First(line => line.StartsWith("syscr")).Split(' ')[1]);
        [DllImport("kernel32.dll")] static extern bool GetProcessIoCounters(nint process, [Out] long[] counters);
        var counters = new long[6]; GetProcessIoCounters(-1, counters); return counters[0];
    }
}
