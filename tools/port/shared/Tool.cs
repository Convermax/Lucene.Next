#:property InvariantGlobalization=true

global using static Tool;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;

/// <summary>What the programs in this folder have in common: they run other programs, and stop when something is wrong.</summary>
static class Tool
{
    [ModuleInitializer]
    public static void SpeakUtf8() => Console.OutputEncoding = Encoding.UTF8;

    /// <summary>Runs a program and gives back what it says and how it ended.</summary>
    public static ProcessTextOutput Run(string program, params IEnumerable<string> arguments) =>
        Process.RunAndCaptureText(new ProcessStartInfo(program, arguments)
        {
            RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8,
            RedirectStandardError = true, StandardErrorEncoding = Encoding.UTF8,
        });

    /// <summary>What a program prints. If it fails, this one stops.</summary>
    public static string Read(string program, params IEnumerable<string> arguments)
    {
        ProcessTextOutput done = Run(program, arguments);
        if (done.ExitStatus.ExitCode == 0) return done.StandardOutput;
        throw Stop($"{program} {string.Join(' ', arguments)}\n{done.StandardOutput}{done.StandardError}");
    }

    public static string Git(params IEnumerable<string> arguments) => Read("git", arguments);

    /// <summary>Ends the program with a message. Written as "throw Stop(..)", so that the compiler sees that it ends there.</summary>
    [DoesNotReturn]
    public static Exception Stop(string message)
    {
        Console.Error.WriteLine(message);
        Environment.Exit(1);
        throw new UnreachableException();
    }

    /// <summary>Ends the program with the comment at the top of its file, which says how to use it.</summary>
    [DoesNotReturn]
    public static Exception Usage() => throw Stop(string.Join('\n', File.ReadLines((string)AppContext.GetData("EntryPointFilePath")!)
        .SkipWhile(line => !line.StartsWith("//")).TakeWhile(line => line.StartsWith("//")).Select(line => line.Length > 3 ? line[3..] : "")));

    /// <summary>The lines of a text, without an empty one after the last.</summary>
    public static string[] Lines(string text) => text.Length == 0 ? [] : text.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n');

    /// <summary>What a pattern finds first in a text: the whole and its groups. To be read as "if (text.Find("(a+)b") is [_, var a])".</summary>
    public static string[]? Find(this string text, [StringSyntax(StringSyntaxAttribute.Regex)] string pattern) =>
        Regex.Match(text, pattern) is { Success: true } match ? [.. match.Groups.Values.Select(group => group.Value)] : null;

    /// <summary>Replaces the first place that a pattern finds.</summary>
    public static string Swap(this string text, [StringSyntax(StringSyntaxAttribute.Regex)] string pattern, string with) =>
        new Regex(pattern).Replace(text, with, 1);
}
