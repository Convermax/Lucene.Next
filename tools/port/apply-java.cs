#!/usr/bin/env dotnet
#:include shared/Tool.cs
#:include shared/Modules.cs
#:include shared/Twins.cs
#:include shared/Java.cs
#:include shared/Names.cs
#:include shared/Comments.cs
#:include shared/Translator.cs
#:include shared/SequenceMatcher.cs

// Puts the changes of a Java commit into the C# files.
//
// Translates each Java file before and after the commit in the same way (java2cs.cs), so that the difference is a patch in C#, and
// applies it where our file has the same lines, apart from blanks, brackets and type arguments. Writes the files and prints what
// it could not place, with the old lines, the new ones and ours. It saves the typing, not the reading: compare `git diff` with the
// Java, then the compiler and the tests.
//
// usage: dotnet tools/port/apply-java.cs <lucene checkout> <commit or a..b> [part of a path]...      from the root of this checkout

using System.Text;
using System.Text.RegularExpressions;

if (args is not [var java, var commits, .. var filters]) throw Usage();
Twins twins = new();
Names library = Names.Load();
Translator translator = new() { Library = library };
translator.Existing.UnionWith(library.Interfaces);
translator.Existing.UnionWith(library.InterfaceJavaNames);
translator.Plain.UnionWith(library.WildcardTypes.Keys);
var (start, commit) = commits.Contains("..") ? Range(commits) : (commits + "^", commits); // a..b: what came of several commits
OrderedDictionary<string, string> fresh = []; // the new files, each with its Java

string[] changed = Lines(Git("-C", java, "diff", "--name-status", "-M", start, commit));
foreach (string change in changed.OrderBy(line => line[0] != 'A'))
{
    if (change[0] != 'A' && fresh.Count > 0) ImportIntoNewFiles();
    string[] cells = change.Split('\t');
    string status = cells[0], old = cells[1], path = cells.Length > 2 ? cells[2] : old;
    bool filteredOut = filters.Length > 0 && !filters.Any(part => path.Contains(part));
    if (!path.EndsWith(".java") || filteredOut) continue;
    if (Twins.Project(path) is null || Path.GetFileName(path) is "module-info.java" or "package-info.java")
    {
        Print($"--   not ported here: {path}");
        continue;
    }

    if (status == "D")
    {
        Print($"{path}\n     deleted in Java; ours: {string.Join(", ", twins.Of(old))}");
        continue;
    }

    string text = Show(commit, path);
    translator.Interfaces.Clear();
    translator.Interfaces.UnionWith(library.Interfaces.Except(Captures(text, @"\bclass (\w+)")));
    translator.Interfaces.UnionWith(library.InterfaceJavaNames.Except(Captures(text, @"\bclass (\w+)")));
    translator.Interfaces.UnionWith(Captures(text, @"\binterface (\w+)"));
    if (status == "A")
    {
        List<string> after;
        try
        {
            after = Translate(text, "");
        }
        catch (Exception error)
        {
            Print(Cut($"{path}\n     cannot be translated: {error.Message}", 300));
            continue;
        }

        Add(path, after);
    }
    else Change(path, old, text);
}

ImportIntoNewFiles();

string Show(string revision, string path) => Git("-C", java, "show", $"{revision}:{path}");

List<string> Translate(string source, string target) => [.. translator.Translate(source, level: 0, target: target, reserveAnonymous: false).TrimEnd('\n').Split('\n')];

void Add(string path, List<string> after)
{
    var (target, space, sibling) = twins.Home(path);
    string like = Text(sibling);
    Match first = Regex.Match(like, "(?m)^namespace ");
    if (!first.Success) throw new InvalidDataException($"{sibling} has no namespace");
    Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(target))!);
    File.WriteAllText(target, like[..first.Index] + $"namespace {space};\n\n" + string.Join('\n', after) + "\n");
    Print($"{target}\n     new, {after.Count} lines");
    fresh[target] = Show(commit, path);
    twins.Of(path).Add(target);
}

// the using lines of the new files, once all of them are there
void ImportIntoNewFiles()
{
    foreach (var (target, source) in fresh)
    {
        List<string> lines = [.. Text(target).Split('\n')];
        Imports.Add("", source, lines, twins);
        File.WriteAllText(target, string.Join('\n', lines));
    }

    fresh.Clear();
}

void Change(string path, string old, string commitText)
{
    List<string> targets = twins.Of(old);
    if (targets.Count == 0)
    {
        Print($"--   not here: {path}");
        return;
    }

    foreach (string target in targets)
    {
        string raw = Encoding.UTF8.GetString(File.ReadAllBytes(target));
        string mark = raw.StartsWith('\uFEFF') ? "\uFEFF" : "", end = raw.Contains("\r\n") ? "\r\n" : "\n";
        string oursText = raw[mark.Length..].Replace("\r\n", "\n");
        List<string> ours = [.. oursText.Split('\n')];
        List<string> after;
        try
        {
            after = Translate(commitText, oursText);
        }
        catch (Exception error)
        {
            Print(Cut($"{path}\n     cannot be translated: {error.Message}", 300));
            return;
        }

        List<string> before = Anonymous.Rename(Spelling.Like(Translate(Show(start, old), oursText), ours), ours);
        List<string> wanted = Anonymous.Rename(Spelling.Like(after, ours), before, Anonymous.Blocks(ours).Keys);
        Merger merger = new(ours, before, wanted);
        merger.Run();
        Imports.Add(Show(start, old), Show(commit, path), merger.Lines, twins);
        File.WriteAllBytes(target, Encoding.UTF8.GetBytes(mark + string.Join(end, merger.Lines)));
        Report(target, merger.Done, merger.Left);
    }
}

