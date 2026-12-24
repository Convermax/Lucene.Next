#!/usr/bin/env dotnet
#:include shared/Tool.cs
#:include shared/Modules.cs
#:include shared/Tables.cs

// Writes docs/port/delta.tsv: the Java commits between the base of the port and its target that touch a module of ours.
// Run it again with a newer target to add commits; the status and the note of those that are there stay.
//
// usage: dotnet tools/port/delta.cs <java repository> <base commit> <target commit>      from the root of this checkout

if (args is not [var java, var from, var target]) throw Usage();
Dictionary<string, JavaCommit> known = Ledger.Read().ToDictionary(row => row.Hash);
List<JavaCommit> rows = [];
string log = Git(["-C", java, "log", "--reverse", "--no-merges", "--numstat", "--format=@%h%x09%cs%x09%s", $"{from}..{target}", "--", .. Modules.Sources]);
foreach (string entry in $"\n{log}".Split("\n@").Skip(1))
{
    string[] lines = Lines(entry), head = lines[0].Split('\t', 3);
    int main = 0, test = 0;
    SortedSet<string> modules = new(StringComparer.Ordinal);
    foreach (string line in lines.Skip(1).Where(line => line != ""))
    {
        string[] cells = line.Split('\t', 3);
        int changed = cells[0] == "-" ? 0 : int.Parse(cells[0]) + int.Parse(cells[1]);
        if (cells[2].Contains("/src/test") || cells[2].StartsWith("lucene/test-framework")) test += changed;
        else main += changed;
        if (Modules.Of(cells[2]) is { } module) modules.Add(module);
    }

    JavaCommit? old = known.GetValueOrDefault(head[0]);
    rows.Add(new(head[0], head[1], string.Join(',', modules), $"{main}", $"{test}", old?.Status ?? "todo", old?.Note ?? "", head[2]));
}

Ledger.Write(rows);
string states = string.Join(", ", rows.CountBy(row => row.Status).Select(state => $"{state.Value} {state.Key}"));
int Sum(Func<JavaCommit, string> lines) => rows.Sum(row => int.Parse(lines(row)));
Console.WriteLine($"{rows.Count} commits, {Sum(row => row.MainLines)} main lines, {Sum(row => row.TestLines)} test lines; {states}");
