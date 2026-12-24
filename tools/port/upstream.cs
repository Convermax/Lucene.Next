#!/usr/bin/env dotnet
#:include shared/Tool.cs
#:include shared/Modules.cs
#:include shared/Tables.cs
#:include shared/Twins.cs

// Follows Java Lucene: what is new on the line we mirror, on main, and among the open issues and pull requests, against what we
// decided about each. docs/port/upstream.md says what to do with it.
//
// usage, from the root of a checkout of the port:
//   dotnet tools/port/upstream.cs fetch                               the open issues, the open pull requests with their code, both Java lines: a minute
//   dotnet tools/port/upstream.cs news                                what the next round has to do; writes the verdicts that need nobody
//   dotnet tools/port/upstream.cs show <id>...                        all there is about an item, to judge it
//   dotnet tools/port/upstream.cs note <id> <what> <verdict> <note>   writes a verdict into docs/port/upstream.tsv
//   dotnet tools/port/upstream.cs note <file>                         the same for many: these four on a line each, with tabs between them
//   dotnet tools/port/upstream.cs range <number>                      the commits of a pull request, as apply-java.cs wants them
//
// An id is the number of an issue or a pull request of apache/lucene, or net-<number> for one of apache/lucenenet.

using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

const string Mirrored = "branch_11x", Main = "main", Mark = "Ahead of Java: #";
const string History = "../lucene"; // only saves downloading it again
string data = Path.GetFullPath(Path.Combine(Git("rev-parse", "--path-format=absolute", "--git-common-dir").Trim(), "../.tmp/port/upstream"));
string clone = Path.Combine(data, "lucene.git");
JsonSerializerOptions json = new(JsonSerializerDefaults.Web) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

switch (args)
{
    case ["fetch"]: Fetch(); break;
    case ["news"]: News(); break;
    case ["show", _, ..]: Show(args[1..]); break;
    case ["note", var file]: Note([.. File.ReadLines(file).Where(line => line.Trim() != "").Select(line => line.Split('\t'))]); break;
    case ["note", _, _, _, _]: Note(args[1..]); break;
    case ["range", var number]: Console.WriteLine($"{Base(number)}..refs/pull/{number}"); break;
    default: throw Usage();
}

void Fetch()
{
    if (!Directory.Exists(clone))
    {
        Directory.CreateDirectory(data);
        Git("clone", "-q", "--bare", "--shared", "--no-tags", History, clone);
        Java("remote", "add", "github", "https://github.com/apache/lucene.git");
    }

    Dictionary<string, Item> found = GitHub.Open();
    Console.WriteLine($"{found.Count} open: {Counts(found.Select(entry => (IsNet(entry.Key) ? "Lucene.NET " : "") + entry.Value.Kind))}");
    IEnumerable<string> heads = new[] { Mirrored, Main }.Select(branch => $"+refs/heads/{branch}:refs/heads/{branch}");
    IEnumerable<string> pulls = found.Where(entry => HasCode(entry.Key, entry.Value)).Select(entry => $"+refs/pull/{entry.Key}/head:refs/pull/{entry.Key}");
    foreach (string[] some in heads.Concat(pulls).Chunk(150)) Java(["fetch", "-q", "--no-tags", "--no-write-fetch-head", "github", .. some]);
    Save("open.json", found);

    IEnumerable<Verdict> gone = Verdicts.Read().Values.Where(row => row.Follows && row.Kind != "commit" && !found.ContainsKey(row.Id));
    Save("closed.json", GitHub.Closed(gone.Select(row => row.Id)));
}