void Report(string target, int done, List<Unplaced> unplaced)
{
    List<Unplaced> comments = [.. unplaced.Where(u => u.Was.Concat(u.Now).All(line => line.TrimStart() is ['/', '/', ..] or ['(', ..]))];
    List<Unplaced> left = [.. unplaced.Where(u => !comments.Contains(u))];
    string missing = comments.Count > 0 ? $", {comments.Count} in comments that ours does not have" : "";
    Print($"{target}\n     {done} changes in, {left.Count} by hand{missing}");
    left.AddRange(comments.Where(u => u.Ours.Count > 0 && u.Ours[0].TrimStart().StartsWith("//")));
    foreach (var (at, was, now, mine) in left)
    {
        IEnumerable<string> shown = new[] { ('-', was), ('+', now), ('=', mine) }.SelectMany(part =>
        {
            var (sign, lines) = part;
            IEnumerable<string> some = lines.Count > 14 ? [.. lines.Take(14), $".. {lines.Count - 14} more"] : lines;
            return some.Select(line => $"        {sign} {line.Trim()}");
        });
        Print(string.Join('\n', [$"     line {at}", .. shown]));
    }
}

static void Print(string text) => Console.WriteLine(text.Replace("\n", Environment.NewLine));

static string Text(string file) => File.ReadAllText(file).Replace("\r\n", "\n");

static IEnumerable<string> Captures(string text, string pattern) => Regex.Matches(text, pattern).Select(match => match.Groups[1].Value);

static (string, string) Range(string commits) => commits.Split("..") is [var from, var to] ? (from, to) : throw Usage();

/// <summary>The first characters of a text, counted as code points.</summary>
static string Cut(string text, int length) => string.Concat(text.EnumerateRunes().Take(length));

/// <summary>A change that found no place: where to look, the old lines, the new ones and ours.</summary>
sealed record Unplaced(int At, List<string> Was, List<string> Now, List<string> Ours);

/// <summary>A line with text: the places of its first and last line, and the text. An array written over several lines is one.</summary>
readonly record struct Logical(int First, int Last, string Text);

/// <summary>A class around a place: its name, the line that names it and how many braces are open inside it.</summary>
readonly record struct Enclosing(string Name, int Line, int Depth);

/// <summary>The text of a line.</summary>
static partial class Line
{
    public static int Depth(string line) => line.Length - line.TrimStart().Length;

    public static string Indented(int depth, string text) => new string(' ', Math.Max(0, depth)) + text;

    /// <summary>A line moved in or out, empty when it has no text.</summary>
    public static string Moved(string line, int by) => line.Trim() != "" ? Indented(Depth(line) + by, line.Trim()) : "";

    public static bool IsComment(string line) => line.TrimStart().StartsWith("//");

    /// <summary>A comment or an attribute, which is about what follows.</summary>
    public static bool IsAbout(string line) => IsComment(line) || line.TrimStart().StartsWith('[');

    [GeneratedRegex(@"\s*(//.*|/\*.*?\*/)\s*$")]
    private static partial Regex Remark { get; }

    public static string WithoutRemark(string line) => Remark.Replace(line, "");

    /// <summary>The start of a member.</summary>
    [GeneratedRegex(@"^\s*(///|\[|public|internal|protected|private)")]
    public static partial Regex Member { get; }
}

/// <summary>The anonymous classes, which the translator numbers in its own way.</summary>
static partial class Anonymous
{
    [GeneratedRegex(@"\bAnonymous[A-Za-z]\w*")]
    private static partial Regex Name { get; }

    [GeneratedRegex(@"^(\s*)private sealed class (Anonymous\w+)")]
    private static partial Regex ClassLine { get; }

    /// <summary>The anonymous classes of a text: name to its lines as keys, without the names.</summary>
    public static OrderedDictionary<string, Dictionary<string, int>> Blocks(List<string> lines)
    {
        OrderedDictionary<string, Dictionary<string, int>> found = [];
        for (int i = 0; i < lines.Count; i++)
        {
            Match head = ClassLine.Match(lines[i]);
            if (!head.Success) continue;
            string close = head.Groups[1].Value + "}";
            int end = lines.FindIndex(i + 1, line => line.StartsWith(close));
            if (end < 0) end = lines.Count;
            found[head.Groups[2].Value] = lines.Take(end).Skip(i + 1).Select(line => Merger.Key(Name.Replace(line, "")))
                .Where(key => key != "").CountBy(key => key).ToDictionary();
        }

        return found;
    }

    private static string Stem(string name) => Regex.Replace(name, @"\d+$", "");

    [GeneratedRegex(@"^(\s*)[^=(/]*\b(?:class|interface|enum|struct) (\w+)")]
    private static partial Regex TypeLine { get; }

    [GeneratedRegex(@"^\s*(?:(?:public|protected|internal|private|static|virtual|override|sealed|abstract|readonly|async|unsafe) )+.*?(\w+)(?:\(| =|;)")]
    private static partial Regex MemberLine { get; }

    [GeneratedRegex(@"\bnew (Anonymous\w+)")]
    private static partial Regex Creation { get; }

    /// <summary>Where a text creates its anonymous classes: stem, the class and the method, how many of its kind stand before it there.</summary>
    private static OrderedDictionary<string, (string Stem, string Around, string Member, int Before)> Places(List<string> lines)
    {
        OrderedDictionary<string, (string, string, string, int)> found = [];
        Dictionary<(string, string, string), int> seen = [];
        string member = "";
        List<(int Depth, string Name)> inside = [];
        foreach (string line in lines)
        {
            Match type = TypeLine.Match(line);
            if (type.Success && !type.Groups[2].Value.StartsWith("Anonymous"))
            {
                int depth = type.Groups[1].Length;
                inside = [.. inside.Where(c => c.Depth < depth), (depth, type.Groups[2].Value)];
            }

            Match declaration = MemberLine.Match(line);
            if (declaration.Success && !line.Contains("private sealed class Anonymous"))
            {
                string head = line.Split(" = ")[0];
                member = head.Contains('(') ? declaration.Groups[1].Value : head.Split(default(char[]), StringSplitOptions.RemoveEmptyEntries)[^1];
            }

            foreach (Match creation in Creation.Matches(line))
            {
                string name = creation.Groups[1].Value;
                if (found.ContainsKey(name)) continue;
                string around = string.Join('.', inside.Where(c => c.Depth < Line.Depth(line)).Select(c => c.Name));
                var kind = (Stem(name), around, member);
                int before = seen.GetValueOrDefault(kind);
                found[name] = (kind.Item1, around, member, before);
                seen[kind] = before + 1;
            }
        }

        return found;
    }

