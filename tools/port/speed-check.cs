#!/usr/bin/env dotnet
#:project ../../Lucene/Lucene.csproj
#:project ../../Lucene.Facet/Lucene.Facet.csproj
#:project ../../Lucene.Memory/Lucene.Memory.csproj
#:project ../../Lucene.Highlighter/Lucene.Highlighter.csproj
#:project ../../Lucene.Join/Lucene.Join.csproj
#:project ../../Lucene.Grouping/Lucene.Grouping.csproj
#:project ../../Lucene.Analysis/Lucene.Analysis.csproj
#:project ../../Lucene.Suggest/Lucene.Suggest.csproj
#:project ../../Lucene.QueryParser/Lucene.QueryParser.csproj
#:project ../../Lucene.Queries/Lucene.Queries.csproj
#:include shared/Speed.cs

// Measures how long indexing and the usual searches take, on made-up products whose words are distributed as in real text.
//
// usage: dotnet build tools/port/speed-check.cs -o <folder> [-p:LucenePackage=<version>]     this checkout, or that package
//        dotnet <folder>/speed-check.dll [--docs 200000] [--only <regex>] [--mmap] [--no-vectors] [--sorted] [--threads 1] [--loop <seconds>] [--out <file.tsv>] [--index <folder>]
//        dotnet <folder>/speed-check.dll compare <before.tsv,...> <after.tsv,...>            the fastest run of each
//
// Run two builds in turn, three times or more, and compare all runs of each. --threads lets others search the same at the same
// time: what they share shows as time. --loop repeats what --only names, for a profiler:
// dotnet-trace collect -p <process> --profile dotnet-sampled-thread-time
//
// --index keeps the index, or takes the one that is there, and then builds it once more, sorted by price with --sorted. index-check/SpeedCheck.java does the same on the same index
// with Java's own Lucene, and speed-check-4.8.cs with Lucene.NET 4.8 on an index of the same products: docs/performance.md.

using System.Diagnostics;
using System.Reflection;
using Lucene.Analysis.Standard;
using Lucene.Codecs;
using Lucene.Codecs.Lucene104;
using Lucene.Documents;
using Lucene.Facet;
using Lucene.Facet.Ranges;
using Lucene.Facet.SortedSet;
using Lucene.Facet.Taxonomy;
using Lucene.Facet.Taxonomy.Directories;
using Lucene.Index;
using Lucene.Queries.Function;
using Lucene.Queries.Spans;
using Lucene.QueryParsers.Classic;
using Lucene.Search;
using Lucene.Search.Grouping;
using Lucene.Search.Join;
using Lucene.Search.Similarities;
using Lucene.Search.Suggest;
using Lucene.Search.Suggest.Analyzing;
using Lucene.Search.Suggest.Documents;
using Lucene.Search.UHighlight;
using Lucene.Store;
using static Lucene.Search.BooleanClause;
using Doc = Lucene.Documents.Document;
using Field = Lucene.Documents.Field;
using LDir = Lucene.Store.Directory;

if (args is ["compare", var before, var after])
{
    static Dictionary<string, double[]> Fastest(string files) => files.Split(',').SelectMany(File.ReadLines).Select(line => line.Split('\t'))
        .GroupBy(row => row[0]).ToDictionary(rows => rows.Key, rows => rows.Select(row => row.Skip(1).Select(double.Parse).ToArray()).MinBy(row => row[0])!);
    var old = Fastest(before);
    foreach (var (name, now) in Fastest(after).Where(row => old.ContainsKey(row.Key)))
    {
        double[] was = old[name];
        Console.WriteLine($"{name,-36}{was[0],10:n1}{now[0],10:n1} us{now[0] / was[0],7:n2}x{was[1] / 1024,10:n1}{now[1] / 1024,9:n1} KB{was[2],10:n1}{now[2],9:n1} reads");
    }

    return;
}

Begin($"Lucene {typeof(IndexWriter).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion}",
    [.. AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name!.StartsWith("Lucene")), typeof(IndexWriter).Assembly, typeof(FastTaxonomyFacetCounts).Assembly, typeof(UnifiedHighlighter).Assembly, typeof(Lucene.Index.Memory.MemoryIndex).Assembly, typeof(ToParentBlockJoinQuery).Assembly, typeof(GroupingSearch).Assembly, typeof(SuggestIndexSearcher).Assembly, typeof(Lucene.Support.Arrays).Assembly]);