void News()
{
    OrderedDictionary<string, Verdict> table = Verdicts.Read();
    Dictionary<string, Item> items = Load<Item>("open.json");
    List<JavaCommit> ledger = Ledger.Read();
    HashSet<string> early = [.. table.Values.Where(row => row.Decision == "taken").Select(row => row.Id)];

    Console.WriteLine($"== {Mirrored}, commits to port ({Java("log", "-1", "--format=%h of %cs", Mirrored).Trim()})");
    foreach (Commit commit in Commits(ledger[^1].Hash, Mirrored).ExceptBy(ledger.Select(row => row.Hash), commit => commit.Hash))
        Console.WriteLine(commit + (early.Contains(commit.Id) ? "   <-- WE HAVE IT ALREADY" : ""));
    JavaCommit[] todo = [.. ledger.Where(row => row.Status == "todo")];
    if (todo.Length > 0) Print("still to do in the ledger:", todo.Select(row => $"{row.Hash} {row.Title}"));

    // A commit that was picked over may have a number of its own, and names the first in its text
    string fork = Java("merge-base", Main, Mirrored).Trim();
    string[] titles = [.. ledger.Select(row => row.Title)];
    HashSet<string> there = [.. Commit.Numbers(Java("log", "--format=%s %b", $"{fork}..{Mirrored}")), .. titles.SelectMany(Commit.Numbers), .. titles];
    Console.WriteLine($"\n== {Main}, commits that {Mirrored} does not have, not judged yet");
    foreach (Commit commit in Commits(fork, Main).Where(commit => !there.Contains(commit.Number ?? commit.Title) && !table.ContainsKey(commit.Id)))
        Console.WriteLine(commit);

    Twins twins = new(built: true);
    string[] fresh = [.. items.Keys.Where(id => !table.ContainsKey(id))];
    var ruled = fresh.AsParallel().AsOrdered().Select(id => (Id: id, Rule: ByRule(id, items[id], twins)))
        .Where(entry => entry.Rule != null).ToDictionary(entry => entry.Id, entry => entry.Rule!.Value);
    foreach ((string id, (string what, string note)) in ruled)
        table[id] = Judge(id, what, "no", note, items[id].Kind, items[id].Version, items[id].Title);
    if (ruled.Count > 0) Verdicts.Write(table.Values);
    Console.WriteLine($"\n== new and not judged yet: {fresh.Length - ruled.Count}; {ruled.Count} more were nothing we have");
    foreach (string id in fresh.Where(id => !ruled.ContainsKey(id)).OrderByDescending(id => items[id].CreatedAt))
        Console.WriteLine($"{id,9} {items[id].Kind,-5} {items[id].CreatedAt:yyyy-MM-dd} {Cut(items[id].Title, 120)}");

    Console.WriteLine("\n== changed since we judged them");
    foreach (Verdict row in table.Values.Where(row => row.Follows && items.TryGetValue(row.Id, out Item? item) && item.Version != row.Version))
        Console.WriteLine($"{row.Id,9} {row.Decision,-5} {row.Version} -> {items[row.Id].Version}  {Cut(row.Title, 90)}");

    Console.WriteLine("\n== closed since we judged them");
    foreach ((string id, Ending end) in Load<Ending>("closed.json"))
    {
        if (!table.TryGetValue(id, out Verdict? row) || !row.Follows) continue;
        string by = string.Join(", ", (end.ClosedByPullRequestsReferences?.Nodes ?? []).Select(pull => $"#{pull.Number} ({pull.State.ToLower()})"));
        string how = $"{end.State.ToLower()} {end.StateReason?.ToLower()} {end.ClosedAt:yyyy-MM-dd} {end.MergeCommit?.Oid[..11]} {by}";
        Console.WriteLine($"{id,9} {row.Decision,-5} {how}  {Cut(row.Title, 90)}");
    }

    string marks = Run("git", "grep", "-hE", Mark, "--", "*.cs").StandardOutput;
    HashSet<string> marked = [.. Regex.Matches(marks, Mark + @"(\d+)").Select(match => match.Groups[1].Value)];
    string[] silent = [.. early.Except(marked).Where(id => table[id].What != "test" && !table[id].Note.StartsWith("by #")).Order()]; // an issue names its pull
    if (silent.Length > 0) Console.WriteLine($"\n== taken, but no place in the code says so: {string.Join(' ', silent)}");
    string[] strange = [.. marked.Except(early).Order()];
    if (strange.Length > 0) Console.WriteLine($"\n== marked in the code as ours, but not \"taken\" in the table: {string.Join(' ', strange)}");
}

