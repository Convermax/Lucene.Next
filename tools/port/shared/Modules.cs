/// <summary>Java's modules that we have, each with our project.</summary>
static class Modules
{
    public static readonly OrderedDictionary<string, string> Projects = new()
    {
        ["core"] = "Lucene", ["codecs"] = "Lucene.Codecs", ["facet"] = "Lucene.Facet", ["grouping"] = "Lucene.Grouping", ["highlighter"] = "Lucene.Highlighter", ["join"] = "Lucene.Join", ["memory"] = "Lucene.Memory", ["misc"] = "Lucene.Misc",
        ["queries"] = "Lucene.Queries", ["queryparser"] = "Lucene.QueryParser", ["analysis/common"] = "Lucene.Analysis",
        ["suggest"] = "Lucene.Suggest", ["test-framework"] = "Lucene.TestFramework",
    };

    /// <summary>
    /// Packages that are more than Java's name with a capital: several words, which Java runs together, and those that would be called like one
    /// of our classes and hide it. They are in the plural here, as in Lucene.NET.
    /// </summary>
    static readonly Dictionary<string, string> Packages = new()
    {
        ["bitvectors"] = "BitVectors", ["blockterms"] = "BlockTerms", ["blocktree"] = "BlockTree", ["blocktreeords"] = "BlockTreeOrds",
        ["charfilter"] = "CharFilters", ["charstream"] = "CharStreams", ["cheapbastard"] = "CheapBastard", ["column"] = "Columns", ["commongrams"] = "CommonGrams",
        ["directory"] = "Directories", ["document"] = "Documents", ["docvalues"] = "DocValues", ["facetset"] = "FacetSets", ["intervalfn"] = "IntervalFn", ["matchhighlight"] = "MatchHighlight",
        ["minhash"] = "MinHash", ["mockfile"] = "MockFile", ["mockrandom"] = "MockRandom",
        ["ngram"] = "NGram", ["perfield"] = "PerField", ["queryparser"] = "QueryParsers", ["ramonly"] = "RamOnly", ["range"] = "Ranges",
        ["rangeonrange"] = "RangeOnRange", ["sharedterms"] = "SharedTerms", ["simpletext"] = "SimpleText", ["sortedset"] = "SortedSet",
        ["tokenattributes"] = "TokenAttributes", ["uhighlight"] = "UHighlight", ["uniformsplit"] = "UniformSplit", ["valuesource"] = "ValueSources",
        ["vectorhighlight"] = "VectorHighlight", ["word2vec"] = "Word2Vec", ["writercache"] = "WriterCache",
    };

    /// <summary>Our namespace and folder for a package of Java, both without what is around them.</summary>
    public static string Package(string java) => Packages.GetValueOrDefault(java, char.ToUpperInvariant(java[0]) + java[1..]);

    /// <summary>Where Java keeps their code, for git.</summary>
    public static IEnumerable<string> Sources => Projects.Keys.Select(module => $"lucene/{module}/src");

    /// <summary>The module of a file of Java, null for one we do not have.</summary>
    public static string? Of(string path) => Projects.Keys.FirstOrDefault(module => path.StartsWith($"lucene/{module}/"));
}