    /// <summary>Gives the anonymous classes of a text the names that the same ones have in another: those in the same method first.</summary>
    public static List<string> Rename(List<string> lines, List<string> like, ICollection<string>? avoid = null)
    {
        var mine = Blocks(lines);
        var theirs = Blocks(like);
        Dictionary<string, string> names = [];
        var at = Places(like).ToDictionary(e => e.Value, e => e.Key);
        foreach (var (name, place) in Places(lines))
        {
            if (at.TryGetValue(place, out string? same)) names[name] = same;
        }

        List<(double Score, int Distance, string Mine, string Theirs)> pairs = [];
        foreach (var (a, x, i) in mine.Select((e, i) => (e.Key, e.Value, i)))
        {
            foreach (var (b, y, j) in theirs.Select((e, j) => (e.Key, e.Value, j)))
            {
                string one = Stem(a).ToLowerInvariant(), other = Stem(b).ToLowerInvariant();
                bool related = other.Contains(one) || one.Contains(other);
                if (names.ContainsKey(a) || names.ContainsValue(b) || !related) continue;
                int shared = x.Sum(line => Math.Min(line.Value, y.GetValueOrDefault(line.Key)));
                int all = x.Keys.Union(y.Keys).Sum(line => Math.Max(x.GetValueOrDefault(line), y.GetValueOrDefault(line)));
                pairs.Add((-(double)shared / Math.Max(1, all), Math.Abs(i - j), a, b));
            }
        }

        var best = pairs.OrderBy(p => p.Score).ThenBy(p => p.Distance)
            .ThenBy(p => p.Mine).ThenBy(p => p.Theirs);
        foreach (var (score, _, a, b) in best)
        {
            if (!names.ContainsKey(a) && !names.ContainsValue(b) && score < -0.5) names[a] = b;
        }

        HashSet<string> taken = [.. theirs.Keys, .. avoid ?? [], .. names.Values];
        foreach (string a in mine.Keys)
        {
            if (names.ContainsKey(a)) continue;
            names[a] = Enumerable.Range(1, 999).Select(k => Stem(a) + k).Prepend(a).First(n => !taken.Contains(n));
            taken.Add(names[a]);
        }

        return [.. lines.Select(line => Name.Replace(line, match => names.GetValueOrDefault(match.Value, match.Value)))];
    }

    [GeneratedRegex(@"^(.*\b(class|new) Anonymous\w+\()(.*?)(\)(?: : .*|;|\)+;?.*)?)$")]
    private static partial Regex Capture { get; }

    /// <summary>
    /// An anonymous class that captures more, or less, than before: its head and the place that makes it, where ours may have an order of its own.
    /// </summary>
    public static string? Captured(string was, string now, string ours)
    {
        Match before = Capture.Match(was), after = Capture.Match(now), mine = Capture.Match(ours);
        if (!before.Success || !after.Success || !mine.Success || before.Groups[2].Value != after.Groups[2].Value) return null;
        bool declaration = before.Groups[2].Value == "class";
        string NameOf(string parameter) => declaration ? parameter.Split(default(char[]), StringSplitOptions.RemoveEmptyEntries)[^1] : parameter;
        bool Unbalanced(Match match) => match.Groups[3].Value.Count(c => c == '(') != match.Groups[3].Value.Count(c => c == ')');
        if (Unbalanced(before) || Unbalanced(after) || Unbalanced(mine) || before.Groups[4].Value != after.Groups[4].Value) return null;
        List<string> old = Split(before.Groups[3].Value), wanted = Split(after.Groups[3].Value);
        List<string> oldNames = [.. old.Select(NameOf)], wantedNames = [.. wanted.Select(NameOf)];
        IEnumerable<string> kept = Split(mine.Groups[3].Value).Where(p => !oldNames.Contains(NameOf(p)) || wantedNames.Contains(NameOf(p)));
        IEnumerable<string> added = wanted.Where(p => !oldNames.Contains(NameOf(p)));
        return mine.Groups[1].Value + string.Join(", ", [.. kept, .. added]) + mine.Groups[4].Value;
    }

    /// <summary>The parts of a list, split at the commas that are not inside brackets.</summary>
    private static List<string> Split(string list)
    {
        List<string> parts = [""];
        int depth = 0;
        foreach (char c in list)
        {
            depth += c is '(' or '<' or '[' ? 1 : c is ')' or '>' or ']' ? -1 : 0;
            if (c == ',' && depth == 0) parts.Add("");
            else parts[^1] += c;
        }

        return [.. parts.Select(part => part.Trim()).Where(part => part != "")];
    }

    /// <summary>[(type, name)] of a parameter list; one without a type has one part only, and nobody may ask for its name.</summary>
    private static List<string[]> Parameters(string list) =>
        [.. Split(list, "<([", ">)]").Select(part => part.LastIndexOf(' ') is var space and >= 0 ? new[] { part[..space], part[(space + 1)..] } : [part])];

    private static IEnumerable<string> Split(string list, string open, string close)
    {
        string part = "";
        int depth = 0;
        foreach (char c in list + ",")
        {
            depth += open.Contains(c) ? 1 : close.Contains(c) ? -1 : 0;
            if (c != ',' || depth != 0)
            {
                part += c;
                continue;
            }

            if (part.Trim() != "") yield return part.Trim();
            part = "";
        }
    }

    [GeneratedRegex(@"^\s*private sealed class (Anonymous\w+)\((.*?)\) : ")]
    private static partial Regex ClassWithParameters { get; }

