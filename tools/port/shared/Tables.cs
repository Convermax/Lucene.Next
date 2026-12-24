using System.Text.RegularExpressions;

/// <summary>A commit of Java, and what became of it here.</summary>
sealed record JavaCommit(string Hash, string Date, string Modules, string MainLines, string TestLines, string Status, string Note, string Title);

/// <summary>docs/port/delta.tsv, in the order of Java's history.</summary>
static class Ledger
{
    static readonly Table Table = new("docs/port/delta.tsv", "commit", "date", "modules", "main_lines", "test_lines", "status", "note", "title");

    public static List<JavaCommit> Read() => [.. Table.Read().Select(row => new JavaCommit(row[0], row[1], row[2], row[3], row[4], row[5], row[6], row[7]))];

    public static void Write(IEnumerable<JavaCommit> rows) =>
        Table.Write(rows.Select(row => new[] { row.Hash, row.Date, row.Modules, row.MainLines, row.TestLines, row.Status, row.Note, row.Title }));
}

/// <summary>An issue, a pull request or a commit of Java's main, and what we decided about it.</summary>
sealed record Verdict(string Id, string Kind, string What, string Decision, string Reviewed, string Version, string Note, string Title)
{
    public static readonly string[] Whats = ["bug", "speed", "memory", "feature", "api", "format", "cleanup", "test", "docs", "build", "other"];
    public static readonly string[] Decisions = ["take", "taken", "wait", "have", "no", "merged"];

    /// <summary>Whether a change on Java's side can overturn it.</summary>
    public bool Follows => Decision is "take" or "taken" or "wait";
}

/// <summary>docs/port/upstream.tsv, in the order of the numbers, those of Lucene.NET last.</summary>
static class Verdicts
{
    static readonly Table Table = new("docs/port/upstream.tsv", "id", "kind", "what", "verdict", "reviewed", "version", "note", "title");

    public static OrderedDictionary<string, Verdict> Read() =>
        new(Table.Read().Select(row => KeyValuePair.Create(row[0], new Verdict(row[0], row[1], row[2], row[3], row[4], row[5], row[6], row[7]))));

    public static void Write(IEnumerable<Verdict> rows) =>
        Table.Write(rows.OrderBy(row => row.Id.StartsWith("net-")).ThenBy(row => long.Parse(Regex.Replace(row.Id, @"\D", "")))
            .Select(row => new[] { row.Id, row.Kind, row.What, row.Decision, row.Reviewed, row.Version, row.Note, row.Title }));
}

/// <summary>A file with a line of names and a line for each row, tabs between the cells.</summary>
sealed class Table(string place, params string[] columns)
{
    public IEnumerable<string[]> Read() => File.ReadLines(place).Skip(1).Select(line => line.Split('\t'));

    public void Write(IEnumerable<string[]> rows) => File.WriteAllText(place, string.Concat(rows.Prepend(columns).Select(Line)));

    static string Line(string[] cells) => string.Join('\t', cells.Select(cell => Regex.Replace(cell, @"\s+", " ").Trim())) + '\n';
}
