using System.Text.RegularExpressions;

/// <summary>Our C# files, by project, folder and name, so that the twin of a Java file can be found.</summary>
sealed partial class Twins
{
    readonly OrderedDictionary<(string? Project, string Folder, string Name), List<string>> files = [];

    /// <param name="built">only the files that are in the build</param>
    public Twins(bool built = false)
    {
        Regex[] left = built ? [.. Excluded()] : [];
        foreach (string path in Lines(Git("ls-files", "*.cs")).Where(path => path.Contains('/') && !left.Any(rule => rule.IsMatch(path))))
        {
            string[] parts = path.Split('/');
            // a file beside the project file is in the package that the project is named after
            string folder = parts.Length > 2 ? parts[^2] : Modules.Package(parts[0].Swap(@"^Lucene(\.Tests)?\.?", "").ToLowerInvariant() is { Length: > 0 } rest ? rest : "lucene");
            At(parts[0], folder, parts[^1]).Add(path);
        }
    }

    /// <summary>Our project for a file of Java, null for one we do not have.</summary>
    public static string? Project(string path) => Modules.Of(path) is not { } module ? null
        : path.StartsWith($"lucene/{module}/src/java/") ? Modules.Projects[module]
        : path.StartsWith($"lucene/{module}/src/test/") ? "Lucene.Tests" + Modules.Projects[module]["Lucene".Length..] : null;

    /// <summary>The files for one of Java's; more than one where we have split it. A new file is to be added to them.</summary>
    public List<string> Of(string path) => path.Split('/') is [.., var folder, var name] ? At(Project(path), Modules.Package(folder), name) : [];

    /// <summary>The files for a class of Java's that is only known by its package, whatever the project.</summary>
    public IEnumerable<string> Of(string folder, string name) =>
        files.Where(entry => (entry.Key.Folder, entry.Key.Name) == (Modules.Package(folder).ToLowerInvariant(), name.ToLowerInvariant())).SelectMany(entry => entry.Value);

    List<string> At(string? project, string folder, string file)
    {
        var key = (project, folder.ToLowerInvariant(), Path.GetFileNameWithoutExtension(file).ToLowerInvariant());
        if (!files.TryGetValue(key, out List<string>? found)) files[key] = found = [];
        return found;
    }

    /// <summary>Where a new file goes: its path, its namespace, and a file of ours whose using lines it can have.</summary>
    public (string Target, string Space, string Sibling) Home(string path)
    {
        string project = Project(path)!, module = Modules.Of(path)!;
        string[] rawSegs = path.Split("/src/")[1].Split('/')[4..^1]; // java/org/apache/lucene/..
        string projectSuffix = Modules.Projects[module].StartsWith("Lucene.", StringComparison.Ordinal)
            ? Modules.Projects[module]["Lucene.".Length..]
            : "";
        int skip = module != "core" && rawSegs.Length > 0 && Modules.Package(rawSegs[0]).Equals(projectSuffix, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
        string[] below = [.. rawSegs.Skip(skip).Select(Modules.Package)];

        // how many folders at the end of a path of ours are those of Java
        int Shared(string file) => file.Split('/')[..^1].Reverse().Zip(below.Reverse()).TakeWhile(pair => pair.First.Equals(pair.Second, StringComparison.OrdinalIgnoreCase)).Count();

        string[] ofProject = [.. files.Where(entry => entry.Key.Project == project).SelectMany(entry => entry.Value)];
        string name = $"{Path.GetFileNameWithoutExtension(path)}.cs";
        if (ofProject.MaxBy(Shared) is { } near && Shared(near) > 0) return ($"{near[..near.LastIndexOf('/')]}/{name}", Space(near)!, near);
        string space = "Lucene." + string.Join('.', rawSegs.Select(Modules.Package));
        return (string.Join('/', [project, .. below, name]), space, ofProject.Length > 0 ? ofProject[0] : "");
    }

    /// <summary>The namespace of a file of ours.</summary>
    public static string? Space(string file) => File.ReadAllText(file).Find(@"(?m)^namespace ([\w.]+)")?[1];

    /// <summary>What the projects leave out of the build.</summary>
    static IEnumerable<Regex> Excluded() =>
        from project in Modules.Projects.Values.Concat(Directory.GetDirectories(".", "Lucene.Tests*").Select(folder => Path.GetFileName(folder)))
        from file in Directory.GetFiles(project, "*.csproj")
        from Match rule in Removed.Matches(File.ReadAllText(file))
        from part in rule.Groups[1].Value.Split(';')
        select Wildcards($"{project}/{part.Trim().Replace('\\', '/')}");

    static Regex Wildcards(string path) => new('^' + Regex.Escape(path).Replace(@"\*\*/", "(.*/)?").Replace(@"\*\*", ".*").Replace(@"\*", "[^/]*") + '$');

    [GeneratedRegex("""<Compile Remove="([^"]+)""")]
    private static partial Regex Removed { get; }
}
