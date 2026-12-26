#!/usr/bin/env dotnet
#:include shared/Tool.cs
#:include shared/Modules.cs
#:include shared/Java.cs
#:include shared/Names.cs
#:include shared/Comments.cs
#:include shared/Translator.cs

// Translates a whole Java module from a pinned commit into its C# project using java2cs's Translator.
//
// usage: dotnet tools/port/port-module.cs <lucene checkout> <commit> <module> [--main | --test] [--exclude <regex>]...
//
// Seeds Translator with interfaces declared across the module and emits mapped Lucene usings plus the usual
// System usings (run tools/port/tidy.cs afterward to prune unused usings and format whitespace).

using System.Text;
using System.Text.RegularExpressions;

if (args.Length < 3) throw Usage();
string lucene = args[0], commit = args[1], module = args[2];
if (!Modules.Projects.TryGetValue(module, out string? mainProject)) throw Stop($"unknown module: {module} (add it to tools/port/shared/Modules.cs)");

bool doMain = false, doTest = false;
List<Regex> excludes = [];
for (int i = 3; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--main": doMain = true; break;
        case "--test": doTest = true; break;
        case "--exclude" when i + 1 < args.Length: excludes.Add(new Regex(args[++i])); break;
        default: throw Usage();
    }
}
if (!doMain && !doTest) doMain = true;

List<(string SrcDir, string Project)> targets = [];
if (doMain) targets.Add(($"lucene/{module}/src/java", mainProject));
if (doTest) targets.Add(($"lucene/{module}/src/test", "Lucene.Tests" + mainProject["Lucene".Length..]));

Names library = Names.Load();
List<(string JavaPath, string TargetPath, string Namespace, string Source)> files = [];
HashSet<string> moduleInterfaces = new(StringComparer.Ordinal);
Regex topInterfaceRx = new(@"(?m)^(?:public |protected |private |static |sealed |non-sealed |abstract |strictfp )*interface\s+(\w+)");
Regex importRx = new(@"(?m)^import\s+(static\s+)?org\.apache\.lucene\.([\w.*]+);");
Regex rootPkgRx = new(@"^lucene/[^/]+/src/(?:java|test)/org/apache/lucene/(.+)/[^/]+\.java$");
string projectSuffix = mainProject["Lucene.".Length..];
string rootNamespaceBase = mainProject.Replace("QueryParser", "QueryParsers");