string? keep = Option("--index"); bool ready = keep != null && System.IO.Directory.Exists(keep), withVectors = !Has("--no-vectors");
string folder = keep ?? Path.Combine(Path.GetTempPath(), $"speed-check-{Environment.ProcessId}");
string taxoFolder = folder + ".taxo";
FacetsConfig facetsConfig = CreateFacetsConfig();
var stored = new FieldType(TextField.TypeStored); stored.StoreTermVectors = true; stored.StoreTermVectorPositions = true;
LDir Open(string path) => Has("--mmap") ? new MMapDirectory(new DirectoryInfo(path)) : new NIOFSDirectory(new DirectoryInfo(path));
using (LDir directory = Open(folder))
{
    if (!ready) { Build("index, first run", Math.Min(Documents, 40_000)); Build("index", Documents); }

    using var reader = DirectoryReader.Open(directory);
    var searcher = new IndexSearcher(reader); searcher.QueryCache = null!;
    LeafReader leaf = reader.Leaves[0].Reader;
    var all = (Query)MatchAllDocsQuery.Instance;
    var byPrice = new Sort(new SortField("price", SortFieldType.Int)); var byBrand = new Sort(new SortField("brand", SortFieldType.String));
    string often = Words[12], often2 = Words[25], medium = Words[300], medium2 = Words[420], rare = Words[6000];
    var (page, points) = Questions(); int next = 0; var analyzer = new StandardAnalyzer();
    // Java's random numbers are others, so it reads what is asked
    if (keep != null && !ready) File.WriteAllLines(keep + ".questions", [page, .. points.Select(point => string.Join(' ', point))]);

    Query Term(string word) => new TermQuery(new Term("text", word));
    Query Bool(Occur occur, params string[] parts) { var b = new BooleanQuery.Builder(); foreach (string part in parts) b.Add(Term(part), occur); return b.Build(); }
    void Search(string name, Query query, Sort? sort = null) => Measure(name, () => (sort == null ? searcher.Search(query, 20) : searcher.Search(query, 20, sort)).ScoreDocs.Length);

    Search("term, often", Term(often));
    Search("term, rare", Term(rare));
    Search("and, often often", Bool(Occur.Must, often, often2));
    Search("and, often rare", Bool(Occur.Must, often, rare));
    Search("and, three", Bool(Occur.Must, often, often2, medium));
    Search("or, often often", Bool(Occur.Should, often, often2));
    Search("or, five", Bool(Occur.Should, often, often2, medium, medium2, rare));
    Search("phrase", new PhraseQuery("text", often, often2));
    Search("phrase, slop 3", new PhraseQuery(3, "text", often, often2));
    Search("prefix", new PrefixQuery(new Term("text", medium[..3])));
    Search("fuzzy", new FuzzyQuery(new Term("text", medium), 1));
    Search("wildcard, in the middle", new WildcardQuery(new Term("text", $"*{medium[1..4]}*")));
    Search("regexp", new RegexpQuery(new Term("text", $"{often[0]}[aeiou].*[{medium[0]}{rare[0]}].")));
    Search("terms in set, 500", new TermInSetQuery("text", [.. Words[1000..1500].Select(word => new Lucene.Util.BytesRef(word))]));
    Search("span near", new SpanNearQuery([new SpanTermQuery(new Term("text", often)), new SpanTermQuery(new Term("text", often2))], 5, false));
    Search("score by field", FunctionScoreQuery.BoostByValue(Term(often), DoubleValuesSource.FromIntField("price")));
    Search("range, points", IntPoint.NewRangeQuery("price", 1000, 3000));
    Search("range, doc values", NumericDocValuesField.NewSlowRangeQuery("price", 1000, 3000));
    Search("filter and term", new BooleanQuery.Builder().Add(IntPoint.NewRangeQuery("price", 1000, 30000), Occur.Filter).Add(Term(often), Occur.Must).Build());
    Search("sort by number", Term(often), byPrice);
    Search("sort by string", Term(often), byBrand);
    // the way some programs do it: document by document, each match with its score
    var one = new IndexSearcher(reader); one.QueryCache = null!; one.Similarity = new ClassicSimilarity();
    foreach (var (name, query) in new (string, Query)[]
    {
        ("term", Term(often)), ("and", Bool(Occur.Must, often, often2)), ("or", Bool(Occur.Should, often, often2, medium, medium2, rare)), ("phrase", new PhraseQuery("text", often, often2)),
        ("all with filter", new BooleanQuery.Builder().Add(all, Occur.Must).Add(Term(often), Occur.Filter).Build()), ("prefix", new PrefixQuery(new Term("text", medium[..3]))),
        ("prefix as a set", new PrefixQuery(new Term("text", medium[..3]), MultiTermQuery.ConstantScoreRewrite)),
    })
        Measure($"one by one, {name}", () =>
        {
            Scorer scorer = one.CreateWeight(one.Rewrite(query), Lucene.Search.ScoreMode.Complete, 1).GetScorer(reader.Leaves[0]); DocIdSetIterator docs = scorer.GetIterator(); float sum = 0;
            for (int doc = docs.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = docs.NextDoc()) sum += scorer.Score();
            return (int)sum;
        });
    Measure("count, and", () => searcher.Count(Bool(Occur.Filter, often, often2)));
    Measure("count, one word", () => searcher.Count(new TermQuery(new Term("text", often))));
    Measure("doc values, numbers", () =>
    {
        NumericDocValues values = leaf.GetNumericDocValues("price"); long sum = 0;
        for (int doc = values.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = values.NextDoc()) sum += values.LongValue;
        return (int)sum;
    });
    Measure("doc values, ordinals", () =>
    {
        SortedDocValues values = leaf.GetSortedDocValues("brand"); int sum = 0;
        for (int doc = values.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = values.NextDoc()) sum += values.OrdValue;
        return sum;
    });
    foreach (string word in new[] { often, medium })
    {
        foreach (var (name, flags) in new[] { ("documents", PostingsEnum.None), ("frequencies", PostingsEnum.Freqs), ("positions", PostingsEnum.Positions) })
        {
            Measure($"skip in {name}, {(word == often ? "often" : "medium")}", () =>
            {
                TermsEnum terms = leaf.GetTerms("text").GetIterator(); terms.SeekExact(new Lucene.Util.BytesRef(word)); int sum = 0;
                PostingsEnum postings = terms.GetPostings(null!, flags);
                for (int doc = postings.Advance(0); doc != DocIdSetIterator.NoMoreDocs; doc = postings.Advance(doc + 5)) sum++;
                return sum;
            });
        }
    }

    Measure("postings, positions", () =>
    {
        TermsEnum terms = leaf.GetTerms("text").GetIterator(); terms.SeekExact(new Lucene.Util.BytesRef(often)); int sum = 0;
        PostingsEnum postings = terms.GetPostings(null!, PostingsEnum.Positions);
        while (postings.NextDoc() != DocIdSetIterator.NoMoreDocs) for (int i = postings.Freq; i > 0; i--) sum += postings.NextPosition();
        return sum;
    });
    Measure("stored fields, 20", () => { int sum = 0; for (int i = 0; i < 20; i++) sum += searcher.GetStoredFields().GetDocument((next = (next + 7919) % reader.MaxDoc)).Get("text").Length; return sum; });
    Measure("term vector", () => { int sum = 0; TermsEnum terms = reader.GetTermVectors().Get((next = (next + 7919) % reader.MaxDoc)).GetTerms("text").GetIterator(); while (terms.Next() != null) sum++; return sum; });
    if (withVectors) Measure("nearest vectors", () => searcher.Search(new KnnFloatVectorQuery("vector", points[next = (next + 1) % points.Length], 20), 20).ScoreDocs.Length);
    Measure("match all", () => (int)searcher.Search(all, 20).TotalHits.Value);
    Measure("analysis", () =>
    {
        int sum = 0; using var stream = analyzer.GetTokenStream("text", page); stream.Reset(); while (stream.IncrementToken()) sum++; stream.End(); return sum;
    });
    string typed = $"+{often} +brand:{medium} -{rare} \"{often2} {medium}\"~2";
    Measure("parsing a query", () => new QueryParser("text", analyzer).Parse(typed).GetHashCode());
    Query oftenQuery = Term(often);
    Lucene.Facet.Ranges.LongRange[] priceRanges =
    [
        new("<10k", 0, true, 10_000, false),
        new("10k-25k", 10_000, true, 25_000, false),
        new("25k-50k", 25_000, true, 50_000, false),
        new("50k-75k", 50_000, true, 75_000, false),
        new(">=75k", 75_000, true, 100_000, true),
    ];
    Measure("facets, ranges", () =>
    {
        FacetsCollector fc = searcher.Search(oftenQuery, new FacetsCollectorManager());
        return new LongRangeFacetCounts("price", fc, priceRanges).GetTopChildren(10, "price").ChildCount;
    });
    if (System.IO.Directory.Exists(taxoFolder))
    {
        using LDir taxoDir = Open(taxoFolder);
        using DirectoryTaxonomyReader taxoReader = new(taxoDir);
        Measure("facets, taxonomy", () =>
        {
            FacetsCollector fc = searcher.Search(oftenQuery, new FacetsCollectorManager());
            Facets facets = new FastTaxonomyFacetCounts(taxoReader, facetsConfig, fc);
            return facets.GetTopChildren(10, "brand").ChildCount + facets.GetTopChildren(10, "category").ChildCount;
        });
        DrillDownQuery drillDown = new(facetsConfig, oftenQuery);
        drillDown.Add("category", "c0");
        DrillSideways drillSideways = new(searcher, facetsConfig, taxoReader);
        Measure("facets, drill sideways", () =>
        {
            DrillSideways.DrillSidewaysResult res = drillSideways.Search(drillDown, 20);
            return res.Hits.ScoreDocs.Length + res.Facets.GetTopChildren(10, "brand").ChildCount;
        });
    }

    if (leaf.FieldInfos.GetFieldInfo("$facets.ssdv") != null)
    {
        SortedSetDocValuesReaderState ssdvState = new DefaultSortedSetDocValuesReaderState(reader, "$facets.ssdv", facetsConfig);
        Measure("facets, sorted set", () =>
        {
            FacetsCollector fc = searcher.Search(oftenQuery, new FacetsCollectorManager());
            Facets facets = new SortedSetDocValuesFacetCounts(ssdvState, fc);
            return facets.GetTopChildren(10, "ssdv_brand").ChildCount + facets.GetTopChildren(10, "ssdv_cat").ChildCount;
        });
    }

    Measure("grouping, sorted field", () =>
    {
        GroupingSearch gs = new GroupingSearch("brand").SetGroupDocsLimit(3);
        TopGroups<Lucene.Util.BytesRef> groups = gs.Search<Lucene.Util.BytesRef>(searcher, oftenQuery, 0, 20);
        return groups.Groups.Length + groups.TotalGroupedHitCount;
    });
    Measure("open the index", () => { using DirectoryReader opened = DirectoryReader.Open(directory); return opened.MaxDoc; });
    if (Only.IsMatch("add and find")) AddAndFind();
    if (Only.IsMatch("highlight, stored text") || Only.IsMatch("highlight, postings offsets")) Highlight(folder + ".texts");
    if (Only.IsMatch("join, parent")) Join(folder + ".join");
    if (Only.IsMatch("suggest, completion")) SuggestCompletion(folder + ".suggest");
    if (Only.IsMatch("suggest, infix")) SuggestInfix(folder + ".infix");
    if (keep != null && Only.IsMatch("index again")) Again();

    // One document after the other takes the place of an older one, and is searched for at once, without a commit
    void AddAndFind()
    {
        using var memory = new ByteBuffersDirectory(); using var writer = new IndexWriter(memory, new IndexWriterConfig(analyzer) { MergeScheduler = new SerialMergeScheduler() });
        Product[] some = [.. Products(100)]; int turn = 0; DirectoryReader opened = DirectoryReader.Open(writer);
        Measure("add and find", () =>
        {
            var id = new Term("id", (++turn % some.Length).ToString()); var doc = new Doc { new StringField("id", id.Text, Field.Store.Yes), new TextField("text", some[turn % some.Length].Text, Field.Store.Yes) };
            writer.UpdateDocument(id, doc); DirectoryReader newer = DirectoryReader.OpenIfChanged(opened, writer)!; opened.Dispose(); opened = newer;
            return new IndexSearcher(opened) { QueryCache = null! }.Search(new TermQuery(id), 1).ScoreDocs.Length;
        });
        opened.Dispose();
    }

    void SuggestCompletion(string path)
    {
        var completionAnalyzer = new CompletionAnalyzer(new StandardAnalyzer());
        if (!System.IO.Directory.Exists(path))
        {
            var cfg = new IndexWriterConfig(completionAnalyzer) { OpenMode = OpenMode.Create, RAMBufferSizeMB = 64, MergeScheduler = new SerialMergeScheduler(), Codec = new SuggestCodec() };
            using LDir made = Open(path); using var writer = new IndexWriter(made, cfg);
            int n = 0;
            foreach (Product p in Products(20_000))
            {
                var doc = new Doc();
                doc.Add(new SuggestField("suggest", p.Text, 1 + (n % 1000)));
                writer.AddDocument(doc);
                n++;
            }

            writer.ForceMerge(1);
        }

        using LDir suggestDir = Open(path); using var opened = DirectoryReader.Open(suggestDir); var suggestSearcher = new SuggestIndexSearcher(opened) { QueryCache = null! };
        var query = new PrefixCompletionQuery(completionAnalyzer, new Term("suggest", often[..3]));
        Measure("suggest, completion", () => suggestSearcher.Suggest(query, 10, false).ScoreDocs.Length);
    }

    void SuggestInfix(string path)
    {
        if (!System.IO.Directory.Exists(path))
        {
            using var builder = new AnalyzingInfixSuggester(Open(path), new StandardAnalyzer(), new StandardAnalyzer(), 4, true);
            builder.Build(new ProductItems(Products(20_000)));
        }

        using var suggester = new AnalyzingInfixSuggester(Open(path), new StandardAnalyzer(), new StandardAnalyzer(), 4, true);
        Measure("suggest, infix", () => suggester.DoLookup(often[..3], 10, true, true).Count);
    }

    // Parent-child blocks, in an index of their own: four products and a parent document make a block
    void Join(string path)
    {
        if (!System.IO.Directory.Exists(path))
        {
            var blockConfig = new IndexWriterConfig(new StandardAnalyzer()) { OpenMode = OpenMode.Create, RAMBufferSizeMB = 64, MergeScheduler = new SerialMergeScheduler() };
            using LDir made = Open(path); using var writer = new IndexWriter(made, blockConfig);
            foreach (Product[] five in Products(Documents).Chunk(5))
            {
                List<Doc> block = new(five.Length);
                for (int i = 0; i < five.Length - 1; i++)
                {
                    Product p = five[i];
                    Doc child = new();
                    child.Add(new TextField("text", p.Text, Field.Store.No));
                    block.Add(child);
                }

                Doc parent = new();
                parent.Add(new StringField("type", "parent", Field.Store.No));
                block.Add(parent);
                writer.AddDocuments(block);
            }

            writer.ForceMerge(1);
        }

        using LDir blocks = Open(path); using var opened = DirectoryReader.Open(blocks); var search = new IndexSearcher(opened); search.QueryCache = null!;
        Query parentQuery = new ToParentBlockJoinQuery(new TermQuery(new Term("text", often)), new QueryBitSetProducer(new TermQuery(new Term("type", "parent"))), Lucene.Search.Join.ScoreMode.Max);
        Measure("join, parent", () => search.Search(parentQuery, 20).ScoreDocs.Length);
    }

    // Longer texts, in an index of their own: ten products make one, each of them a sentence
    void Highlight(string path)
    {
        if (!System.IO.Directory.Exists(path))
        {
            var withOffsets = new FieldType(TextField.TypeStored) { IndexOptions = IndexOptions.DocsAndFreqsAndPositionsAndOffsets }; withOffsets.Freeze();
            using LDir made = Open(path); using var writer = new IndexWriter(made, Config());
            foreach (Product[] ten in Products(20_000).Chunk(10))
            {
                string text = string.Join(". ", ten.Select(product => char.ToUpperInvariant(product.Text[0]) + product.Text[1..])) + ".";
                var doc = new Doc(); doc.Add(new TextField("text", text, Field.Store.Yes)); doc.Add(new Field("offsets", text, withOffsets)); writer.AddDocument(doc);
            }

            writer.ForceMerge(1);
        }

        using LDir texts = Open(path); using var opened = DirectoryReader.Open(texts); var search = new IndexSearcher(opened); search.QueryCache = null!;
        foreach (var (name, field) in new[] { ("highlight, stored text", "text"), ("highlight, postings offsets", "offsets") })
        {
            Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term(field, often)), Occur.Should).Add(new TermQuery(new Term(field, medium)), Occur.Should).Build();
            TopDocs hits = search.Search(query, 20); UnifiedHighlighter highlighter = UnifiedHighlighter.GetBuilder(search, analyzer).Build();
            Measure(name, () => highlighter.Highlight(field, query, hits, 2).Sum(text => text.Length));
        }
    }

    void Again()
    {
        Doc[] made = [.. Products(Documents).Select(Document)];
        // merging takes some rounds until the compiler has settled
        foreach (string name in Enumerable.Repeat("index again", 4).Prepend("index again, first run"))
        {
            string other = keep + ".again"; using LDir copy = Open(other);
            GC.Collect(); var clock = Stopwatch.StartNew();
            using (var writer = new IndexWriter(copy, Config()))
            {
                Together((from, step) => { for (int i = from; i < made.Length; i += step) writer.AddDocument(made[i]); });
                int segments; using (DirectoryReader written = DirectoryReader.Open(writer)) segments = written.Leaves.Count;
                double adding = clock.Elapsed.TotalSeconds; writer.ForceMerge(1);
                Report(name + ", per document", adding * 1e6 / Documents, 0, 0); Report(name + ", merge", (clock.Elapsed.TotalSeconds - adding) * 1e6 / Documents, 0, 0);
                Console.WriteLine($"{"",36}{segments,10} segments merged");
            }

            System.IO.Directory.Delete(other, true);
        }
    }

    void Build(string name, int count)
    {
        long bytes = GC.GetAllocatedBytesForCurrentThread(), reads = Reads(); var clock = Stopwatch.StartNew(); double merging;
        using (var taxoDir = Open(taxoFolder))
        using (var taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create))
        using (var writer = new IndexWriter(directory, Config()))
        {
            int number = 0;
            foreach (Product product in Products(count))
            {
                Doc doc = Document(product, number);
                doc.Add(new FacetField("brand", product.Brand));
                doc.Add(new FacetField("category", $"c{number % 16}", $"s{number % 128}"));
                doc.Add(new SortedSetDocValuesFacetField("ssdv_brand", product.Brand));
                doc.Add(new SortedSetDocValuesFacetField("ssdv_cat", $"c{number % 16}"));
                writer.AddDocument(facetsConfig.Build(taxoWriter, doc));
                number++;
            }

            taxoWriter.Commit(); DirectoryReader.Open(writer).Dispose();
            double adding = clock.Elapsed.TotalSeconds; writer.ForceMerge(1); merging = clock.Elapsed.TotalSeconds - adding;
            Report(name + ", per document", adding * 1e6 / count, (GC.GetAllocatedBytesForCurrentThread() - bytes) / count, 0);
        }

        Report(name + ", merge", merging * 1e6 / count, 0, (double)(Reads() - reads) / count);
    }
}