    /// <summary>Gives an anonymous class of ours, which keeps what it captures in fields, the parameters it needs now.</summary>
    public static bool Recapture(List<string> lines, string was, string now)
    {
        Match before = ClassWithParameters.Match(was), after = ClassWithParameters.Match(now);
        if (!before.Success || !after.Success) return false;
        List<string[]> old = Parameters(before.Groups[2].Value), wanted = Parameters(after.Groups[2].Value);
        string name = before.Groups[1].Value;
        int start = lines.FindIndex(line => Regex.IsMatch(line, $@"\bclass {name}\b"));
        if (start < 0 || ClassWithParameters.IsMatch(lines[start])) return false;
        string pad = lines[start][..Line.Depth(lines[start])];
        int end = Next(lines, start, lines.Count, line => line.StartsWith(pad + "}"));
        int maker = lines.FindIndex(start, end - start, line => Regex.IsMatch(line, $@"^\s*public {name}\("));
        List<string> oldNames = [.. old.Select(p => p[1])], wantedNames = [.. wanted.Select(p => p[1])];
        List<string> gone = [.. oldNames.Except(wantedNames)];
        List<string[]> added = [.. wanted.Where(p => !oldNames.Contains(p[1]))];
        if (maker < 0)
        {
            lines.InsertRange(end,
            [
                "", .. added.Select(p => $"{pad}    private readonly {p[0]} {p[1]};"),
                $"{pad}    public {name}({string.Join(", ", added.Select(p => $"{p[0]} {p[1]}"))})", pad + "    {",
                .. added.Select(p => $"{pad}        this.{p[1]} = {p[1]};"), pad + "    }",
            ]);
            return true;
        }

        int brace = Next(lines, maker, end, line => line.Trim() == "{");
        if (brace > maker + 1)
        {
            // a head over several lines, with a stray comment in it
            static string Bare(string line) => Regex.Replace(line, @"\s*//.*", "");
            string head = string.Join(' ', lines.Take(brace).Skip(maker + 1).Select(line => Bare(line).Trim()).Prepend(Bare(lines[maker])));
            lines.RemoveRange(maker, brace - maker);
            lines.Insert(maker, head);
            end -= brace - maker - 1;
        }

        Match constructor = Regex.Match(lines[maker], $@"^(\s*public {name}\()(.*?)(\)(?: : base\(.*\))?)$");
        if (!constructor.Success) throw new InvalidDataException($"a constructor in an unknown shape: {lines[maker]}");
        List<string[]> have = [.. Parameters(constructor.Groups[2].Value).Where(p => !gone.Contains(p[1]))];
        foreach (string[] parameter in added)
        {
            string type = parameter[0], field = parameter[1];
            string? previous = wantedNames.Take(wantedNames.IndexOf(field)).Reverse().FirstOrDefault(n => have.Any(p => p[1] == n));
            have.Insert(previous is null ? 0 : have.FindIndex(p => p[1] == previous) + 1, parameter);
            int at = previous is null ? -1 : lines.FindIndex(maker, end - maker, line => Regex.IsMatch(line, $@"^\s*this\.{Regex.Escape(previous)} = "));
            if (at < 0) at = maker + 1;
            lines.Insert(Math.Min(at + 1, lines.Count), $"{pad}        this.{field} = {field};");
            lines.Insert(maker, $"{pad}    private readonly {type} {field};");
            maker++;
            end += 2;
        }

        lines[maker] = constructor.Groups[1].Value + string.Join(", ", have.Select(p => $"{p[0]} {p[1]}")) + constructor.Groups[3].Value;
        foreach (string field in gone)
        {
            string use = $@"^\s*(private readonly \S.* {Regex.Escape(field)};|this\.{Regex.Escape(field)} = {Regex.Escape(field)};)$";
            for (int i = end; i > start; i--)
            {
                if (Regex.IsMatch(lines[i], use)) lines.RemoveAt(i);
            }
        }

        return true;
    }

    private static int Next(List<string> lines, int from, int to, Predicate<string> wanted)
    {
        int at = lines.FindIndex(from, to - from, wanted);
        return at >= 0 ? at : throw new InvalidDataException($"the end of the class at line {from + 1} is not there");
    }
}

/// <summary>Puts the difference between two texts into a third, which is ours.</summary>
sealed partial class Merger(List<string> ours, List<string> before, List<string> after)
{
    private readonly List<Logical> old = Join(before), mine = Join(ours), wanted = Join(after);
    private readonly Dictionary<int, int> where = []; // line of the old text to line of ours
    private string[] oldKeys = [], myKeys = [];

    public List<string> Lines { get; } = [.. ours];

    public List<Unplaced> Left { get; } = [];

    public int Done { get; private set; }

    public void Run()
    {
        oldKeys = [.. old.Select(line => Key(line.Text))];
        myKeys = [.. mine.Select(line => Key(line.Text))];
        MatchLines();
        List<string> oldTexts = [.. old.Select(Exact)], wantedTexts = [.. wanted.Select(Exact)];
        List<Opcode> changes = [.. new SequenceMatcher<string>(oldTexts, wantedTexts).Opcodes().SelectMany(change => Finer(change, oldTexts, wantedTexts))];
        MoveWhatStays(changes);
        foreach (Opcode change in Enumerable.Reverse(changes))
        {
            if (change.Tag != Edit.Equal) Apply(change);
        }

        CloseGaps();
        Left.Reverse();
    }

    [GeneratedRegex(@"[^\p{L}\p{N}_]+")]
    private static partial Regex NotWord { get; }

    [GeneratedRegex(@"\bthis\.")]
    private static partial Regex This { get; }

    [GeneratedRegex(@"\s//.*")]
    private static partial Regex Trailing { get; }

    [GeneratedRegex(@"\bnew \w+\[\]")]
    private static partial Regex TypedArray { get; }

    [GeneratedRegex(@"\b(?:Lucene|System)\.(?:[A-Z]\w*\.)+")]
    private static partial Regex Namespace { get; }

    [GeneratedRegex(@"<[^<>()]*>")]
    private static partial Regex TypeArguments { get; }

    [GeneratedRegex(@"[\s()@]+|(?<=\d)[_F](?=\W|\d|$)|\b(this|internal|virtual|sealed)\b")]
    private static partial Regex Noise { get; }

