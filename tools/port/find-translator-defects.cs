#!/usr/bin/env dotnet
#:include shared/Tool.cs
#:include shared/Modules.cs

// Lists places where the Java-to-C# translation is known to change behaviour silently.
//
// usage: dotnet tools/port/find-translator-defects.cs <java tree> [C# checkout]      this checkout by default
//
// The Java tree is an extract of the commit the C# mirrors (docs/workspace.md).

using System.Text.RegularExpressions;

string[] harmless =
[
    "CloneNotSupportedException", "SecurityException", "ReflectiveOperationException", "PatternSyntaxException", "UnknownHostException",
    "UnsupportedEncodingException",
];
if (args is not [var java, .. var rest] || rest.Length > 1) throw Usage();
string checkout = Path.GetFullPath(rest.FirstOrDefault(".")), errors = @"(\w+(?:Exception|Error))";
Dictionary<string, List<(string Path, int Line, string Note)>> found = new()
{
    ["initializer block never runs"] = [], ["rethrow loses the stack trace"] = [], ["an Error is caught as any exception"] = [],
    ["labeled jump became a plain jump"] = [], ["a stand-in is caught that nothing throws"] = [],
};
Dictionary<string, string> texts = [];
foreach (string project in Modules.Projects.Values.Append("Lucene.Support"))
{
    foreach (string path in Directory.EnumerateFiles(Path.Combine(checkout, project), "*.cs", SearchOption.AllDirectories))
    {
        if (!path.Split(Path.DirectorySeparatorChar).Any(folder => folder is "obj" or "bin")) texts[path] = File.ReadAllText(path);
    }
}

foreach ((string module, string project) in Modules.Projects)
{
    string root = Path.Combine(checkout, project) + Path.DirectorySeparatorChar;
    ILookup<string, string> twins = texts.Keys.Where(path => path.StartsWith(root)).ToLookup(path => Key(path, folder => folder));
    foreach (string path in twins.SelectMany(same => same)) CheckAlone(path, texts[path]);
    foreach (string path in Directory.EnumerateFiles(Path.Combine(java, "lucene", module, "src/java"), "*.java", SearchOption.AllDirectories))
    {
        string code = Regex.Replace(File.ReadAllText(path), @"/\*[\s\S]*?\*/|//.*", "");
        int jumps = Regex.Count(code, @"\b(?:break|continue)\s+([A-Za-z_]\w*)\s*;");
        int all = Regex.Count(code, @"catch \((?:final )?Error \w+\)|\binstanceof Error\b");
        foreach (string twin in twins[Key(path, Modules.Package)])
        {
            int bad = Regex.Count(texts[twin], @"IsBad\(\)"), gotos = Regex.Count(texts[twin], @"\bgoto (?!case|default)\w+");
            if (bad < all) found["an Error is caught as any exception"].Add((twin, 0, $"Java has {all}, C# has {bad} IsBad"));
            if (gotos < jumps) found["labeled jump became a plain jump"].Add((twin, 0, $"Java has {jumps}, C# has {gotos} goto"));
        }
    }
}

CheckCatches();
foreach ((string kind, var places) in found)
{
    Console.WriteLine($"== {kind}: {places.Count}");
    foreach ((string path, int line, string note) in places.Order())
        Console.WriteLine($"{Path.GetRelativePath(checkout, path).Replace('\\', '/')}:{line} {note}");
}

static string Key(string path, Func<string, string> ours) =>
    $"{ours(Path.GetFileName(Path.GetDirectoryName(path))!)}/{Path.GetFileNameWithoutExtension(path)}".ToLowerInvariant();

static int LineAt(string text, int index) => text.AsSpan(..index).Count('\n') + 1;

// What shows in the C# alone
void CheckAlone(string path, string text)
{
    foreach (Match match in Regex.Matches(text, @"^[ \t]+(?:private )?(Anonymous\w+)\(\)\r?\n[ \t]+\{\r?\n(?=[ \t]+[^\s}])", RegexOptions.Multiline))
    {
        string name = match.Groups[1].Value;
        MatchCollection others = Regex.Matches(text, $@"(?:public|internal) {name}\([^)]+\)[^{{]*");
        if (others.Count > 0 && !others.Any(other => Regex.IsMatch(other.Value, @":\s*this\(\)")))
            found["initializer block never runs"].Add((path, LineAt(text, match.Index), name));
    }

    foreach (Match match in Regex.Matches(text, @"catch \([\w.]+ (\w+)\)\s*\{(?:(?!catch|\bfinally\b)[\s\S]){0,400}?\bthrow \1;"))
        found["rethrow loses the stack trace"].Add((path, LineAt(text, match.Index + match.Length), $"throw {match.Groups[1].Value};"));
}

// Exceptions of Lucene.Support that some catch waits for and nothing throws, because .NET has one of its own
void CheckCatches()
{
    Dictionary<string, string> code = texts.ToDictionary(entry => entry.Key, entry => Regex.Replace(entry.Value, "//.*", "")), parents = [];
    foreach (Match match in code.Values.SelectMany(text => Regex.Matches(text, $@"class {errors}\s*:\s*(?:[\w.]+\.)?(\w+)")))
        parents[match.Groups[1].Value] = match.Groups[2].Value;
    HashSet<string> thrown = [];
    foreach (Match match in code.Values.SelectMany(text => Regex.Matches(text, $@"\bnew (?:[\w.]+\.)?{errors}\s*\(")))
    {
        for (string? name = match.Groups[1].Value; name != null && parents.ContainsKey(name) && thrown.Add(name);) name = parents.GetValueOrDefault(name);
    }

    foreach ((string path, string text) in code)
    {
        foreach (Match match in Regex.Matches(text, $@"catch \((?:[\w.]+\.)?{errors}\b"))
        {
            string name = match.Groups[1].Value;
            if (parents.ContainsKey(name) && !thrown.Contains(name) && !harmless.Contains(name))
                found["a stand-in is caught that nothing throws"].Add((path, LineAt(text, match.Index), name));
        }
    }
}
