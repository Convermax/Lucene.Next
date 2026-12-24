/// <summary>Java's modules that we have, each with our project.</summary>
static class Modules
{
    public static readonly OrderedDictionary<string, string> Projects = new()
    {
        ["core"] = "Lucene", ["codecs"] = "Lucene.Codecs", ["misc"] = "Lucene.Misc", ["queries"] = "Lucene.Queries",
        ["queryparser"] = "Lucene.QueryParser", ["analysis/common"] = "Lucene.Analysis", ["test-framework"] = "Lucene.TestFramework",
    };

    /// <summary>Where Java keeps their code, for git.</summary>
    public static IEnumerable<string> Sources => Projects.Keys.Select(module => $"lucene/{module}/src");

    /// <summary>The module of a file of Java, null for one we do not have.</summary>
    public static string? Of(string path) => Projects.Keys.FirstOrDefault(module => path.StartsWith($"lucene/{module}/"));
}