if (keep == null)
{
    foreach (string made in new[] { folder, taxoFolder, folder + ".texts", folder + ".join", folder + ".suggest", folder + ".infix" }) if (System.IO.Directory.Exists(made)) System.IO.Directory.Delete(made, true);
}
End();

FacetsConfig CreateFacetsConfig()
{
    FacetsConfig config = new();
    config.SetHierarchical("category", true);
    config.SetIndexFieldName("ssdv_brand", "$facets.ssdv");
    config.SetIndexFieldName("ssdv_cat", "$facets.ssdv");
    return config;
}

// in eight segments, so that there is something to merge. What is still in memory is written before the time of merging begins
IndexWriterConfig Config()
{
    var config = new IndexWriterConfig(new StandardAnalyzer()); config.OpenMode = OpenMode.Create; config.RAMBufferSizeMB = 64; config.MaxBufferedDocs = Documents / 8; config.MergeScheduler = new SerialMergeScheduler();
    if (Has("--sorted")) config.IndexSort = new Sort(new SortField("price", SortFieldType.Int));
    return config;
}

Doc Document(Product product, int number)
{
    var doc = new Doc();
    doc.Add(new StringField("id", number.ToString(), Field.Store.Yes));
    doc.Add(new Field("text", product.Text, stored));
    doc.Add(new IntPoint("price", product.Price)); doc.Add(new NumericDocValuesField("price", product.Price));
    doc.Add(new SortedDocValuesField("brand", new Lucene.Util.BytesRef(product.Brand)));
    if (withVectors && product.Vector is { } vector) doc.Add(new KnnFloatVectorField("vector", vector));
    return doc;
}

sealed class SuggestCodec : Lucene104Codec
{
    private readonly PostingsFormat completion = new Completion104PostingsFormat();
    public override PostingsFormat GetPostingsFormatForField(string field) =>
        field == "suggest" ? completion : base.GetPostingsFormatForField(field);
}

sealed class ProductItems(IEnumerable<Product> products) : IInputIterator
{
    private readonly IEnumerator<Product> iter = products.GetEnumerator();
    private int n = -1;
    private long weight;
    public Lucene.Util.BytesRef Next()
    {
        if (!iter.MoveNext()) return null!;
        n++;
        weight = 1 + (n % 1000);
        return new Lucene.Util.BytesRef(iter.Current.Text);
    }
    public long Weight() => weight;
    public Lucene.Util.BytesRef Payload() => null!;
    public bool HasPayloads() => false;
    public HashSet<Lucene.Util.BytesRef> Contexts() => null!;
    public bool HasContexts() => false;
}
