#!/usr/bin/env dotnet
#:include shared/Tool.cs
#:include shared/Tables.cs
#:include shared/Tidy.cs

// Ports Java commits one after the other: puts their changes in with apply-java.cs, builds, repairs what the compiler says exactly,
// runs the test classes of what changed, marks the row of the ledger and commits under Java's subject. It stops at the first commit
// that needs a person: finish that one by hand and go on with a + before its name. Read every difference against the Java before it
// is taken in: this program sees that it compiles and passes, not that it means the same.
//
// usage, in a clean checkout of the port: dotnet tools/port/port-commit.cs <lucene checkout> [+]<commit>...
//        dotnet tools/port/port-commit.cs --repair <build log>      only the repairs, after a build of your own
//
// JOBS (4) is the number of build processes and of test classes at a time, SUBJECT replaces a subject that is too long,
// NOTE goes into the ledger, and where we had judged the change before, into docs/port/upstream.tsv

using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

string[] tests =
[
    "Lucene.Tests", "Lucene.Tests.Analysis", "Lucene.Tests.Codecs", "Lucene.Tests.Queries", "Lucene.Tests.QueryParser", "Lucene.Tests.Misc",
    "Lucene.Tests.TestFramework",
];
string[] byChance = ["TestThreadInterruptDeadlock"]; // fails now and then for a reason docs/java-to-csharp.md gives, "Different on purpose"
string jobs = Environment.GetEnvironmentVariable("JOBS") ?? "4";
Environment.SetEnvironmentVariable("DOTNET_CLI_USE_MSBUILD_SERVER", "0");
Environment.SetEnvironmentVariable("MSBUILDDISABLENODEREUSE", "1");

if (args is ["--repair", var log])
{
    Console.WriteLine($"{Repairs.Make(File.ReadAllText(log))} repaired");
    return;
}

if (args is not [var java, _, ..]) throw Usage();
foreach (string name in args[1..]) Port(name.TrimStart('+'), byHand: name.StartsWith('+'));

void Port(string commit, bool byHand)
{
    Stopwatch clock = Stopwatch.StartNew();
    Console.WriteLine($"#### {Git("-C", java, "log", "-1", "--format=%h %s", commit).Trim()}");
    bool finished = byHand || PutIn(commit);
    string[] changed = Changed();
    if (changed.Length == 0) throw Stop("nothing has changed: is there anything of ours in it?");
    string[] ours = [.. changed.Where(file => file.EndsWith(".cs") && File.Exists(file))];
    if (!byHand) Tidy.Widen(ours); // until it compiles; Clean takes out again what is not needed
    if (!finished) throw Stop("STOP: finish this one by hand");

    SortedDictionary<string, SortedSet<string>> wanted = Touched(changed);
    foreach (string project in wanted.Keys)
    {
        if (!Build(project)) throw Stop("STOP: it does not build");
    }

    Tidy.Clean(ours);
    foreach ((string project, SortedSet<string> classes) in wanted)
    {
        Console.WriteLine($"{project} {string.Join(' ', classes)}");
        if (!Build(project) || classes.Count > 0 && !Test(project, classes)) throw Stop("STOP: it does not build or pass");
    }

    Commit(commit);
    Console.WriteLine($"{clock.Elapsed.TotalSeconds:f0} s");
}

// Applies the change of the Java commit; false if a person has to finish it
bool PutIn(string commit)
{
    if (Changed().Length > 0) throw Stop("the checkout is not clean");
    OrderedDictionary<string, Verdict> judged = Verdicts.Read();
    string? early = Regex.Matches(Git("-C", java, "log", "-1", "--format=%s %b", commit), @"#(\d+)").Select(match => match.Groups[1].Value)
        .FirstOrDefault(number => judged.TryGetValue(number, out Verdict? row) && row.Decision == "taken");
    if (early != null)
        throw Stop($"STOP: we took #{early} before Java did. docs/port/upstream.md, \"When Java decides\", says how to go on; then + before the name");

    string done = Read("dotnet", "tools/port/apply-java.cs", java, commit).Replace("\r\n", "\n");
    Console.WriteLine(Regex.Replace(done, @"(?m)^\S+\n +0 changes in, 0 by hand\n?", "").Trim());
    foreach (Match match in Regex.Matches(done, @"(?m)deleted in Java; ours: ([^,\s]+)$"))
    {
        // it was the only one of its name; the build shows whether something still needs it
        string file = match.Groups[1].Value;
        if (Run("git", "grep", "-l", "--", Path.GetFileName(file), "*.csproj").StandardOutput != "") continue;
        File.Delete(file);
        done = done.Replace(match.Value, "");
    }

    return !Regex.IsMatch(done, @"[1-9]\d* by hand|cannot be translated|not here|deleted in Java");
}