    /// <summary>What two spellings of the same line have in common.</summary>
    public static string Key(string line)
    {
        line = line.Trim();
        if (line.StartsWith("//")) return NotWord.Replace(line, "").ToLowerInvariant();
        line = This.Replace(Trailing.Replace(line, ""), "");
        line = Namespace.Replace(TypedArray.Replace(line, "new[]"), "");
        while (TypeArguments.IsMatch(line)) line = TypeArguments.Replace(line, "");
        return Noise.Replace(line, "").ToLowerInvariant();
    }

    /// <summary>The lines with text.</summary>
    private static List<Logical> Join(List<string> lines)
    {
        List<Logical> found = [];
        for (int i = 0; i < lines.Count; i++)
        {
            int first = i;
            string line = lines[i];
            if (line.TrimEnd().EndsWith("[]") && i + 1 < lines.Count && lines[i + 1].Trim() == "{")
            {
                string close = line[..Line.Depth(line)] + "}";
                int end = lines.FindIndex(Math.Min(i + 2, lines.Count), l => l.StartsWith(close));
                if (end >= 0) i = end;
            }

            if (line.Trim() != "") found.Add(new(first, i, string.Join(' ', lines.Take(i + 1).Skip(first + 1).Select(l => l.Trim()).Prepend(line))));
        }

        return found;
    }

    /// <summary>How much two lines resemble each other, 0 to 1; giant lines, the tables of generated code, only when they are equal.</summary>
    private static double Alike(string a, string b)
    {
        if (a == b) return 1;
        Rune[] x = [.. a.EnumerateRunes()], y = [.. b.EnumerateRunes()];
        if (Math.Max(x.Length, y.Length) > 2000 || Math.Min(x.Length, y.Length) * 3 < Math.Max(x.Length, y.Length)) return 0;
        SequenceMatcher<Rune> matcher = new(x, y);
        return matcher.QuickRatio() > 0.55 ? matcher.Ratio() : 0;
    }

    /// <summary>Splits a replacement of a few lines by more or fewer into the lines that resemble each other and the rest.</summary>
    private static List<Opcode> Finer(Opcode change, List<string> was, List<string> now)
    {
        var (tag, a, b, c, d) = change;
        if (tag != Edit.Replace || b - a == d - c || (b - a) * (d - c) > 2000) return [change];
        double best = -1;
        int i = a, j = c;
        for (int x = a; x < b; x++)
        {
            for (int y = c; y < d; y++)
            {
                double alike = Alike(was[x], now[y]);
                if (alike > best) (best, i, j) = (alike, x, y);
            }
        }

        if (best < 0.6) return [change];
        List<Opcode> Rest(int a, int b, int c, int d) =>
            a == b && c == d ? [] : Finer(new(a < b && c < d ? Edit.Replace : a < b ? Edit.Delete : Edit.Insert, a, b, c, d), was, now);
        return [.. Rest(a, i, c, j), new(Edit.Replace, i, i + 1, j, j + 1), .. Rest(i + 1, b, j + 1, d)];
    }

    /// <summary>Which line of ours each old line is.</summary>
    private void MatchLines()
    {
        foreach (var (tag, a, b, c, d) in new SequenceMatcher<string>(oldKeys, myKeys).Opcodes())
        {
            if (tag == Edit.Equal)
            {
                for (int i = 0; i < b - a; i++) where[a + i] = c + i;
            }
            else if (tag == Edit.Replace)
            {
                for (int i = a, k = c; i < b; i++)
                {
                    double best = 0;
                    int found = 0;
                    for (int j = k; j < Math.Min(d, k + 12); j++)
                    {
                        double alike = Alike(oldKeys[i], myKeys[j]);
                        if (alike > best) (best, found) = (alike, j);
                    }

                    if (best <= 0.75) continue;
                    where[i] = found;
                    k = found + 1;
                }
            }
        }
    }

    [GeneratedRegex(@"\A[\s{}();]*\z")]
    private static partial Regex Punctuation { get; }

    /// <summary>A line as it is compared between the old and the new text: with its depth only where there is nothing else to tell it by.</summary>
    private static string Exact(Logical line) => Punctuation.IsMatch(line.Text) ? line.Text : line.Text.Trim();

    /// <summary>The lines that the commit only moves in or out move in ours, too.</summary>
    private void MoveWhatStays(List<Opcode> changes)
    {
        foreach (var (tag, a, b, c, d) in changes)
        {
            if (tag != Edit.Equal) continue;
            for (int i = a, j = c; i < b && j < d; i++, j++)
            {
                int deeper = Line.Depth(wanted[j].Text) - Line.Depth(old[i].Text);
                if (deeper == 0 || !where.TryGetValue(i, out int found)) continue;
                for (int k = mine[found].First; k <= mine[found].Last; k++)
                {
                    if (Lines[k].Trim() != "") Lines[k] = Line.Indented(Line.Depth(Lines[k]) + deeper, Lines[k].TrimStart());
                }
            }
        }
    }

    private int? Where(int line) => where.TryGetValue(line, out int found) ? found : null;

    private static bool Consecutive(List<int?> places, int from) => places.SequenceEqual(Enumerable.Range(from, places.Count).Select(n => (int?)n));

    private void Leave(int at, List<string> was, List<string> now, IEnumerable<Logical> near) =>
        Left.Add(new(at, was, now, [.. near.Select(line => line.Text)]));

