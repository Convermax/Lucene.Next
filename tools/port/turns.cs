#!/usr/bin/env dotnet
#:include shared/Tool.cs

// Runs two builds of a measuring program in turn on a machine that others use too, and repeats every run that they disturbed.
//
// usage: dotnet tools/port/turns.cs <rounds> <folder for the results> <old.dll> <new.dll> [-- options for the program...]
//
// Both programs have to know "--out <file>", which writes lines of a name and a number with a tab between them, and "compare <files> <files>",
// as speed-check does. A run counts only if the other processors were mostly idle, and on ours nobody else worked and our threads hardly ever waited.
// Linux only.

using System.Diagnostics;

const double OthersBusy = 0.25; // share of the processors that are not ours
const double WeWaited = 0.01; // share of the time
const double GuestsWorked = 0.03; // the same, for others on our processors. On the second thread of a core they slow us down, and we do not wait
TimeSpan patience = TimeSpan.FromMinutes(40); // for one run to come out undisturbed

if (args is not [var rounds, var folder, var old, var now, .. var options]) throw Usage();
if (options is ["--", ..]) options = options[1..];
(string Kind, string Program)[] builds = [("old", old), ("new", now)];
Directory.CreateDirectory(folder);
int count = int.Parse(rounds), tries = 0;
for (int round = 1; round <= count; round++)
{
    foreach ((string kind, string program) in builds) tries += Measure(program, Result(kind, round));
}

string[] Results(string kind) => [.. Enumerable.Range(1, count).Select(round => Result(kind, round))];
Console.WriteLine(Read("dotnet", now, "compare", string.Join(',', Results("old")), string.Join(',', Results("new"))));
Console.WriteLine($"single runs, old | new; {tries} runs for {2 * count} that count");
Dictionary<string, double>[][] runs = [.. builds.Select(build => Results(build.Kind).Select(Numbers).ToArray())];
foreach (string name in runs[1][0].Keys)
{
    IEnumerable<string> kinds = runs.Select(kind => string.Concat(kind.Select(run => run.TryGetValue(name, out double number) ? $"{number,10:f1}" : $"{"-",10}")));
    Console.WriteLine($"{name,-34}{string.Join("  |", kinds)}");
}

string Result(string kind, int round) => Path.Combine(folder, $"{kind}-{round}.tsv");

static Dictionary<string, double> Numbers(string file) => File.ReadLines(file).Select(line => line.Split('\t')).ToDictionary(row => row[0], row => double.Parse(row[1]));

// Runs a program until nobody disturbs it, and says how many tries it took
int Measure(string program, string result)
{
    Stopwatch clock = Stopwatch.StartNew();
    for (int attempt = 1; ; attempt++)
    {
        (long busy, long total, TimeSpan onOurs) = Processors();
        TimeSpan start = clock.Elapsed, waited = Waited(), worked = Worked();
        ProcessTextOutput run = Run("dotnet", [program, .. options, "--out", result]);
        File.WriteAllText($"{result}.log", run.StandardOutput + run.StandardError);
        if (run.ExitStatus.ExitCode != 0) throw Stop($"{program} failed, see {result}.log\n{run.StandardError}");
        (long busyNow, long totalNow, TimeSpan onOursNow) = Processors();
        TimeSpan took = clock.Elapsed - start;
        double others = (double)(busyNow - busy) / Math.Max(1, totalNow - total), we = (Waited() - waited) / took, guests = (onOursNow - onOurs - (Worked() - worked)) / took;
        if (others <= OthersBusy && we <= WeWaited && guests <= GuestsWorked) return attempt;
        string name = Path.GetFileNameWithoutExtension(result);
        Console.WriteLine($"   {name}: disturbed, others used {others:p0} of the other processors and {guests:p1} of the time of ours, we waited {we:p1} of it. Again");
        if (clock.Elapsed > patience) throw Stop("the machine does not get quiet; the results so far are in the folder");
        Thread.Sleep(TimeSpan.FromSeconds(Math.Min(60, 10 * attempt)));
    }
}

// The busy and all ticks of the processors we may not use, and how long ours have been busy, whoever kept them so
static (long Busy, long Total, TimeSpan OnOurs) Processors()
{
    nint ours = Process.GetCurrentProcess().ProcessorAffinity;
    long busy = 0, total = 0, onOurs = 0;
    foreach (string line in File.ReadLines("/proc/stat").Where(line => line.StartsWith("cpu") && line[3] != ' '))
    {
        string[] cells = line.Split(' ');
        long[] ticks = [.. cells[1..9].Select(long.Parse)];
        long worked = ticks.Sum() - ticks[3] - ticks[4]; // idle, and waiting for a drive
        if ((ours >> int.Parse(cells[0][3..]) & 1) == 1) { onOurs += worked; continue; }
        total += ticks.Sum();
        busy += worked;
    }

    return (busy, total, TimeSpan.FromMilliseconds(10 * onOurs));
}

// How long our own programs have kept a processor busy
static TimeSpan Worked() => TimeSpan.FromMicroseconds(long.Parse(File.ReadLines("/sys/fs/cgroup/cpu.stat").First(line => line.StartsWith("usage_usec ")).Split(' ')[1]));

// How long one of our threads was ready and had no processor
static TimeSpan Waited() => File.Exists("/sys/fs/cgroup/cpu.pressure")
    ? TimeSpan.FromMicroseconds(long.Parse(File.ReadLines("/sys/fs/cgroup/cpu.pressure").First().Split("total=")[1])) : TimeSpan.Zero;
