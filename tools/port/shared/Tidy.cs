using System.Diagnostics;
using System.Text.RegularExpressions;

/// <summary>Takes out the using lines that the compiler does not need, sorts the rest, and puts white space in order.</summary>
static partial class Tidy
{
    /// <summary>The tools, which belong to no project, the generated stemmers, and a table of ten thousand pieces that is too much for dotnet format.</summary>
    static readonly string[] LeftAlone = ["tools/", "Snowball/Ext/", "Lucene.Analysis/Email/UAX29URLEmailTokenizerImpl.cs"];

    static readonly string[] Usual =
    [
        "System", "System.Collections.Concurrent", "System.Collections.Generic", "System.Collections.ObjectModel", "System.Diagnostics",
        "System.Globalization", "System.Linq", "System.Numerics", "System.Text", "System.Text.RegularExpressions", "System.Threading",
    ];

    /// <summary>The C# files below these paths, everywhere if there are none, those that git does not know yet as well.</summary>
    public static string[] Sources(params string[] paths) =>
    [
        .. Lines(Git(["ls-files", "-co", "--exclude-standard", "--", .. paths.DefaultIfEmpty(".")]))
            .Where(file => file.EndsWith(".cs") && !LeftAlone.Any(file.StartsWith) && File.Exists(file)),
    ];

    /// <summary>Gives files in work the usual using lines, so that the compiler complains about the code only.</summary>
    public static void Widen(string[] files)
    {
        foreach (string file in files)
        {
            string text = Text(file);
            IEnumerable<string> known = Known.Matches(text).Select(match => match.Groups["name"].Value);
            Save(file, string.Concat(Usual.Except(known).Select(name => $"using {name};\n")) + text);
        }
    }

    public static void Clean(string[] files)
    {
        foreach ((string file, HashSet<int> lines) in Unneeded(files)) Save(file, Without(Text(file), lines));
        foreach (string file in files) Save(file, Polish(Text(file)));
        IEnumerable<string> which = files.Length < 200 ? files.Prepend("--include") : LeftAlone.Append(".tmp/").Prepend("--exclude");
        Read("dotnet", ["format", "whitespace", ".", "--folder", .. which]);
        foreach (string file in files) Save(file, Polish(Text(file)));
    }

    static string Text(string file) => File.ReadAllText(file).Replace("\r\n", "\n");

    static void Save(string file, string text)
    {
        byte[] now = System.Text.Encoding.UTF8.GetBytes(text);
        if (!now.AsSpan().SequenceEqual(File.ReadAllBytes(file))) File.WriteAllBytes(file, now);
    }

    /// <summary>The lines of each file from which the compiler needs nothing. Of files that are in no project nobody can say it.</summary>
    static IEnumerable<(string File, HashSet<int> Lines)> Unneeded(string[] files)
    {
        ProcessTextOutput Build(string target, params string[] more) =>
            Run("dotnet", ["build", target, "-c", "Release", "-v:q", "-nologo", "-p:EnableSourceLink=false", .. more]);

        string[] projects = [.. files.Select(file => file.Split('/')[0]).Distinct().Order()];
        string[] targets = projects.Length < 7 ? [.. projects.Select(project => $"{project}/{project}.csproj")] : ["Lucene.sln"];
        Dictionary<string, HashSet<int>> found = [];
        foreach (string target in targets)
        {
            string[] alone = target.EndsWith(".sln") ? [] : ["--no-dependencies"];
            if (alone.Length > 0 && Build(target).ExitStatus.ExitCode != 0) throw Stop($"{target} does not build");
            ProcessTextOutput build = Build(target, [.. alone, "-t:Rebuild", "-clp:NoSummary", "-p:WarningLevel=4",
                "-p:GenerateDocumentationFile=true", "-p:EnforceCodeStyleInBuild=true", "-p:ErrorEndLocation=true"]);
            if (build.ExitStatus.ExitCode != 0) throw Stop($"{target} does not build");
            foreach (Match match in UnneededUsing.Matches(build.StandardOutput))
            {
                string file = Path.GetRelativePath(".", match.Groups["file"].Value).Replace('\\', '/');
                int from = int.Parse(match.Groups["from"].Value), to = int.Parse(match.Groups["to"].Value);
                if (!found.TryGetValue(file, out HashSet<int>? lines)) found[file] = lines = [];
                lines.UnionWith(Enumerable.Range(from, to - from + 1));
            }
        }

        return files.Where(found.ContainsKey).Select(file => (file, found[file]));
    }

    /// <summary>The text without these using lines and the comments among them, the others sorted.</summary>
    static string Without(string text, HashSet<int> numbers)
    {
        List<string> lines = [];
        foreach ((int index, string line) in text.Split('\n').Index())
        {
            if (!numbers.Contains(index + 1)) lines.Add(line);
            else if (!Using.IsMatch(line) && line.Trim() != "" && !line.TrimStart().StartsWith("//")) throw Stop($"no using line: {line}");
        }

        lines.RemoveRange(0, lines.TakeWhile(string.IsNullOrWhiteSpace).Count());
        int top = lines.TakeWhile(line => WholeUsing.IsMatch(line)).Count();
        bool interrupted = lines.Skip(top).Take(40).Any(line => Using.IsMatch(line));
        return string.Join('\n', interrupted ? lines : [.. Sorted(lines.Take(top)), .. lines.Skip(top)]);
    }