    private void Apply(Opcode change)
    {
        var (_, a, b, c, d) = change;
        List<string> was = [.. old.Take(b).Skip(a).Select(line => line.Text)];
        List<string> text = d > c ? after[wanted[c].First..(wanted[d - 1].Last + 1)] : [];
        List<int?> at = [.. Enumerable.Range(a, b - a).Select(Where)];
        if (was.Count == 1 && d - c == 1 && Anonymous.Recapture(Lines, was[0], wanted[c].Text)
            || DiffersInRemarksOnly(change, at) || ReplaceAroundComments(change, at, text) || Delete(change, at, text))
        {
            Done++;
            return;
        }

        if (at.Count > 0 && (at.Contains(null) || !Consecutive(at, at[0]!.Value)))
        {
            int? near = null;
            for (int i = a; i >= 0 && near is null; i--) near = Where(i);
            Leave(near is { } n ? mine[n].First + 1 : 1, was, text, near is { } from ? mine.Skip(from).Take(b - a + 2) : []);
            return;
        }

        if (Enumerable.Range(a, b - a).Any(i => old[i].Text.Trim() != mine[where[i]].Text.Trim()) && MergeLines(change, at, was, text)) return;
        if (at.Count > 0) Put(change, mine[at[0]!.Value].First, mine[at[^1]!.Value].Last + 1, text, mine[at[0]!.Value], old[a]);
        else Insert(change, was, text);
    }

    /// <summary>A comment ours never had: nothing to do.</summary>
    private bool DiffersInRemarksOnly(Opcode change, List<int?> at)
    {
        var (_, a, b, c, d) = change;
        return at.Count > 0 && !at.Contains(null) && b - a == d - c && Enumerable.Range(0, b - a).All(k =>
            Line.WithoutRemark(old[a + k].Text) == Line.WithoutRemark(wanted[c + k].Text)
            && Line.WithoutRemark(mine[at[k]!.Value].Text) == mine[at[k]!.Value].Text.TrimEnd());
    }

    /// <summary>The same but for comments, which ours has in lines of their own.</summary>
    private bool ReplaceAroundComments(Opcode change, List<int?> at, List<string> text)
    {
        var (_, a, b, _, _) = change;
        List<int> code = [.. Enumerable.Range(a, b - a).Where(i => !Line.IsComment(old[i].Text))];
        if (at.Count == 0 || code.Count == 0 || code.Any(i => Where(i) is null)) return false;
        List<int> found = [.. code.Select(i => where[i])];
        if (!found.SequenceEqual(found.Order()) || Consecutive(at, at[0] ?? 0)) return false;
        if (!Enumerable.Range(found[0], found[^1] + 1 - found[0]).Where(i => !found.Contains(i)).All(i => Line.IsComment(mine[i].Text))) return false;
        if (!code.Zip(found).All(p => Key(Line.WithoutRemark(old[p.First].Text)) == Key(Line.WithoutRemark(mine[p.Second].Text)))) return false;
        int low = found[0], high = found[^1];
        string first = old[code[0]].Text;
        if (low > 0 && Line.IsComment(mine[low - 1].Text) && first.Contains(mine[low - 1].Text.Trim().TrimStart('/', ' '))
            && first.Contains("//"))
        {
            low--;
        }

        int move = Line.Depth(mine[found[0]].Text) - Line.Depth(first);
        Lines.Splice(mine[low].First, mine[high].Last + 1, text.Select(line => Line.Moved(line, move)));
        return true;
    }

    /// <summary>What Java deletes goes, however we spelled it: the code lines decide, the comment and the attributes above them follow.</summary>
    private bool Delete(Opcode change, List<int?> at, List<string> text)
    {
        var (_, a, b, _, _) = change;
        if (at.Count == 0 || text.Count > 0) return false;
        List<int> code = [.. Enumerable.Range(a, b - a).Where(i => !Line.IsAbout(old[i].Text))];
        List<int> found = [.. code.Where(where.ContainsKey).Select(i => where[i])];
        if (code.Count <= 2 || found.Count < code.Count * 0.9 - 1 || !found.SequenceEqual(found.Order())) return false;
        int low = found[0], high = found[^1];
        int others = Enumerable.Range(low, high + 1 - low).Count(i => !Line.IsAbout(mine[i].Text)) - found.Count;
        if (others > 2 + code.Count / 10) return false;
        while (Line.IsAbout(old[a].Text) && low > 0 && Line.IsAbout(mine[low - 1].Text)) low--;
        Lines.Splice(mine[low].First, mine[high].Last + 1, []);
        int gap = mine[low].First;
        if (gap > 0 && gap < Lines.Count && Lines[gap].Trim() == "" && Lines[gap - 1].Trim() == "") Lines.RemoveAt(gap);
        return true;
    }

    [GeneratedRegex(@"[\p{L}\p{N}_]+|""(?:\\.|[^""\\])*""|\s+|[\uD800-\uDBFF][\uDC00-\uDFFF]|.")]
    private static partial Regex Words { get; }

    private static List<string> Tokens(string line) => [.. Words.Matches(line).Select(match => match.Value)];

    [GeneratedRegex(@"\bLucene\.(\w+\.)*[a-z]")]
    private static partial Regex UnfinishedName { get; }

    /// <summary>The change from the old line to the new one in a line of ours that is not quite the old one, or null.</summary>
    private static string? MergeLine(string was, string now, string ours)
    {
        if (Anonymous.Captured(was, now, ours) is { Length: > 0 } captured && captured != ours) return captured;
        List<string> b = Tokens(was.Trim()), n = Tokens(now.Trim()), o = Tokens(ours.Trim());
        Dictionary<int, int> found = [];
        foreach (MatchingBlock block in new SequenceMatcher<string>(b, o).MatchingBlocks())
        {
            for (int k = 0; k < block.Size; k++) found[block.A + k] = block.B + k;
        }

        List<string> result = [.. o];
        int shift = 0;
        foreach (var (tag, i1, i2, j1, j2) in new SequenceMatcher<string>(b, n).Opcodes())
        {
            if (tag == Edit.Equal) continue;
            int count = i2 - i1, start;
            if (count > 0)
            {
                // what goes must be in ours, in one piece
                if (!found.TryGetValue(i1, out start) || Enumerable.Range(1, count - 1).Any(k => !found.TryGetValue(i1 + k, out int at) || at != found[i1] + k))
                {
                    return null;
                }
            }
            else
            {
                // what comes must go between two tokens that are neighbours in ours
                if (!found.TryGetValue(i1 - 1, out int previous) || found.TryGetValue(i1, out int following) && following != previous + 1) return null;
                start = previous + 1;
            }

            result.Splice(start + shift, start + shift + count, n[j1..j2]);
            shift += j2 - j1 - count;
        }

        string merged = ours[..Line.Depth(ours)] + string.Concat(result);
        bool balanced = new[] { "()", "[]", "{}" }.All(pair => merged.Count(c => c == pair[0]) == merged.Count(c => c == pair[1]))
            || ours.Count(c => c == '(') != ours.Count(c => c == ')');
        return UnfinishedName.IsMatch(merged) || !balanced ? null : merged;
    }