// The verdicts that need nobody: nothing of what we have is touched
(string What, string Note)? ByRule(string id, Item item, Twins twins)
{
    if (HasCode(id, item))
    {
        (List<string> ours, List<string> added, List<string> others) = Touched(id, twins);
        if (ours.Count + added.Count > 0) return null;
        IEnumerable<string> folders = others.Select(path => Regex.Match(path, "^lucene/(analysis/[^/]+|[^/]+)/|^[^/]+").Value);
        string[] places = [.. folders.Select(folder => folder.Replace("lucene/", "").TrimEnd('/')).Distinct().Order().Take(5)];
        return ("other", places.Length > 0 ? $"touches nothing we have, only {string.Join(", ", places)}" : "only the list of changes");
    }

    if (item.Kind == "pull") return null;
    string[] labels = [.. item.Labels.Nodes.Select(label => label.Name)], known = ["core", "analysis", "quer", "test-framework", "misc", "codecs"];
    string[] modules = [.. labels.Where(name => name.StartsWith("module:")).Select(name => name["module:".Length..]).Distinct().Order()];
    if (modules.Length > 0) return modules.Any(module => known.Any(module.StartsWith)) ? null : ("other", $"not in our build: {string.Join(", ", modules)}");
    bool tools = labels.Any(name => name == "website" || name.StartsWith("tool:"));
    return tools ? ("build", "only the website, the build or the tools of the Java project") : null;
}

void Show(string[] ids)
{
    OrderedDictionary<string, Verdict> table = Verdicts.Read();
    Dictionary<string, Item> items = Load<Item>("open.json");
    Twins twins = new(built: true);
    foreach (string id in ids)
    {
        if (!items.TryGetValue(id, out Item? item)) throw Stop($"{id} is not open");
        string labels = string.Join(", ", item.Labels.Nodes.Select(label => label.Name).DefaultIfEmpty("no labels"));
        string review = string.IsNullOrEmpty(item.ReviewDecision) ? "" : $", review: {item.ReviewDecision}", draft = item.IsDraft ? ", draft" : "";
        string dates = $"opened {item.CreatedAt:yyyy-MM-dd}, last update {item.UpdatedAt:yyyy-MM-dd}";
        Console.WriteLine($"#{id} {item.Title}\n{item.Kind} by {item.By}, {dates}, {labels}{review}{draft}");
        if (table.TryGetValue(id, out Verdict? row)) Console.WriteLine($"our verdict of {row.Reviewed}: {row.Decision} ({row.What}). {row.Note}");
        Console.WriteLine($"\n{Regex.Replace(item.Body ?? "", "(?s)<!--.*?-->", "").Replace("\r", "").Trim()}\n");
        IEnumerable<Remark> talk = item.Comments.Nodes.Where(comment => comment.By != "github-actions")
            .Concat((item.Reviews?.Nodes ?? []).Where(comment => comment.Body != "" || comment.State != "COMMENTED"));
        foreach (Remark remark in talk.OrderBy(remark => remark.CreatedAt).ThenBy(remark => remark.By))
            Console.WriteLine($"--- {remark}\n{remark.Body.Trim()}\n");
        if (!HasCode(id, item)) continue;
        (List<string> ours, List<string> added, List<string> others) = Touched(id, twins);
        Print("ours:", ours);
        Print("new in Java:", added);
        Print("not in our build:", others.Take(20));
        Console.WriteLine(Java(["diff", "--no-renames", Base(id), $"refs/pull/{id}", "--", .. Modules.Sources]));
    }
}

void Note(params string[][] lines)
{
    OrderedDictionary<string, Verdict> table = Verdicts.Read();
    Dictionary<string, Item> items = Load<Item>("open.json");
    Dictionary<string, Commit> commits = [];
    foreach (Commit commit in Commits(Java("merge-base", Main, Mirrored).Trim(), Main)) commits.TryAdd(commit.Id, commit);
    foreach (string[] line in lines)
    {
        if (line is not [var id, var what, var decision, var note]) throw Stop($"needs id, what, verdict and note: {string.Join('\t', line)}");
        table[id] = items.TryGetValue(id, out Item? item) ? Judge(id, what, decision, note, item.Kind, item.Version, item.Title)
            : commits.TryGetValue(id, out Commit? commit) ? Judge(id, what, decision, note, "commit", commit.Hash, commit.Title)
            : table.TryGetValue(id, out Verdict? row) ? Judge(id, what, decision, note, row.Kind, row.Version, row.Title)
            : throw Stop($"{id} is neither open nor in the table");
    }

    Verdicts.Write(table.Values);
    Console.WriteLine($"{lines.Length} written; {Counts(table.Values.Select(row => row.Decision))}");
}