bool Build(string project)
{
    Directory.CreateDirectory(".tmp");
    string output = "";
    for (int turn = 0; turn < 12; turn++)
    {
        ProcessTextOutput build = Run("dotnet", "build", $"{project}/{project}.csproj", "-c", "Release", $"-m:{jobs}",
            "-p:EnableSourceLink=false", "-clp:ErrorsOnly", "-v:q");
        output = build.StandardOutput;
        File.WriteAllText(".tmp/port-commit.log", output);
        if (build.ExitStatus.ExitCode == 0) return true;
        int repaired = Repairs.Make(output);
        if (repaired == 0) break;
        Console.WriteLine($"  {repaired} repaired");
    }

    string here = Environment.CurrentDirectory + Path.DirectorySeparatorChar;
    string[] errors =
    [
        .. Lines(output).Where(line => line.Contains(": error ")).Select(line => Regex.Replace(line.Trim(), @" \[[^\[]*$", "").Replace(here, "")).Distinct().Order(),
    ];
    foreach (string error in errors.Take(25)) Console.WriteLine(error.Length > 230 ? error[..230] : error);
    if (errors.Length > 25) Console.WriteLine($".. {errors.Length - 25} more");
    return false;
}

bool Test(string project, IEnumerable<string> classes)
{
    const string Results = ".tmp/port-commit.tsv";
    string[] options = ["--jobs", jobs, "--timeout", "240", "--filter", $@"\.({string.Join('|', classes)})$"];
    string last = Lines(Run("node", ["tools/port/run-tests.mjs", "run", ".", project, Results, .. options]).StandardOutput)[^1];
    Console.WriteLine(last);
    if (Regex.IsMatch(last, "timeout 0, crash 0; .*failed 0, over their own time limit 0")) return true;
    string[][] bad = [.. File.ReadLines(Results).Skip(1).Select(line => line.Split('\t')).Where(row => row is not [_, "done", _, "0", "0", ..])];
    foreach (string[] row in bad) Console.WriteLine($"  {string.Join(' ', row)}");
    return bad.All(row => row[1] == "done" && row[4] == "0" && !row[7].Split('|').Except(byChance).Any());
}

string[] Changed() => [.. Lines(Git("status", "--porcelain", "-uall")).Select(line => line[3..].Trim('"'))];

// The test projects of the changed files, with the test classes that belong to them
SortedDictionary<string, SortedSet<string>> Touched(string[] changed)
{
    ILookup<string, string> projects = tests.SelectMany(project => Lines(Git("ls-files", "-co", "--exclude-standard", $"{project}/*.cs")))
        .ToLookup(file => Path.GetFileNameWithoutExtension(file), file => file.Split('/')[0]);
    SortedDictionary<string, SortedSet<string>> wanted = [];
    SortedSet<string> Of(string project) => wanted.TryGetValue(project, out SortedSet<string>? classes) ? classes : wanted[project] = [];

    foreach (string file in changed.Where(file => file.EndsWith(".cs")))
    {
        string top = file.Split('/')[0], name = Path.GetFileNameWithoutExtension(file);
        string project = tests.Contains(top) ? top
            : top is "Lucene" or "Lucene.TestFramework" or "Lucene.Support" or "Lucene.TestSupport" ? "Lucene.Tests"
            : top.Swap(@"^Lucene\.", "Lucene.Tests.");
        if (tests.Contains(project)) Of(project);
        string[] names = [name, $"Test{name}", $"Test{name.Swap(@"^Lucene\d+", "")}", $"Test{name.Replace("DocValuesProducer", "DocValuesFormat")}"];
        foreach (string test in names.Where(test => test.StartsWith("Test")))
        {
            if (projects[test].FirstOrDefault() is { } home) Of(home).Add(test);
        }

        if (top != "Lucene.TestFramework" && !tests.Contains(top) || name.StartsWith("Test") || !File.Exists(file)) continue;
        foreach (string heir in Lines(Run("git", "grep", "-lE", $@"class Test\w+.*: *{name}\b", "--", "Lucene.Tests*").StandardOutput))
            Of(heir.Split('/')[0]).Add(Path.GetFileNameWithoutExtension(heir));
    }

    return wanted;
}