    /// <summary>Puts the change into lines of ours that differ from the old ones; true where nothing more is to do with it.</summary>
    private bool MergeLines(Opcode change, List<int?> at, List<string> was, List<string> text)
    {
        var (_, a, b, c, d) = change;
        List<string?> merged = b - a == d - c
            ? [.. Enumerable.Range(0, b - a).Select(k => MergeLine(old[a + k].Text, wanted[c + k].Text, mine[where[a + k]].Text))]
            : [null];
        bool same = Enumerable.Range(a, b - a).All(i => oldKeys[i] == myKeys[where[i]]);
        double nearly = Enumerable.Range(a, b - a)
            .Min(i => new SequenceMatcher<string>(Tokens(old[i].Text.Trim()), Tokens(mine[where[i]].Text.Trim())).Ratio());
        if (merged.Contains(null) && !same && nearly < 0.7)
        {
            Leave(mine[at[0]!.Value].First + 1, was, text, mine.Take(at[^1]!.Value + 1).Skip(at[0]!.Value));
            return true;
        }

        if (merged.Contains(null)) return false;
        for (int k = merged.Count - 1; k >= 0; k--) Lines.Splice(mine[at[k]!.Value].First, mine[at[k]!.Value].Last + 1, [merged[k]!]);
        Done++;
        return true;
    }

    /// <summary>The classes around a place between two lines, the innermost last.</summary>
    private static List<Enclosing> Within(List<string> lines, int at)
    {
        List<Enclosing> around = [];
        int depth = 0;
        (string Name, int Line)? named = null;
        for (int i = 0; i < Math.Min(at, lines.Count); i++)
        {
            string code = Literal.Replace(lines[i], "");
            if (ClassName.Match(code) is { Success: true } match) named = (match.Groups[1].Value, i);
            foreach (char c in code)
            {
                if (c == '{')
                {
                    depth++;
                    if (named is { } type) around.Add(new(type.Name, type.Line, depth));
                    named = null;
                }
                else if (c == '}')
                {
                    if (around.Count > 0 && around[^1].Depth == depth) around.RemoveAt(around.Count - 1);
                    depth--;
                }
            }
        }

        return around;
    }