static Verdict Judge(string id, string what, string decision, string note, string kind, string version, string title)
{
    if (!Verdict.Whats.Contains(what)) throw Stop($"{id}: '{what}' is none of {string.Join(", ", Verdict.Whats)}");
    if (!Verdict.Decisions.Contains(decision)) throw Stop($"{id}: '{decision}' is none of {string.Join(", ", Verdict.Decisions)}");
    return new(id, kind, what, decision, $"{DateTime.Today:yyyy-MM-dd}", version, note, title);
}

string Java(params IEnumerable<string> arguments) => Git(["-C", clone, .. arguments]);

string Base(string number) => Run("git", "-C", clone, "merge-base", Main, $"refs/pull/{number}").StandardOutput.Trim();

IEnumerable<Commit> Commits(string since, string branch) =>
    Lines(Java(["log", "--reverse", "--no-merges", "--format=%h%x09%cs%x09%s", $"{since}..{branch}", "--", .. Modules.Sources]))
        .Select(line => line.Split('\t', 3)).Select(cells => new Commit(cells[0], cells[1], cells[2]));

// What a pull request changes: files of ours, new files in our modules, and the rest
(List<string> Ours, List<string> Added, List<string> Others) Touched(string number, Twins twins)
{
    if (Base(number) is not { Length: > 0 } start) return ([], [], ["no common history with main"]);
    (List<string> ours, List<string> added, List<string> others) = ([], [], []);
    foreach (string line in Lines(Java("diff", "--name-status", "--no-renames", start, $"refs/pull/{number}")))
    {
        string path = line.Split('\t', 2)[1];
        if (twins.Of(path) is [var twin, ..]) ours.Add(twin);
        else if (line.StartsWith('A') && path.EndsWith(".java") && Modules.Sources.Any(source => path.StartsWith(source + "/"))) added.Add(path);
        else if (!path.EndsWith("CHANGES.txt")) others.Add(path);
    }

    return (ours, added, others);
}

void Save<T>(string name, Dictionary<string, T> items) => File.WriteAllText(Path.Combine(data, name), JsonSerializer.Serialize(items, json));

Dictionary<string, T> Load<T>(string name) => JsonSerializer.Deserialize<Dictionary<string, T>>(File.ReadAllText(Path.Combine(data, name)), json)!;

static bool IsNet(string id) => id.StartsWith("net-");

static bool HasCode(string id, Item item) => item.Kind == "pull" && !IsNet(id);

static string Counts(IEnumerable<string> kinds) => string.Join(", ", kinds.CountBy(kind => kind).Select(count => $"{count.Value} {count.Key}"));

static string Cut(string text, int length) => text.Length > length ? text[..length] : text;

static void Print(string head, IEnumerable<string> lines) => Console.WriteLine(string.Join("\n  ", lines.Prepend(head)));

/// <summary>A commit in the clone of Java's repository. The last number in its title is that of its pull request.</summary>
sealed record Commit(string Hash, string Date, string Title)
{
    public string? Number => Numbers(Title).LastOrDefault();

    public string Id => Number ?? Hash;

    public override string ToString() => $"{Hash} {Date} {Title}";

    public static IEnumerable<string> Numbers(string text) => Regex.Matches(text, @"#(\d+)").Select(match => match.Groups[1].Value);
}

/// <summary>An open issue or pull request, as GitHub describes it.</summary>
sealed record Item(int Number, string Title, string? Body, DateTime CreatedAt, DateTime UpdatedAt, Person? Author, Connection<Label> Labels,
    Connection<Remark> Comments, Connection<Remark>? Reviews, bool IsDraft, string? ReviewDecision, string? HeadRefOid)
{
    public string Kind => HeadRefOid == null ? "issue" : "pull";

    /// <summary>What changes when there is something new to read.</summary>
    public string Version => HeadRefOid?[..8] ?? $"{Comments.TotalCount} comments";

    public string By => Author?.Login ?? "ghost";
}

/// <summary>How an issue or a pull request ended.</summary>
sealed record Ending(string State, string? StateReason, DateTime? ClosedAt, Merge? MergeCommit, Connection<Pull>? ClosedByPullRequestsReferences);

sealed record Connection<T>(T[] Nodes, int TotalCount);
sealed record Person(string Login);
sealed record Label(string Name);
sealed record Merge(string Oid);
sealed record Pull(int Number, string State);
sealed record Remark(Person? Author, DateTime CreatedAt, string Body, string? State)
{
    public string By => Author?.Login ?? "ghost";

    public override string ToString() => $"{CreatedAt:yyyy-MM-dd} {By}{(State == null ? "" : $" ({State.ToLower()})")}";
}