    /// <summary>System first, then the others; static ones and aliases last.</summary>
    static IEnumerable<string> Sorted(IEnumerable<string> usings) => usings
        .Select(line => (Line: line, Name: UsingWord.Replace(line.Trim(), "").TrimEnd(';')))
        .OrderBy(entry => entry.Line.Contains('=') ? 2 : StaticUsing.IsMatch(entry.Line) ? 1 : 0)
        .ThenBy(entry => entry.Name != "System" && !entry.Name.StartsWith("System."))
        .ThenBy(entry => entry.Name.ToLowerInvariant()).ThenBy(entry => entry.Name)
        .Select(entry => entry.Line);

    /// <summary>What dotnet format leaves: blanks at the ends of lines, stray empty lines, members without an empty line between them.</summary>
    public static string Polish(string text)
    {
        (HashSet<int> strings, HashSet<int> comments) = Inside(text);
        string[] lines = text.Split('\n');
        List<string> kept = [];
        for (int i = 0; i < lines.Length; i++)
        {
            bool endsInString = strings.Contains(i + 1);
            string line = endsInString ? lines[i] : lines[i].TrimEnd(), last = kept.LastOrDefault("");
            if (!endsInString && !strings.Contains(i) && !comments.Contains(i))
            {
                bool opened = last.EndsWith('{') && !last.TrimStart().StartsWith("//") && !comments.Contains(i - 1);
                if (line == "" && (last == "" || opened)) continue;
                if (last == "" && kept.Count > 0 && line.TrimStart().StartsWith('}')) kept.RemoveAt(kept.Count - 1);
                if (NeedsGap(last, line)) kept.Add("");
            }

            kept.Add(line);
        }

        return string.Join('\n', kept).TrimEnd('\n') + '\n';
    }

    /// <summary>Between two members, after the using lines, and after the namespace.</summary>
    static bool NeedsGap(string last, string line) =>
        last.Trim() == "}" && line.Length - line.TrimStart().Length == last.Length - 1 && Member.IsMatch(line.TrimStart())
        || line != "" && PlainUsing.IsMatch(last) && !line.StartsWith("using ") && !line.StartsWith('#') && !line.StartsWith("//")
        || line != "" && Namespace.IsMatch(last);

    /// <summary>The lines that begin inside a string, and those that begin inside a comment.</summary>
    static (HashSet<int> Strings, HashSet<int> Comments) Inside(string text)
    {
        HashSet<int> strings = [], comments = [];
        int line = 0, at = 0;
        foreach (Match match in StringsAndComments.Matches(text))
        {
            line += text.AsSpan(at..match.Index).Count('\n');
            for (int more = match.ValueSpan.Count('\n'); more > 0; more--) (match.Groups["comment"].Success ? comments : strings).Add(++line);
            at = match.Index + match.Length;
        }

        return (strings, comments);
    }

    [GeneratedRegex("""
        //[^\n]*
        | (?<comment> /\* .*? (?: \*/ | \z ) )
        | ' (?: \\.[^']* | [^'\\\n] ) '
        | \$*@\$?" (?: [^"] | "" )* "?
        | \$* (?<quotes> "{3,} ) .*? (?: \k<quotes> | \z )
        | \$*" (?: \\. | [^"\\\n] )* "?
        """, RegexOptions.IgnorePatternWhitespace | RegexOptions.Singleline)]
    private static partial Regex StringsAndComments { get; }

    [GeneratedRegex(@"^\s*(?<file>.+?)\((?<from>\d+),\d+,(?<to>\d+),\d+\): warning (?:IDE0005|CS0105)", RegexOptions.Multiline)]
    private static partial Regex UnneededUsing { get; }

    [GeneratedRegex(@"^using (?<name>[\w.]+);|^namespace (?<name>[\w.]+)", RegexOptions.Multiline)]
    private static partial Regex Known { get; }

    [GeneratedRegex(@"^\s*using\s+(static\s+)?[\w.<>]+(\s*=\s*[\w.<>, ]+)?\s*;")]
    private static partial Regex Using { get; }

    [GeneratedRegex(@"^using\s[^(]*;\s*$")]
    private static partial Regex WholeUsing { get; }

    [GeneratedRegex(@"^using\s+static\b")]
    private static partial Regex StaticUsing { get; }

    [GeneratedRegex(@"^using\s+(static\s+)?")]
    private static partial Regex UsingWord { get; }

    [GeneratedRegex(@"^using [^(]*;$")]
    private static partial Regex PlainUsing { get; }

    [GeneratedRegex(@"^namespace [\w.]+;$")]
    private static partial Regex Namespace { get; }

    [GeneratedRegex(@"^(///|\[|(?:public|protected|internal|private)\b(?!\s+(?:get|set|init|add|remove)\b))")]
    private static partial Regex Member { get; }
}