    [GeneratedRegex(@"""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])'|//.*")]
    private static partial Regex Literal { get; }

    [GeneratedRegex(@"\b(?:class|record|struct|interface) (\w+)")]
    private static partial Regex ClassName { get; }

    [GeneratedRegex(@"(?:class|record) .*? : ([\w.]+)")]
    private static partial Regex Base { get; }

    /// <summary>The base of the innermost class around a place.</summary>
    private static string BaseAt(List<string> lines, int at) =>
        Within(lines, at) is [.., var inner] ? Base.Match(lines[inner.Line]).Groups[1].Value.Split('.')[^1] : "";

    private void Insert(Opcode change, List<string> was, List<string> text)
    {
        var (_, a, _, c, d) = change;
        int? previous = Where(a - 1), following = Where(a);
        if (previous is null && following is null)
        {
            Leave(1, was, text, []);
            return;
        }

        int start = previous is { } p ? mine[p].Last + 1 : mine[following!.Value].First;
        if (previous is { } last && following is { } next && next != last + 1
            && !(mine[last].Text.Trim() == "}" && Line.Member.IsMatch(text[0]) && Line.Member.IsMatch(mine[last + 1].Text)))
        {
            // one between two members is where it belongs
            Leave(start, ["(put in after this line, but ours goes on differently)"], [.. text.Take(3)], mine.Skip(last).Take(3));
        }

        if (c > 0 && wanted[c].First > wanted[c - 1].Last + 1 && previous is { } open && mine[open].Text.Trim() != "{") text = ["", .. text];
        if (d < wanted.Count && wanted[d].First > wanted[d - 1].Last + 1 && start < Lines.Count && Lines[start].Trim() != ""
            && !text[^1].TrimStart().StartsWith("///"))
        {
            text = [.. text, ""];
        }

        Logical neighbour = mine[previous ?? following!.Value];
        Put(change, start, start, text, neighbour, previous is null ? old[a] : old[a - 1], previous);
    }

    /// <summary>Puts the new text where the lines from start to end are, at the depth of our lines, not the translator's.</summary>
    private void Put(Opcode change, int start, int end, List<string> text, Logical neighbour, Logical like, int? previous = null)
    {
        var (_, a, b, c, _) = change;
        bool insert = a == b;
        int move = Line.Depth(neighbour.Text) - Line.Depth(like.Text);
        Enclosing? leave = null;
        string first = text.FirstOrDefault(line => line.Trim() != "") ?? "";
        if (insert && first != "" && Within(Lines, start) is { Count: > 0 } inner)
        {
            List<string> here = [.. inner.Select(x => x.Name)], theirs = [.. Within(after, wanted[c].First).Select(x => x.Name)];
            bool outsideOfTheirs = Line.Member.IsMatch(first) && theirs.Count > 0 && here.Take(here.Count - 1).Contains(theirs[^1]);
            if (outsideOfTheirs) leave = inner[here.LastIndexOf(theirs[^1]) + 1];
            else if (here[^1].StartsWith("Anonymous") && !theirs.Contains(here[^1])) leave = inner[^1];
        }

        if (leave is { } member)
        {
            // ours has a class of the member before, which Java has inside of it: the new member goes after it
            while (Within(Lines, start).Contains(member)) start++;
            (end, move) = (start, Line.Depth(Lines[member.Line]) - Line.Depth(first));
            text =
            [
                .. text[0].Trim() != "" ? [""] : Array.Empty<string>(), .. text,
                .. start < Lines.Count && Lines[start].Trim() is not ("" or "}") && text[^1].Trim() != "" ? [""] : Array.Empty<string>(),
            ];
            while (text is [.., ""] && start < Lines.Count && Lines[start].Trim() is "" or "}") text.RemoveAt(text.Count - 1);
        }
        else if (insert && Line.Member.IsMatch(first))
        {
            // Java's class around it and ours should have the same base
            string java = BaseAt(after, wanted[c].First), here = BaseAt(Lines, start);
            if (java != here)
            {
                static string Describe(string name) => name != "" ? name : "class of its own";
                Leave(start, [$"(Java has this in a {Describe(java)}, here it went into a {Describe(here)})"], [.. text.Take(4)],
                    previous is { } at ? mine.Skip(at).Take(3) : []);
            }
        }

        if (text.Count == 0 && start > 0 && end < Lines.Count && Lines[end].Trim() == "" && Lines[start - 1].Trim() is "" or "{") end++;
        Lines.Splice(start, end, text.Select(line => Line.Moved(line, move)));
        Done++;
    }

    /// <summary>No gap between a comment and what it describes.</summary>
    private void CloseGaps()
    {
        HashSet<(string, string)> had = [.. ours.Zip(ours.Skip(1), (line, next) => (line.Trim(), next.Trim()))];
        for (int i = Lines.Count - 2; i > 0; i--)
        {
            if (Lines[i].Trim() == "" && Lines[i - 1].TrimStart().StartsWith("///") && Lines[i + 1].Trim() != ""
                && !had.Contains((Lines[i - 1].Trim(), "")))
            {
                Lines.RemoveAt(i);
            }
        }
    }
}

/// <summary>Adds the using lines for the classes the Java imports now; one for a nested class or a static member names the class around it.</summary>
static partial class Imports
{
    [GeneratedRegex(@"(?m)^import (?:static )?org\.apache\.lucene\.([\w.*]+);")]
    private static partial Regex Import { get; }

    [GeneratedRegex(@"^using (static )?Lucene\.[\w.]+;")]
    private static partial Regex OurUsing { get; }

    /// <summary>What is not Lucene's own.</summary>
    private static readonly (string Import, string[] Usings)[] Others =
    [
        ("import static org.hamcrest.", ["using static System.MatcherAssert.Matchers;", "using static System.MatcherAssert;"]),
        ("import org.tartarus.snowball.", ["using Snowball;"]),
    ];

    private static IEnumerable<string> Names(string java) => Import.Matches(java).Select(match => match.Groups[1].Value);

    public static void Add(string before, string after, List<string> lines, Twins twins)
    {
        if (lines.Any(l => l.Contains("CultureInfo.")) && !lines.Contains("using System.Globalization;")) lines.Insert(Math.Max(0, lines.FindIndex(l => l.StartsWith("using "))), "using System.Globalization;");
        foreach ((string import, string[] usings) in Others.Where(other => after.Contains(other.Import) && !before.Contains(other.Import)))
        {
            foreach (string line in usings.Except(lines).ToArray()) lines.Insert(lines.FindLastIndex(l => l.StartsWith("using ")) + 1, line);
        }

        foreach (string name in Names(after).Except(Names(before)).Order())
        {
            string[] parts = name.Split('.');
            int outer = Array.FindIndex(parts, part => char.IsUpper(part[0]));
            if (outer < 0) continue;
            string folder = outer > 0 ? parts[outer - 1] : "lucene", leaf = parts[outer];
            if (twins.Of(folder, leaf).FirstOrDefault() is not { } file || Twins.Space(file) is not { } space) continue;
            bool nested = outer < parts.Length - 1;
            bool moved = nested && outer + 1 == parts.Length - 1 && global::Names.IsMovedOuterInner(leaf, parts[^1]);
            string wanted = nested && !moved ? $"using static {string.Join('.', [space, leaf, .. parts.Take(parts.Length - 1).Skip(outer + 1)])};" : $"using {space};";
            if (lines.Contains(wanted) || (!nested || moved) && lines.Contains($"namespace {space};")) continue;
            int at = lines.FindLastIndex(l => OurUsing.IsMatch(l)) + 1;
            lines.Insert(at, wanted);
            // its extension methods
            if (nested && !moved && !lines.Contains($"using {space};") && !lines.Contains($"namespace {space};")) lines.Insert(at, $"using {space};");
        }
    }
}

/// <summary>Names of types as our file spells them: where it always writes Lucene.Util.LongValues, so do the new lines.</summary>
static partial class Spelling
{
    [GeneratedRegex(@"(?<![\w.])((?:Lucene|System)(?:\.\w+)*\.)([A-Z]\w*)\b(?!\.[A-Z]\w*\.)")]
    private static partial Regex FullName { get; }

    public static List<string> Like(List<string> lines, List<string> ours)
    {
        static bool Heading(string line) => Line.IsComment(line)
            || line.TrimStart().StartsWith("using ") || line.TrimStart().StartsWith("namespace ");
        string code = string.Join('\n', ours.Where(line => !Heading(line)));
        OrderedDictionary<string, string> spaces = [];
        foreach (Match match in FullName.Matches(code)) spaces.TryAdd(match.Groups[2].Value, match.Groups[1].Value);
        OrderedDictionary<string, string> full = [];
        foreach (var (name, space) in spaces)
        {
            if (!Regex.IsMatch(code, $@"(?<![\w.]){name}\b(?!\s*[;,)=(])")) full[name] = space;
        }

        if (full.Count == 0) return lines;
        string any = string.Join('|', full.Keys);
        // a method may have the name of a type
        Regex names = new($@"""(?:\\.|[^""\\])*""|(?<![\w.""])(?:(?<=new )({any})\b(?=[\s.<>(),\[])|({any})\b(?=[\s.<>),\[]))");
        string Spell(Match match)
        {
            string name = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
            return name != "" ? full[name] + name : match.Value;
        }

        return [.. lines.Select(l => Line.IsComment(l) ? l : names.Replace(l, Spell))];
    }
}