/// <summary>Asks GitHub, through its own program.</summary>
static class GitHub
{
    const string Comments = "comments(last: 12) { totalCount nodes { author { login } createdAt body } }";
    const string Issue = $"number title body createdAt updatedAt author {{ login }} labels(first: 30) {{ nodes {{ name }} }} {Comments}";
    const string Pull = $"{Issue} isDraft headRefOid reviewDecision reviews(last: 12) {{ totalCount nodes {{ author {{ login }} state createdAt body }} }}";
    const string Ending = """
        ... on PullRequest { state closedAt mergeCommit { oid } }
        ... on Issue { state stateReason closedAt closedByPullRequestsReferences(first: 5, includeClosedPrs: true) { nodes { number state } } }
        """;

    /// <summary>All that is open in both projects, by its id.</summary>
    public static Dictionary<string, Item> Open()
    {
        const string Counts = "issues(states: OPEN) { totalCount } pullRequests(states: OPEN) { totalCount }";
        JsonNode counts = Ask($$"""
            { lucene: repository(owner: "apache", name: "lucene") { {{Counts}} } lucenenet: repository(owner: "apache", name: "lucenenet") { {{Counts}} } }
            """);
        var parts =
            from project in new[] { "lucene", "lucenenet" }
            from kind in new[] { "issues", "pullRequests" }
            from direction in new[] { "ASC", "DESC" } // from both ends at the same time
            let half = (int)counts[project]![kind]!["totalCount"]! / 2 + 1
            select Task.Run(() => (Prefix: project == "lucene" ? "" : "net-", Items: Pages(project, kind, direction, half)));
        Dictionary<string, Item> found = [];
        foreach ((string prefix, List<Item> items) in Task.WhenAll(parts).Result)
        {
            foreach (Item item in items) found[prefix + item.Number] = item;
        }

        return found;
    }

    static List<Item> Pages(string project, string kind, string direction, int count)
    {
        (string fields, int size) = kind == "issues" ? (Issue, 50) : (Pull, 25);
        List<Item> items = [];
        for (string? cursor = null; items.Count < count;)
        {
            JsonNode page = Ask($$"""
                query($cursor: String) { repository(owner: "apache", name: "{{project}}") {
                  {{kind}}(states: OPEN, first: {{size}}, after: $cursor, orderBy: { field: CREATED_AT, direction: {{direction}} }) {
                    pageInfo { hasNextPage endCursor } nodes { {{fields}} } } } }
                """, cursor)["repository"]![kind]!;
            items.AddRange(page["nodes"].Deserialize<Item[]>(JsonSerializerOptions.Web)!);
            if (!(bool)page["pageInfo"]!["hasNextPage"]!) break;
            cursor = (string)page["pageInfo"]!["endCursor"]!;
        }

        return items;
    }

    /// <summary>How these ended, which are not open any more.</summary>
    public static Dictionary<string, Ending> Closed(IEnumerable<string> ids)
    {
        Dictionary<string, Ending> found = [];
        foreach (IGrouping<string, string> project in ids.GroupBy(id => id.StartsWith("net-") ? "net-" : ""))
        {
            foreach (string[] some in project.Select(id => id[project.Key.Length..]).Chunk(40))
            {
                string questions = string.Join('\n', some.Select(number => $"n{number}: issueOrPullRequest(number: {number}) {{ {Ending} }}"));
                JsonNode answers = Ask($$"""{ repository(owner: "apache", name: "{{(project.Key == "" ? "lucene" : "lucenenet")}}") { {{questions}} } }""")["repository"]!;
                foreach (string number in some) found[project.Key + number] = answers["n" + number].Deserialize<Ending>(JsonSerializerOptions.Web)!;
            }
        }

        return found;
    }

    static JsonNode Ask(string query, string? cursor = null)
    {
        for (int attempt = 1; ; attempt++)
        {
            ProcessTextOutput done = Run("gh", ["api", "graphql", "-f", $"query={query}", .. cursor == null ? [] : new[] { "-f", $"cursor={cursor}" }]);
            if (done.ExitStatus.ExitCode == 0) return JsonNode.Parse(done.StandardOutput)!["data"]!;
            if (attempt == 6) throw Stop(done.StandardError);
            Thread.Sleep(TimeSpan.FromSeconds(3 * attempt));
        }
    }
}
