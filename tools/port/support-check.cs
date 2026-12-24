#!/usr/bin/env dotnet
#:project ../../Lucene.Support/Lucene.Support.csproj
#:include support-check/*.cs
#:property AllowUnsafeBlocks=true

// Compares Lucene.Support stand-ins against JDK 21. Compiles support-check/java/*.java into a temp folder,
// runs both sides, and compares section output and call counts.
//
// usage:
//   dotnet tools/port/support-check.cs [group]...       all groups by default: group1..group6 (or "all")
//   dotnet tools/port/support-check.cs --bench-arrays   benchmark Arrays hot paths
//   dotnet tools/port/support-check.cs --bench-group3   benchmark CRC32, ByteBuffer, and view buffers
//   dotnet tools/port/support-check.cs --bench-group4   benchmark StringUtils and TextUtils

using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using SupportCheck;

Console.OutputEncoding = Encoding.UTF8;

(string Name, Action<CheckOut> Run)[] groups =
[
    ("group1", Group1Collections.Run),
    ("group2", Group2Numbers.Run),
    ("group3", Group3BuffersFiles.Run),
    ("group4", Group4TextsTime.Run),
    ("group5", Group5StreamsOptional.Run),
    ("group6", Group6Threads.Run),
];

switch (args)
{
    case ["--bench-arrays"]:
        SetInvariantCulture();
        Group2Numbers.BenchArrays();
        return 0;
    case ["--bench-group3"]:
        SetInvariantCulture();
        Group3BuffersFiles.BenchHotPaths();
        return 0;
    case ["--bench-group4"]:
        SetInvariantCulture();
        Group4TextsTime.BenchHotPaths();
        return 0;
}

Dictionary<string, Action<CheckOut>> groupMap = groups.ToDictionary(g => g.Name, g => g.Run, StringComparer.Ordinal);
string[] requested = args.Length == 0 || (args.Length == 1 && args[0] == "all")
    ? [.. groups.Select(g => g.Name)]
    : args;

foreach (string name in requested)
{
    if (!groupMap.ContainsKey(name))
    {
        Console.Error.WriteLine($"Unknown group: {name}");
        return 2;
    }
}

string entryPath = (string)AppContext.GetData("EntryPointFilePath")!;
string javaDir = Path.Combine(Path.GetDirectoryName(entryPath)!, "support-check", "java");
string[] javaFiles = [.. Directory.GetFiles(javaDir, "*.java").Order(StringComparer.Ordinal)];
DirectoryInfo javaOut = Directory.CreateTempSubdirectory("support-check-java-");

try
{
    var sw = Stopwatch.StartNew();
    ReadProcess("javac", ["--release", "21", "-encoding", "UTF-8", "-d", javaOut.FullName, .. javaFiles]);
    Console.WriteLine($"build: javac={sw.ElapsedMilliseconds}ms");

    Regex doneRegex = new(@"^DONE (\S+) calls=(\d+)$", RegexOptions.Compiled);
    List<string> allDiffs = [];
    long totalRunMs = 0;

    foreach (string group in requested)
    {
        var (diffs, runMs) = CompareGroup(group, javaOut.FullName, groupMap[group], doneRegex);
        allDiffs.AddRange(diffs);
        totalRunMs += runMs;
    }

    Console.WriteLine($"\ntotal run time: {totalRunMs / 1000.0:F2}s");
    if (allDiffs.Count > 0)
    {
        Console.WriteLine($"\nMISMATCHES ({allDiffs.Count} shown):");
        foreach (string d in allDiffs)
            Console.WriteLine("  " + d);
        return 1;
    }

    Console.WriteLine("ALL OK");
    return 0;
}
finally
{
    try
    {
        javaOut.Delete(recursive: true);
    }
    catch
    {
    }
}

static void SetInvariantCulture()
{
    CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
    CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
}

static string ReadProcess(string program, params IEnumerable<string> arguments)
{
    ProcessTextOutput done = Process.RunAndCaptureText(new ProcessStartInfo(program, arguments)
    {
        RedirectStandardOutput = true,
        StandardOutputEncoding = Encoding.UTF8,
        RedirectStandardError = true,
        StandardErrorEncoding = Encoding.UTF8,
    });
    if (done.ExitStatus.ExitCode == 0)
        return done.StandardOutput;
    if (!string.IsNullOrEmpty(done.StandardOutput))
        Console.Write(done.StandardOutput);
    if (!string.IsNullOrEmpty(done.StandardError))
        Console.Error.Write(done.StandardError);
    Environment.Exit(done.ExitStatus.ExitCode);
    throw new UnreachableException();
}

