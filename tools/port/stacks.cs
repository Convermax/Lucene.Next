#!/usr/bin/env dotnet
#:include shared/Tool.cs

// Shows where a hanging process waits: the stack of each thread that runs our code.
//
// usage: dotnet tools/port/stacks.cs <process id>
//
// Needs dotnet-dump: dotnet tool install -g dotnet-dump

using System.Text.RegularExpressions;

if (args is not [var process]) throw Usage();
DirectoryInfo folder = Directory.CreateTempSubdirectory("stacks-");
string dump = Path.Combine(folder.FullName, "hang.dmp");
Read("dotnet-dump", "collect", "-p", process, "--type", "Heap", "-o", dump);
string text = Read("dotnet-dump", "analyze", dump, "-c", "clrstack -all", "-c", "exit");
folder.Delete(recursive: true);

foreach (string thread in text.Split("OS Thread Id: ").Skip(1))
{
    string[] lines = Lines(thread);
    string[] frames =
    [
        .. lines.Skip(2).Where(line => line.Trim() != "")
            .Select(line => Regex.Replace(line, @"^\S+\s+\S+\s+", "").Trim()).Where(frame => !frame.StartsWith('['))
            .Select(frame => Regex.Replace(frame, @" \[.*?([^\\/]+\.cs) @ (\d+)\]", "  $1:$2")),
    ];
    if (!frames.Any(frame => Regex.IsMatch(frame, @"\bLucene\."))) continue;
    Console.WriteLine($"thread {lines[0].Trim()}");
    foreach (string frame in frames.Take(25)) Console.WriteLine($"    {frame}");
}