void Commit(string commit)
{
    string? note = Environment.GetEnvironmentVariable("NOTE");
    List<JavaCommit> ledger = Ledger.Read();
    int at = ledger.FindIndex(row => row.Hash == commit);
    if (at < 0 || ledger[at].Status != "todo") throw Stop($"{commit} is {(at < 0 ? "not" : ledger[at].Status)} in the ledger");
    ledger[at] = ledger[at] with { Status = "ported", Note = note ?? ledger[at].Note };
    Ledger.Write(ledger);

    const string Pulls = @"(?:\s*\((?:GH|GITHUB)?#\d+\)|\s+#\d+)+$";
    string title = Git("-C", java, "log", "-1", "--format=%s", commit).Trim();
    string? number = title.Find(Pulls) is [var pulls] ? Regex.Matches(pulls, @"\d+")[^1].Value : null; // the last one, where a commit was picked over
    string subject = Environment.GetEnvironmentVariable("SUBJECT") ?? Regex.Replace(title.Swap(Pulls, "").Swap(@"^GITHUB#\d+: *", ""), " +", " ").TrimEnd('.');
    subject = char.ToUpperInvariant(subject[0]) + subject[1..];
    if (subject.Length > 72) Console.WriteLine($"the subject has {subject.Length} characters, shorten it: {subject}");

    OrderedDictionary<string, Verdict> judged = Verdicts.Read();
    if (number != null && judged.TryGetValue(number, out Verdict? row) && row.Decision != "merged")
    {
        judged[number] = row with { Decision = "merged", Reviewed = $"{DateTime.Today:yyyy-MM-dd}", Version = commit, Note = note ?? "ported with the ledger" };
        Verdicts.Write(judged.Values);
    }

    Git(["add", "--", .. Changed()]);
    Git("commit", "-q", "-m", $"{subject}\n\nJava: {commit}{(number == null ? "" : $" (#{number})")}");
    Console.WriteLine(Git("log", "-1", "--format=%h %s").Trim());
}

/// <summary>Repairs the errors of a build whose message leaves one answer only.</summary>
sealed class Repairs
{
    const string Generic = @"(?:System\.Collections\.Generic\.)?(Dictionary|HashSet|List)<";
    static readonly Dictionary<string, string> Interfaces = new() { ["Dictionary"] = "IDictionary<", ["HashSet"] = "ISet<", ["List"] = "IList<" };
    static Dictionary<string, HashSet<string>>? enums;

    readonly string path, end;
    readonly bool marked;
    readonly List<string> lines;
    int count;

    /// <summary>The error in work: its line, what stands there before and after its column, the message, and the anonymous class it is in or behind.</summary>
    int at;
    string before = "", after = "", says = "", nested = "";

    Repairs(string path)
    {
        this.path = path;
        marked = File.ReadAllBytes(path) is [0xEF, 0xBB, 0xBF, ..];
        string text = File.ReadAllText(path);
        end = text.Contains("\r\n") ? "\r\n" : "\n";
        lines = [.. text.Split(end)];
    }

    string Line => before + after;

    string Text => string.Join('\n', lines);

    /// <summary>Repairs what it can and says how much that was.</summary>
    public static int Make(string log)
    {
        var errors = Regex.Matches(log, @"([A-Z]:\\[^\r\n(]+?|/[^\r\n(]+?)\((\d+),(\d+)\): error (CS\d+): ([^\r\n]*)").Select(match => match.Groups)
            .Select(error => (Path: error[1].Value, Place: (Line: int.Parse(error[2].Value), Column: int.Parse(error[3].Value), Code: error[4].Value, Says: error[5].Value)));
        int count = 0;
        foreach (var file in errors.Distinct().GroupBy(error => error.Path, error => error.Place))
        {
            Repairs repairs = new(file.Key);
            foreach (var error in file.OrderDescending()) repairs.Repair(error.Line - 1, error.Column - 1, error.Code, error.Says); // from the end, so that the places stay right
            File.WriteAllText(repairs.path, string.Join(repairs.end, repairs.lines), new UTF8Encoding(repairs.marked));
            count += repairs.count;
        }

        return count;
    }

    void Repair(int line, int column, string code, string message)
    {
        (at, says) = (line, message);
        (before, after) = (lines[at][..column], lines[at][column..]);
        nested = Regex.Matches(string.Join('\n', lines.Take(at + 1)), @"private sealed class (Anonymous\w+)").LastOrDefault()?.Groups[1].Value ?? "";
        string was = Line;
        string? now = code switch
        {
            "CS0029" => says.Contains("ReentrantReadWriteLock.Lock' to 'System.Threading.Lock'")
                ? Line.Swap(@"(?<![\w.])Lock ", "ReentrantReadWriteLock.Lock ") : DeclareInterface(),
            "CS0030" => Regex.IsMatch(says, "type 'T' to|to 'T'") ? before + after.Swap(@"^(\([\w\[\]]+\))", "$1(object)") : null,
            "CS0050" or "CS0051" or "CS0052" or "CS0053" => OpenType(),
            "CS0060" => PublishBase(),
            "CS0103" => QualifyConstant(),
            "CS0115" => FitOverride(),
            "CS0117" => CallUtils(),
            "CS0120" => ReachOuter(),
            "CS0122" => OpenMember(),
            "CS0136" => Rename(),
            "CS0221" => before + after.Swap(@"^(\(\w+\)\s*(?:0x[0-9a-fA-F]+|-\d+|\(-\d+\)))", "unchecked($1)"),
            "CS0266" => ReturnInterface() ?? DeclareInterface() ?? CastClone(),
            "CS0407" => Line.Swap(@", ([\w.@]+)\);", ", () => $1());"), // a method that returns something, and a delegate that does not
            "CS0411" => NameTypes() ?? IndexList(),
            "CS0452" => says.Contains("JUnitAssert.AssertSame") ? Line.Swap(@"AssertSame\(", "AssertEquals(") : null, // values have no identity
            "CS0453" => says.Find(@"^The type '(?:[\w.]+\.)?(\w+)' must be .*'EnumUtils\.(\w+)<") is [_, var type, var member] ? ReadComponent(type, member) : null,
            "CS0507" => says.Find("overriding '([a-z ]+)' inherited") is [_, var access]
                ? Line.Swap(@"\b(public|protected internal|protected|internal|private)\b", access) : null,
            "CS0549" => Line.Swap(" virtual ", " "),
            "CS0572" => says.Contains("'Context'") ? before + after.Swap(@"^Context\b(?:\(\))?", "DoContext()") : null, // IOContext.context()
            "CS1061" => CallProperty() ?? ReadDictionary(@"^'(?:[\w.]+\.)?\w*Dictionary<"),
            "CS1501" => ReadDictionary(""),
            "CS1503" => FitArgument(),
            "CS1929" => IndexList() ?? UnboxValue(),
            "CS1955" => says.Find(@"^Non-invocable member '(?:[\w.]+\.)?(\w+)(?:<.*?>)?\.(\w+)'") is [_, var type, var member]
                ? ReadComponent(type, member) ?? (after.StartsWith(member + "()") ? before + after.Swap(@"\(\)", "") : null) : null,
            "CS7036" => PassOuter(),
            _ => null,
        };
        if (now == null || now == was) return;
        lines[at] = now;
        count++;
    }

    /// <summary>A member of the class around an anonymous one: through the instance it has, or gets now.</summary>
    string? ReachOuter()
    {
        if (nested == "") return null;
        bool has = Regex.IsMatch(Text, $@"\b{nested}\((?:\S+ )*?\S+ pclass|class {nested}\([^)]*pclass");
        return has || TakeOuter() ? $"{before}pclass.{after}" : null;
    }

    /// <summary>Gives an anonymous class the instance around it. False where it was written in another way.</summary>
    bool TakeOuter()
    {
        int head = lines.FindLastIndex(at, line => line.Contains($"private sealed class {nested}("));
        if (head < 0 || lines[head].Contains("pclass")) return false;
        string? around = lines.Take(head).Reverse().Where(line => Depth(line) < Depth(lines[head]))
            .Select(line => line.Find(@"\b(?:class|record) (\w+(?:<[\w, ]+>)?)")?[1]).FirstOrDefault(name => name != null);
        if (around == null) return false;
        for (int i = 0; i < lines.Count; i++)
        {
            lines[i] = lines[i].Replace($"class {nested}()", $"class {nested}({around} pclass)").Replace($"new {nested}()", $"new {nested}(this)");
            lines[i] = Regex.Replace(lines[i], $@"class {nested}\((?!{Regex.Escape(around)} pclass\))", $"class {nested}({around} pclass, ");
            lines[i] = Regex.Replace(lines[i], $@"new {nested}\((?!this\))", $"new {nested}(this, ");
        }

        return true;
    }

    /// <summary>An inner class of Java's gets its instance from around: this, or the one the anonymous class here has.</summary>
    string? PassOuter()
    {
        if (says.Find(@"\b(\w+)\.\1\(") is not [_, var type] || !Regex.IsMatch(after, $@"^(new )?{type}\(")) return null;
        if (Text.Find($@"\b{type}\((\w+)(?:<[\w, ]+>)? pclass\b") is not [_, var outer]) return null;
        string given = Around() == outer ? "this" : "pclass";
        return before + after.Swap(@"\((?=\))", $"({given}").Swap($@"^((?:new )?{type}\()(?!{given}\))", $"$1{given}, ");
    }

    /// <summary>The class around the line in work.</summary>
    string? Around()
    {
        int depth = Depth(Line);
        foreach (string line in lines.Take(at).Reverse().Where(line => line.Trim() != ""))
        {
            if (Depth(line) >= depth) continue;
            depth = Depth(line);
            if (line.Find(@"\bclass (\w+)") is [_, var name]) return name;
        }

        return null;
    }

    string? FitOverride()
    {
        if (Line.Contains("(MergeTrigger ")) return Line.Replace("(MergeTrigger ", "(MergeTrigger? "); // null in Java, too
        if (Regex.IsMatch(Line, "[(,] ?Dictionary<")) return Regex.Replace(Line, "(?<=[(, ])Dictionary<", "IDictionary<");
        string above = string.Join('\n', lines.Take(at + 1).TakeLast(60));
        bool plain = nested != "" && Regex.IsMatch(above, $@"private sealed class {nested}(?:\(.*\))? : [\w.<>, \[\]]+$", RegexOptions.Multiline);
        return plain ? Line.Swap(" override ", " ") : null; // of an interface; the base class is called with ()
    }

    /// <summary>Java's outer class sees the private members of a nested one, and its whole package the protected ones.</summary>
    string? OpenMember()
    {
        if (says.Find(@"^'(?:[\w.<>]+\.)?(\w+)(?:<.*?>)?\.(\w+)(?:\(.*\))?' is inaccessible") is not [_, var type, var member]) return null;
        int head = lines.FindIndex(line => Regex.IsMatch(line, $@"\b(class|record|struct) {type}\b"));
        if (head >= 0)
        {
            int field = lines.FindIndex(head, line => Regex.IsMatch(line, $@"^\s*private .*\b{member}\b\s*(?:[;=(]|$)"));
            if (field >= 0) Change(field, lines[field].Swap("private ", "internal "));
        }
        else
        {
            string protectedMember = $@"(?m)^([ \t]*)protected (?!internal\b)(?=[^\n]*\b{member}\b[ \t]*(?:[;=(]|\r?$))";
            ChangeOthers($@"\b(class|record|struct) {type}\b", protectedMember, "$1protected internal ");
        }

        return null;
    }

    /// <summary>The type of a member that was opened to its package.</summary>
    string? OpenType()
    {
        if (says.Find(@"(?:type|parameter type) '(?:[\w.<>]+\.)?(\w+)(?:<.*?>)?' is less accessible") is not [_, var type]) return null;
        int head = lines.FindIndex(line => Regex.IsMatch(line, $@"^\s*protected (?!internal\b).*\b(class|record|struct|interface|enum) {type}\b"));
        if (head >= 0) Change(head, lines[head].Swap("protected ", "protected internal "));
        return null;
    }

    /// <summary>Java's package-private base of a public class.</summary>
    string? PublishBase()
    {
        if (says.Find(@"base class '(?:[\w.]+\.)?(\w+)") is [_, var type])
            ChangeOthers($@"^internal (abstract )?class {type}\b", $@"(?m)^internal ((?:abstract )?class {type}\b)", "public $1");
        return null;
    }

    /// <summary>The type arguments that the compiler cannot find out.</summary>
    string? NameTypes()
    {
        if (says.Find(@"Matchers\.(\w+)<T>\(params T\[\]\)") is [_, var matcher] && after.StartsWith(matcher + "("))
            return $"{before}{matcher}<object>{after[matcher.Length..]}"; // of several types
        if (says.Contains("'Set.Of<T>") && after.StartsWith("Of()")) return $"{before}Of<object>(){after["Of()".Length..]}";
        if (Regex.IsMatch(says, @"'(ListUtils|Set)\.Of<T>") && after.StartsWith("Of(")
            && before.Find(@"^\s*(?:return |(?:I?List|I?Set)<([^=]*)> \w+ = )(?:ListUtils|Set)\.$") is [_, var declared])
        {
            // the type its receiver has
            const string Method = @"^\s*(?:(?:public|internal|protected|private|static|override|virtual) )+(?:I?List|I?Set)<(.*)> \w+\(";
            string? type = declared != "" ? declared : lines.Take(at).TakeLast(39).Reverse().Select(line => line.Find(Method)?[1]).FirstOrDefault(found => found != null);
            return type == null ? null : $"{before}Of<{type}>{after["Of".Length..]}";
        }

        if (!says.Contains("IOContext.Hints<T>")) return null;
        if (Line.Find(@"(\w+)\.Hints\(typeof\((\w+)\)\)\.FindFirst\(\)\.OrElse\(null\)") is not [var all, var context, var hint]) return null;
        for (int i = Math.Max(0, at - 5); i < at; i++) lines[i] = Regex.Replace(lines[i], $@"\b{hint}(?= \w+\(\))", $"{hint}?");
        return Line.Replace(all, $"{context}.Hints().OfType<{hint}>().Select(hint => ({hint}?)hint).FirstOrDefault()");
    }

    /// <summary>The methods of an enum, which are in a class beside it.</summary>
    string? CallUtils()
    {
        if (says.Find(@"^'(?:[\w.]+\.)?(\w+)' does not contain") is not [_, var type] || !before.EndsWith(type + ".")) return null;
        return Files($@"class {type}Utils\b", "*.cs") is [] ? null : $"{before[..^1]}Utils.{after}";
    }

    string? CallProperty()
    {
        if (says.Find(@"^'(?:[\w.]+\.)?(\w+)(?:<.*?>)?' does not contain a definition for '(\w+)'") is [_, var type, var member]
            && ReadComponent(type, member) is { } read) return read;
        const string Collections = @"^'(?:[\w.]+\.)?(?:I?List|I?Collection|(?:I|Concurrent|Sorted)?Dictionary|HashSet|ISet|Queue|LinkedList)<";
        return after.StartsWith("Size()") && Regex.IsMatch(says, Collections) ? $"{before}Count{after["Size()".Length..]}" : null;
    }

    /// <summary>A map's get(key), null for one that is not there. <see cref="IndexList"/> undoes it for a list.</summary>
    string? ReadDictionary(string type) =>
        after.StartsWith("Get(") && says.Contains("'Get'") && Regex.IsMatch(says, type) ? $"{before}GetValueOrDefault({after["Get(".Length..]}" : null;

    string? IndexList()
    {
        if (!says.Contains("'GetValueOrDefault'") && !says.Contains("CollectionUtils.GetValueOrDefault<")) return null;
        const string Call = @"GetValueOrDefault\(((?:[^()]|\([^()]*\))*)\)";
        if (after.Contains("GetValueOrDefault(") && (before + after.Split("GetValueOrDefault(")[0]).Find(@"(\w+)\.$") is [_, var map]
            && Regex.IsMatch(Text, $@"Dictionary<[^;=()]*>\??\s+{map}\b")) return before + after.Swap(@"GetValueOrDefault\(", "GetValueOrDefaultNullable(");
        if (after.StartsWith("GetValueOrDefault(")) return before.TrimEnd('.') + after.Swap($"^{Call}", "[$1]");
        return says.Contains("'GetValueOrDefault'") && after.Contains(".GetValueOrDefault(") ? before + after.Swap($@"\.{Call}", "[$1]") : null;
    }

    /// <summary>A method returns what it declares as a class, and Java as an interface.</summary>
    string? ReturnInterface()
    {
        if (after.StartsWith("return ") || !Line.TrimStart().StartsWith("return ") || says.Find("to '" + Generic) is not [_, var type]) return null;
        for (int i = at - 1; i >= Math.Max(0, at - 39); i--)
        {
            if (!Regex.IsMatch(lines[i], $@"(?<![\w.]){type}<[^=]*\w+\([^=;]*\)$")) continue;
            Change(i, lines[i].Swap($@"(?<![\w.]){type}<", Interfaces[type]));
            break;
        }

        return Line;
    }

    /// <summary>A variable is declared as the class, and gets the interface.</summary>
    string? DeclareInterface() => says.Find("to '" + Generic) is [_, var type] && Regex.IsMatch(Line, $@"^[^=(]*(?<![\w.]){type}<[^=(]*=")
        ? Line.Swap($@"(?<![\w.]){type}<", Interfaces[type]) : null;

    string? CastClone() =>
        says.Find("^Cannot implicitly convert type 'object' to '([^']+)'") is [_, var type] && after.Contains(".Clone()") ? $"{before}({type}){after}" : null;

    string? UnboxValue() => says.Find(@"^'(long|int|float|double)' does not contain a definition for '(\w+)Value'") is [_, var type, var method]
        && type == method.ToLowerInvariant() ? before + after.Swap($@"\.{method}Value\(\)", "") : null;

    string? FitArgument()
    {
        if (Regex.IsMatch(after, @"^new \w+<>\(") && says.Find(@"to '(?:[\w.]+\.)?\w+<([\w.<>, ]+)>'") is [_, var types])
            return before + after.Swap("<>", $"<{Regex.Replace(types, @"\b\w+\.", "")}>"); // the diamond of an argument
        if (says.Contains("from 'Lucene.Support.Future<Lucene.Support.JavaVoid>' to 'Lucene.Support.Future<object>'"))
        {
            // what a Runnable gives: Future<?>
            for (int i = Math.Max(0, at - 58); i < Math.Min(lines.Count, at + 61); i++)
            {
                if (lines[i].Contains("Future<object>") && Depth(lines[i]) >= 8) Change(i, lines[i].Replace("Future<object>", "Future<JavaVoid>"));
            }

            return null;
        }

        if (after.StartsWith("Set.Of<object>()") && says.Find(@"to 'System\.Collections\.Generic\.(?:HashSet|ISet)<(.+)>'") is [_, var type])
            return $"{before}Set.Of<{type}>(){after["Set.Of<object>()".Length..]}";
        return says.Contains("from 'method group' to 'System.IDisposable'") ? before + after.Swap(@"^[\w.@]+(?=[,)])", "WrapperUtils.Create($0)") : null;
    }

    /// <summary>A local that Java may declare in an inner block and later in an outer one: the inner one gets another name to the end of its block.</summary>
    string? Rename()
    {
        if (says.Find(@"named '(\w+)'") is not [_, var name]) return null;
        string text = Text, other = Enumerable.Range(1, 98).Select(number => $"{name}{number}").First(free => !Regex.IsMatch(text, $@"\b{free}\b"));
        bool header = Regex.IsMatch(lines[at], @"^\s*(for|foreach|using|catch)\b");
        for (int i = at, depth = 0; i < lines.Count; i++)
        {
            depth += lines[i].Count(c => c == '{') - lines[i].Count(c => c == '}');
            bool last = depth < 0 || header && depth == 0 && i > at && lines[i].Contains('}');
            lines[i] = Regex.Replace(lines[i], $@"""(?:\\.|[^""\\])*""|(?<![\w.@]){name}\b(?!\s*:)", match => match.Value == name ? other : match.Value);
            if (last) break;
        }

        return lines[at];
    }

    /// <summary>A constant of an enum in a switch: qualified as its nearest neighbour is, or by the one enum that has all of them.</summary>
    string? QualifyConstant()
    {
        if (!Regex.IsMatch(Line, @"^\s*(case )?[A-Z][A-Z0-9_]*(:| =>)")) return null;
        IEnumerable<(int Distance, string Name)> Near(int distance, string pattern) => lines.Index().Where(line => Math.Abs(line.Index - at) <= distance)
            .Select(line => (Math.Abs(line.Index - at), line.Item.Find(pattern)?[1]!)).Where(found => found.Item2 != null);
        string? neighbour = Near(60, @"^\s*(?:case )?((?:[A-Z]\w*\.)+)[A-Z][A-Z0-9_]*(?::| =>)").Order().FirstOrDefault().Name;
        if (neighbour != null) return before + neighbour + after;
        string[] constants = [.. Near(12, @"^\s*(?:case )?([A-Z][A-Z0-9_]*)(?::| =>)").Select(found => found.Name)];
        return Enum(constants) is { } type ? $"{before}{type}.{after}" : null;
    }

    /// <summary>The one enum of ours that has all these constants.</summary>
    static string? Enum(string[] constants)
    {
        if (enums == null)
        {
            enums = [];
            foreach (string file in Files(@"\benum [A-Z]", "Lucene*.cs"))
            {
                string code = Regex.Replace(File.ReadAllText(file), @"//[^\n]*|/\*.*?\*/", "", RegexOptions.Singleline);
                foreach (Match match in Regex.Matches(code, @"\benum (\w+)[^{;]*\{(.*?)\}", RegexOptions.Singleline))
                {
                    if (!enums.TryGetValue(match.Groups[1].Value, out HashSet<string>? names)) enums[match.Groups[1].Value] = names = [];
                    names.UnionWith(Regex.Matches(match.Groups[2].Value, @"\b[A-Z][A-Z0-9_]*\b").Select(name => name.Value));
                }
            }
        }

        string[] fit = [.. enums.Where(entry => entry.Value.IsSupersetOf(constants)).Select(entry => entry.Key)];
        return constants.Length > 0 && fit.Length == 1 ? fit[0] : null;
    }

    /// <summary>A Java accessor of what is a component of a record here, or a field.</summary>
    string? ReadComponent(string type, string method)
    {
        if (!after.StartsWith(method + "()")) return null;
        string name = char.ToLowerInvariant(method[0]) + method[1..], record = $@"\brecord (class |struct )?{type}\b";
        bool component = Regex.IsMatch(Run("git", "grep", "-hE", "--untracked", record, "--", "*.cs").StandardOutput, $@"{record}[^(]*\([^)]*\b{name}\b")
            || Files($@"\bclass {type}\b", "*.cs").Any(file => Regex.IsMatch(File.ReadAllText(file), $@"\b(public|internal) readonly [\w.<>\[\]]+ {name};"));
        return component ? before + name + after[(method.Length + "()".Length)..] : null;
    }

    void Change(int line, string text)
    {
        lines[line] = text;
        count++;
        if (line == at) (before, after) = (text, "");
    }

    /// <summary>Replaces something in the other files that contain a pattern.</summary>
    void ChangeOthers(string which, [System.Diagnostics.CodeAnalysis.StringSyntax("Regex")] string what, string with)
    {
        foreach (string file in Files(which, "Lucene*.cs").Where(file => Path.GetFullPath(file) != Path.GetFullPath(path)))
        {
            byte[] old = File.ReadAllBytes(file);
            byte[] now = Encoding.UTF8.GetBytes(Regex.Replace(Encoding.UTF8.GetString(old), what, with));
            if (now.AsSpan().SequenceEqual(old)) continue;
            File.WriteAllBytes(file, now);
            count++;
        }
    }

    /// <summary>The files that contain a pattern.</summary>
    static string[] Files(string pattern, string which) => Lines(Run("git", "grep", "-lE", "--untracked", pattern, "--", which).StandardOutput);

    static int Depth(string line) => line.Length - line.TrimStart().Length;
}
