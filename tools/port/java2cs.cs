#!/usr/bin/env dotnet
#:include shared/Tool.cs
#:include shared/Java.cs
#:include shared/Modules.cs
#:include shared/Names.cs
#:include shared/Comments.cs
#:include shared/Translator.cs

// Translates a piece of Java into C# in the style of this code. A help for typing, not a converter: read the result against the
// Java and docs/java-to-csharp.md, the compiler finds the rest. It knows the types of a snippet only from its declarations.
//
// usage: dotnet tools/port/java2cs.cs <file.java | ->                        whole text
//        dotnet tools/port/java2cs.cs <lucene checkout> <commit> <path>      the lines the commit adds to that file

using System.Text.RegularExpressions;

string[] texts = args switch
{
    ["-"] => [Console.In.ReadToEnd()],
    [var file] => [File.ReadAllText(file)],
    [var checkout, var commit, var path] => Added(checkout, commit, path),
    _ => throw Usage(),
};
Translator translator = new() { Library = Names.Load() };
foreach (string text in texts)
{
    try
    {
        Console.WriteLine(translator.Translate(text.Replace("\r\n", "\n")));
    }
    catch (Exception error) when (error is FormatException or ArgumentOutOfRangeException)
    {
        Console.WriteLine($"cannot be translated: {error.Message}\n{text}");
    }
}

// One text for each place, without the imports
static string[] Added(string checkout, string commit, string path)
{
    string diff = Git("-C", checkout, "show", "-M", "--format=", "-U0", commit).Replace("\r\n", "\n");
    string? own = Regex.Split(diff, "(?m)^(?=diff --git )").FirstOrDefault(part => part.Contains($"\n+++ b/{path}\n"));
    if (own == null) throw Stop($"{commit} does not change {path}");
    return
    [
        .. Regex.Split(own, "\n(?=@@ )").Skip(1)
            .Select(hunk => string.Concat(hunk.Split('\n').Where(line => line.StartsWith('+')).Select(line => line[1..] + "\n")))
            .Where(text => !text.TrimStart().StartsWith("import ")),
    ];
}