foreach (var (srcDir, project) in targets)
{
    string listed = Git("-C", lucene, "ls-tree", "-r", "--name-only", commit, srcDir);
    foreach (string javaPath in Lines(listed))
    {
        if (!javaPath.EndsWith(".java", StringComparison.Ordinal)) continue;
        string fileName = Path.GetFileName(javaPath);
        if (fileName is "module-info.java" or "package-info.java") continue;
        if (excludes.Any(rx => rx.IsMatch(javaPath))) continue;

        Match pkgMatch = rootPkgRx.Match(javaPath);
        if (!pkgMatch.Success) continue;
        string[] rawSegs = pkgMatch.Groups[1].Value.Split('/');
        int skip = rawSegs.Length > 0 && Modules.Package(rawSegs[0]).Equals(projectSuffix, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        string[] subSegs = [.. rawSegs.Skip(skip).Select(Modules.Package)];
        string csName = Path.GetFileNameWithoutExtension(javaPath) + ".cs";
        string targetPath = string.Join('/', [project, .. subSegs, csName]);
        string space = string.Join('.', [rootNamespaceBase, .. subSegs]);
        string source = Git("-C", lucene, "show", $"{commit}:{javaPath}").Replace("\r\n", "\n");
        files.Add((javaPath, targetPath, space, source));

        foreach (Match m in topInterfaceRx.Matches(source))
        {
            string iface = m.Groups[1].Value;
            moduleInterfaces.Add(iface);
            if (!(iface.Length > 1 && iface[0] == 'I' && char.IsUpper(iface[1]))) moduleInterfaces.Add("I" + iface);
        }
    }
}

string[] usualUsings =
[
    "System", "System.Collections.Concurrent", "System.Collections.Generic", "System.Collections.ObjectModel",
    "System.Diagnostics", "System.Globalization", "System.Linq", "System.Numerics", "System.Text",
    "System.Text.RegularExpressions", "System.Threading", "System.Threading.Tasks",
];

Translator translator = new() { Library = library };
translator.Existing.UnionWith(library.Interfaces);
translator.Existing.UnionWith(library.InterfaceJavaNames);
translator.Existing.UnionWith(moduleInterfaces);
translator.Plain.UnionWith(library.WildcardTypes.Keys);

int ok = 0, failed = 0;
foreach (var (javaPath, targetPath, space, source) in files)
{
    HashSet<string> localClasses = [.. Regex.Matches(source, @"(?m)^[ \t]*(?:public |protected |private |static |sealed |non-sealed |abstract |final |strictfp )*class\s+(\w+)").Select(cm => cm.Groups[1].Value)];
    translator.Interfaces.Clear();
    translator.Interfaces.UnionWith(library.Interfaces);
    translator.Interfaces.UnionWith(library.InterfaceJavaNames);
    translator.Interfaces.UnionWith(moduleInterfaces);
    foreach (string lc in localClasses) translator.Interfaces.Remove(lc);
    foreach (Match im in Regex.Matches(source, @"(?m)^[ \t]*(?:public |protected |private |static |sealed |non-sealed |abstract |final |strictfp )*interface\s+(\w+)")) translator.Interfaces.Add(im.Groups[1].Value);

    SortedSet<string> usings = new(StringComparer.Ordinal);
    SortedSet<string> staticUsings = new(StringComparer.Ordinal);
    SortedSet<string> aliasUsings = new(StringComparer.Ordinal);
    foreach (string u in usualUsings) usings.Add(u);
    foreach (Match m in importRx.Matches(source))
    {
        bool isStatic = m.Groups[1].Success;
        string[] parts = m.Groups[2].Value.Split('.');
        if (isStatic && parts.Length >= 3)
        {
            List<string> nsParts = [];
            int i = 0;
            while (i < parts.Length - 2 && !char.IsUpper(parts[i][0])) nsParts.Add(Modules.Package(parts[i++]));
            List<string> typeParts = [.. parts.Skip(i).SkipLast(1)];
            if (typeParts.Count >= 2 && Names.MovedNestedType(typeParts[^2], typeParts[^1]) is { } movedStatic)
                typeParts = [.. typeParts.SkipLast(2), .. movedStatic.Split('.')];
            if (nsParts.Count > 0 && typeParts.Count > 0) staticUsings.Add("Lucene." + string.Join('.', nsParts.Concat(typeParts)));
        }
        else if (!isStatic && parts.Length >= 2)
        {
            List<string> nsParts = [];
            int i = 0;
            for (; i < parts.Length - 1; i++)
            {
                if (parts[i] == "*" || char.IsUpper(parts[i][0])) break;
                nsParts.Add(Modules.Package(parts[i]));
            }
            if (nsParts.Count > 0)
            {
                string ns = "Lucene." + string.Join('.', nsParts);
                if (ns != space) usings.Add(ns);
                if (i < parts.Length - 1 && parts[i] != "*" && char.IsUpper(parts[i][0]) && parts[^1] != "*")
                {
                    string outer = parts[i], inner = parts[^1];
                    if (Names.MovedNestedType(outer, inner) is null && !localClasses.Contains(outer))
                        aliasUsings.Add($"{inner} = {ns}.{string.Join('.', parts.Skip(i))}");
                }
            }
        }
    }

    string body;
    try
    {
        body = translator.Translate(source, level: 0, target: "", reserveAnonymous: false).TrimEnd('\n');
        ok++;
    }
    catch (Exception error)
    {
        failed++;
        Console.Error.WriteLine($"FAIL {javaPath}: {error.Message}");
        body = $"// TODO: failed to translate from {javaPath}: {error.Message}\n";
    }

    StringBuilder sb = new();
    foreach (string u in usings) sb.Append("using ").Append(u).Append(";\n");
    foreach (string su in staticUsings) sb.Append("using static ").Append(su).Append(";\n");
    foreach (string au in aliasUsings) sb.Append("using ").Append(au).Append(";\n");
    sb.Append('\n').Append("namespace ").Append(space).Append(";\n\n").Append(body).Append('\n');

    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(targetPath))!);
    File.WriteAllText(targetPath, sb.ToString(), new UTF8Encoding(false));
}

Console.WriteLine($"{module}: {ok} translated, {failed} failed ({files.Count} total)");
return failed == 0 ? 0 : 1;