static List<(string Name, long Calls, List<string> Body)> ParseSections(string[] lines, Regex doneRegex)
{
    List<(string Name, long Calls, List<string> Body)> sections = [];
    string? curName = null;
    List<string> curLines = [];

    foreach (string line in lines)
    {
        if (line.StartsWith("SECTION ", StringComparison.Ordinal))
        {
            curName = line["SECTION ".Length..];
            curLines = [];
        }
        else if (curName is not null)
        {
            Match m = doneRegex.Match(line);
            if (m.Success && m.Groups[1].Value == curName)
            {
                sections.Add((curName, long.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), curLines));
                curName = null;
                curLines = [];
            }
            else
            {
                curLines.Add(line);
            }
        }
        else
        {
            sections.Add(("<root>", 0, [line]));
        }
    }

    if (curName is not null)
        sections.Add((curName, -1, curLines));
    return sections;
}

static (List<string> Diffs, long RunMs) CompareGroup(string group, string javaOut, Action<CheckOut> runCs, Regex doneRegex)
{
    var sw = Stopwatch.StartNew();
    string javaText = ReadProcess(
        "java",
        "-Dfile.encoding=UTF-8",
        "-Dstdout.encoding=UTF-8",
        "-Duser.language=en",
        "-Duser.country=US",
        "-cp",
        javaOut,
        "Main",
        group);
    long javaMs = sw.ElapsedMilliseconds;

    sw.Restart();
    SetInvariantCulture();
    using StringWriter csWriter = new();
    runCs(new CheckOut(csWriter));
    string csText = csWriter.ToString();
    long csMs = sw.ElapsedMilliseconds;

    string[] jLines = SplitLines(javaText);
    string[] cLines = SplitLines(csText);

    var jSecs = ParseSections(jLines, doneRegex);
    var cSecs = ParseSections(cLines, doneRegex);

    var jMap = jSecs.ToDictionary(s => s.Name, s => (s.Calls, s.Body), StringComparer.Ordinal);
    var cMap = cSecs.ToDictionary(s => s.Name, s => (s.Calls, s.Body), StringComparer.Ordinal);

    IEnumerable<string> order = jSecs.Select(s => s.Name).Concat(cSecs.Select(s => s.Name).Where(n => !jMap.ContainsKey(n)));
    long totalCalls = 0;
    List<string> diffs = [];

    Console.WriteLine($"\n=== {group} (java={javaMs}ms, csharp={csMs}ms) ===");
    foreach (string name in order)
    {
        if (!jMap.TryGetValue(name, out var jSec) || !cMap.TryGetValue(name, out var cSec))
        {
            diffs.Add($"[{name}] missing in {(jMap.ContainsKey(name) ? "csharp" : "java")}");
            Console.WriteLine($"  {name,-34} MISSING");
            continue;
        }

        totalCalls += jSec.Calls;
        int secDiffs = 0;
        int maxLen = Math.Max(jSec.Body.Count, cSec.Body.Count);
        for (int i = 0; i < maxLen; i++)
        {
            string jl = i < jSec.Body.Count ? jSec.Body[i] : "<EOF>";
            string cl = i < cSec.Body.Count ? cSec.Body[i] : "<EOF>";
            if (!string.Equals(jl, cl, StringComparison.Ordinal))
            {
                secDiffs++;
                if (diffs.Count < 80)
                    diffs.Add($"[{name}:{i}] java='{jl}'  cs='{cl}'");
            }
        }

        if (jSec.Calls != cSec.Calls)
        {
            secDiffs++;
            if (diffs.Count < 80)
                diffs.Add($"[{name}] calls java={jSec.Calls} cs={cSec.Calls}");
        }

        string status = secDiffs == 0 ? "OK" : $"DIFF ({secDiffs})";
        Console.WriteLine($"  {name,-34} calls={jSec.Calls,8}  {status}");
    }

    Console.WriteLine($"  TOTAL {group,-28} calls={totalCalls,8}  java={javaMs}ms  cs={csMs}ms");
    return (diffs, javaMs + csMs);
}

static string[] SplitLines(string text)
{
    if (text.Length == 0)
        return [];
    string normalized = text.ReplaceLineEndings("\n");
    if (normalized.EndsWith('\n'))
        normalized = normalized[..^1];
    return normalized.Length == 0 ? [] : normalized.Split('\n');
}
