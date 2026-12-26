#!/usr/bin/env dotnet
#:package Lucene.Net@4.8.0-beta00018
#:package Lucene.Net.Analysis.Common@4.8.0-beta00018
#:package Lucene.Net.Facet@4.8.0-beta00018
#:package Lucene.Net.Grouping@4.8.0-beta00018
#:package Lucene.Net.Highlighter@4.8.0-beta00018
#:package Lucene.Net.ICU@4.8.0-beta00018
#:package Lucene.Net.Join@4.8.0-beta00018
#:package Lucene.Net.Queries@4.8.0-beta00018
#:package Lucene.Net.QueryParser@4.8.0-beta00018
#:package Lucene.Net.Suggest@4.8.0-beta00018
#:include shared/Speed.cs

// Lucene.NET 4.8 beside speed-check.cs: the same measures, by the same names, on an index of the same products. The measures that need something
// 4.8 does not have are missing.
//
// usage: dotnet build tools/port/speed-check-4.8.cs -o <folder>
//        dotnet <folder>/speed-check-4.8.dll --index <folder> [the options of speed-check]
//
// Both score with BM25 and leave out no words. Where 4.8 has another name for the same, that is taken: trie terms for points, a filter from the field
// cache for a slow range.

using System.Diagnostics;
using Lucene.Net.Analysis.Standard;
using Lucene.Net.Analysis.Util;
using Lucene.Net.Documents;
using Lucene.Net.Facet;
using Lucene.Net.Facet.Range;
using Lucene.Net.Facet.SortedSet;
using Lucene.Net.Facet.Taxonomy;
using Lucene.Net.Facet.Taxonomy.Directory;
using Lucene.Net.Index;
using Lucene.Net.Queries;
using Lucene.Net.Queries.Function;
using Lucene.Net.Queries.Function.ValueSources;
using Lucene.Net.QueryParsers.Classic;
using Lucene.Net.Search;
using Lucene.Net.Search.Grouping;
using Lucene.Net.Search.Join;
using Lucene.Net.Search.PostingsHighlight;
using Lucene.Net.Search.Similarities;
using Lucene.Net.Search.Spans;
using Lucene.Net.Search.Suggest;
using Lucene.Net.Search.Suggest.Analyzing;
using Lucene.Net.Store;
using Lucene.Net.Util;
using Doc = Lucene.Net.Documents.Document;
using Field = Lucene.Net.Documents.Field;
using LDir = Lucene.Net.Store.Directory;

Begin($"Lucene.NET {FileVersionInfo.GetVersionInfo(typeof(IndexWriter).Assembly.Location).ProductVersion}",
    typeof(IndexWriter).Assembly, typeof(StandardAnalyzer).Assembly, typeof(J2N.Numerics.Number).Assembly);
string keep = Option("--index") ?? throw new ArgumentException("--index is missing");
var stored = new FieldType(TextField.TYPE_STORED) { StoreTermVectors = true, StoreTermVectorPositions = true };
var analyzer = new StandardAnalyzer(LuceneVersion.LUCENE_48, CharArraySet.Empty);
LDir Open(string path) => Has("--mmap") ? new MMapDirectory(new DirectoryInfo(path)) : new NIOFSDirectory(new DirectoryInfo(path));
bool ready = System.IO.Directory.Exists(keep);
var facets = new FacetsConfig(); facets.SetHierarchical("category", true); facets.SetIndexFieldName("ssdv_brand", "$facets.ssdv"); facets.SetIndexFieldName("ssdv_cat", "$facets.ssdv");
using (LDir directory = Open(keep))
{
    using LDir taxonomy = Open(keep + ".taxo");
    if (!ready)
    {
        using var categories = new DirectoryTaxonomyWriter(taxonomy);
        var products = Products(Documents).Select((product, number) =>
        {
            Doc doc = Document(product, number);
            doc.Add(new FacetField("brand", product.Brand)); doc.Add(new FacetField("category", $"c{number % 16}", $"s{number % 128}"));
            doc.Add(new SortedSetDocValuesFacetField("ssdv_brand", product.Brand)); doc.Add(new SortedSetDocValuesFacetField("ssdv_cat", $"c{number % 16}"));
            return facets.Build(categories, doc);
        });
        Index(directory, "index", writer => { foreach (Doc doc in products) writer.AddDocument(doc); });
    }

    using var reader = DirectoryReader.Open(directory);
    var searcher = new IndexSearcher(reader) { Similarity = new BM25Similarity() };
    AtomicReaderContext context = reader.Leaves[0]; AtomicReader leaf = context.AtomicReader;
    var byPrice = new Sort(new SortField("price", SortFieldType.INT32)); var byBrand = new Sort(new SortField("brand", SortFieldType.STRING));
    string often = Words[12], often2 = Words[25], medium = Words[300], medium2 = Words[420], rare = Words[6000];
    string page = Questions().Page; int next = 0;

    Query Term(string word) => new TermQuery(new Term("text", word));
    Query Bool(Occur occur, params string[] parts) { var b = new BooleanQuery(); foreach (string part in parts) b.Add(Term(part), occur); return b; }
    Query Phrase(int slop) { var phrase = new PhraseQuery { Slop = slop }; phrase.Add(new Term("text", often)); phrase.Add(new Term("text", often2)); return phrase; }
    var prefix = new Term("text", medium[..3]);
    void Search(string name, Query query, Sort? sort = null) => Measure(name, () => (sort == null ? searcher.Search(query, 20) : searcher.Search(query, 20, sort)).ScoreDocs.Length);

    Search("term, often", Term(often));
    Search("term, rare", Term(rare));
    Search("and, often often", Bool(Occur.MUST, often, often2));
    Search("and, often rare", Bool(Occur.MUST, often, rare));
    Search("and, three", Bool(Occur.MUST, often, often2, medium));
    Search("or, often often", Bool(Occur.SHOULD, often, often2));
    Search("or, five", Bool(Occur.SHOULD, often, often2, medium, medium2, rare));
    Search("phrase", Phrase(0));
    Search("phrase, slop 3", Phrase(3));
    Search("prefix", new PrefixQuery(prefix));
    Search("fuzzy", new FuzzyQuery(new Term("text", medium), 1));
    Search("wildcard, in the middle", new WildcardQuery(new Term("text", $"*{medium[1..4]}*")));
    Search("regexp", new RegexpQuery(new Term("text", $"{often[0]}[aeiou].*[{medium[0]}{rare[0]}].")));
    Search("terms in set, 500", new ConstantScoreQuery(new TermsFilter("text", [.. Words[1000..1500].Select(word => new BytesRef(word))])));
    Search("span near", new SpanNearQuery([new SpanTermQuery(new Term("text", often)), new SpanTermQuery(new Term("text", often2))], 5, false));
    Search("score by field", new CustomScoreQuery(Term(often), new FunctionQuery(new Int32FieldSource("price"))));
    Search("range, points", NumericRangeQuery.NewInt32Range("price", 1000, 3000, true, true));
    Search("range, doc values", new ConstantScoreQuery(FieldCacheRangeFilter.NewInt32Range("price", 1000, 3000, true, true)));
    Filter price = NumericRangeFilter.NewInt32Range("price", 1000, 30000, true, true); Query word1 = Term(often);
    Measure("filter and term", () => searcher.Search(word1, price, 20).ScoreDocs.Length);
    Search("sort by number", Term(often), byPrice);
    Search("sort by string", Term(often), byBrand);
    var one = new IndexSearcher(reader) { Similarity = new DefaultSimilarity() };
    foreach (var (name, query) in new (string, Query)[]
    {
        ("term", Term(often)), ("and", Bool(Occur.MUST, often, often2)), ("or", Bool(Occur.SHOULD, often, often2, medium, medium2, rare)), ("phrase", Phrase(0)),
        ("all with filter", new FilteredQuery(new MatchAllDocsQuery(), new QueryWrapperFilter(Term(often)))), ("prefix", new PrefixQuery(prefix)),
        ("prefix as a set", new PrefixQuery(prefix) { MultiTermRewriteMethod = MultiTermQuery.CONSTANT_SCORE_FILTER_REWRITE }),
    })
        Measure($"one by one, {name}", () =>
        {
            Scorer scorer = one.CreateNormalizedWeight(query).GetScorer(context, leaf.LiveDocs); float sum = 0;
            for (int doc = scorer.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = scorer.NextDoc()) sum += scorer.GetScore();
            return (int)sum;
        });
    Measure("count, and", () => { var count = new TotalHitCountCollector(); searcher.Search(Bool(Occur.MUST, often, often2), count); return count.TotalHits; });
    Measure("count, one word", () => { var count = new TotalHitCountCollector(); searcher.Search(Term(often), count); return count.TotalHits; });
    Measure("doc values, numbers", () =>
    {
        NumericDocValues values = leaf.GetNumericDocValues("price"); long sum = 0;
        for (int doc = 0; doc < leaf.MaxDoc; doc++) sum += values.Get(doc);
        return (int)sum;
    });
    Measure("doc values, ordinals", () =>
    {
        SortedDocValues values = leaf.GetSortedDocValues("brand"); int sum = 0;
        for (int doc = 0; doc < leaf.MaxDoc; doc++) sum += values.GetOrd(doc);
        return sum;
    });
    foreach (string word in new[] { often, medium })
    {
        foreach (string name in new[] { "documents", "frequencies", "positions" })
        {
            Measure($"skip in {name}, {(word == often ? "often" : "medium")}", () =>
            {
                TermsEnum terms = leaf.GetTerms("text").GetEnumerator(); terms.SeekExact(new BytesRef(word)); int sum = 0;
                DocsEnum postings = name == "positions" ? terms.DocsAndPositions(null, null, DocsAndPositionsFlags.NONE) : terms.Docs(null, null, name == "documents" ? DocsFlags.NONE : DocsFlags.FREQS);
                for (int doc = postings.Advance(0); doc != DocIdSetIterator.NO_MORE_DOCS; doc = postings.Advance(doc + 5)) sum++;
                return sum;
            });
        }
    }

    Measure("postings, positions", () =>
    {
        TermsEnum terms = leaf.GetTerms("text").GetEnumerator(); terms.SeekExact(new BytesRef(often)); int sum = 0;
        DocsAndPositionsEnum postings = terms.DocsAndPositions(null, null, DocsAndPositionsFlags.NONE);
        while (postings.NextDoc() != DocIdSetIterator.NO_MORE_DOCS) for (int i = postings.Freq; i > 0; i--) sum += postings.NextPosition();
        return sum;
    });
    Measure("stored fields, 20", () => { int sum = 0; for (int i = 0; i < 20; i++) sum += searcher.Doc(next = (next + 7919) % reader.MaxDoc).Get("text").Length; return sum; });
    Measure("term vector", () => { int sum = 0; TermsEnum terms = reader.GetTermVectors(next = (next + 7919) % reader.MaxDoc).GetTerms("text").GetEnumerator(); while (terms.MoveNext()) sum++; return sum; });
    Search("match all", new MatchAllDocsQuery());
    Measure("analysis", () =>
    {
        int sum = 0; using var stream = analyzer.GetTokenStream("text", page); stream.Reset(); while (stream.IncrementToken()) sum++; stream.End(); return sum;
    });
    string typed = $"+{often} +brand:{medium} -{rare} \"{often2} {medium}\"~2";
    Measure("parsing a query", () => new QueryParser(LuceneVersion.LUCENE_48, "text", analyzer).Parse(typed).GetHashCode());

    FacetsCollector Hits() { var hits = new FacetsCollector(); searcher.Search(Term(often), hits); return hits; }
    Int64Range[] prices = [new("<10k", 0, true, 10_000, false), new("10k-25k", 10_000, true, 25_000, false), new("25k-50k", 25_000, true, 50_000, false), new("50k-75k", 50_000, true, 75_000, false), new(">=75k", 75_000, true, 100_000, true)];
    Measure("facets, ranges", () => new Int64RangeFacetCounts("price", Hits(), prices).GetTopChildren(10, "price").ChildCount);
    using var categoryReader = new DirectoryTaxonomyReader(taxonomy);
    Measure("facets, taxonomy", () => { var counts = new FastTaxonomyFacetCounts(categoryReader, facets, Hits()); return counts.GetTopChildren(10, "brand").ChildCount + counts.GetTopChildren(10, "category").ChildCount; });
    var drillDown = new DrillDownQuery(facets, Term(often)) { { "category", "c0" } }; var sideways = new DrillSideways(searcher, facets, categoryReader);
    Measure("facets, drill sideways", () => { DrillSidewaysResult result = sideways.Search(drillDown, 20); return result.Hits.ScoreDocs.Length + result.Facets.GetTopChildren(10, "brand").ChildCount; });
    var state = new DefaultSortedSetDocValuesReaderState(reader, "$facets.ssdv");
    Measure("facets, sorted set", () => { var counts = new SortedSetDocValuesFacetCounts(state, Hits()); return counts.GetTopChildren(10, "ssdv_brand").ChildCount + counts.GetTopChildren(10, "ssdv_cat").ChildCount; });
    Measure("grouping, sorted field", () => { var grouping = new GroupingSearch("brand"); grouping.SetGroupDocsLimit(3); ITopGroups<BytesRef> groups = grouping.Search<BytesRef>(searcher, Term(often), 0, 20); return groups.Groups.Length + groups.TotalGroupedHitCount; });
    Measure("open the index", () => { using DirectoryReader opened = DirectoryReader.Open(directory); return opened.MaxDoc; });
    if (Only.IsMatch("add and find")) AddAndFind();
    if (Only.IsMatch("highlight, postings offsets")) Highlight(keep + ".texts");
    if (Only.IsMatch("join, parent")) Join(keep + ".join");
    if (Only.IsMatch("suggest, infix")) SuggestInfix(keep + ".infix");

    void AddAndFind()
    {
        using var memory = new RAMDirectory(); using var writer = new IndexWriter(memory, new IndexWriterConfig(LuceneVersion.LUCENE_48, analyzer) { MergeScheduler = new SerialMergeScheduler() });
        Product[] some = [.. Products(100)]; int turn = 0; DirectoryReader opened = DirectoryReader.Open(writer, true);
        Measure("add and find", () =>
        {
            var id = new Term("id", (++turn % some.Length).ToString()); Doc doc = [new StringField("id", id.Text, Field.Store.YES), new TextField("text", some[turn % some.Length].Text, Field.Store.YES)];
            writer.UpdateDocument(id, doc); DirectoryReader newer = DirectoryReader.OpenIfChanged(opened, writer, true); opened.Dispose(); opened = newer;
            return new IndexSearcher(opened).Search(new TermQuery(id), 1).ScoreDocs.Length;
        });
        opened.Dispose();
    }

    void SuggestInfix(string path)
    {
        bool made = System.IO.Directory.Exists(path); using var suggester = new AnalyzingInfixSuggester(LuceneVersion.LUCENE_48, Open(path), analyzer, analyzer, 4);
        if (!made) suggester.Build(new ProductItems(Products(20_000)));
        Measure("suggest, infix", () => suggester.DoLookup(often[..3], 10, true, true).Count);
    }

    void Join(string path)
    {
        bool made = System.IO.Directory.Exists(path); using LDir blocks = Open(path);
        if (!made)
        {
            using var writer = new IndexWriter(blocks, new IndexWriterConfig(LuceneVersion.LUCENE_48, analyzer) { RAMBufferSizeMB = 64, MergeScheduler = new SerialMergeScheduler() });
            foreach (Product[] five in Products(Documents).Chunk(5))
                writer.AddDocuments([.. five[..^1].Select(product => new Doc { new TextField("text", product.Text, Field.Store.NO) }), new Doc { new StringField("type", "parent", Field.Store.NO) }]);
            writer.ForceMerge(1);
        }

        using var opened = DirectoryReader.Open(blocks); var search = new IndexSearcher(opened) { Similarity = new BM25Similarity() };
        var parents = new FixedBitSetCachingWrapperFilter(new QueryWrapperFilter(new TermQuery(new Term("type", "parent")))); Query parentQuery = new ToParentBlockJoinQuery(Term(often), parents, ScoreMode.Max);
        Measure("join, parent", () => search.Search(parentQuery, 20).ScoreDocs.Length);
    }

    void Highlight(string path)
    {
        bool made = System.IO.Directory.Exists(path); using LDir texts = Open(path);
        if (!made)
        {
            var withOffsets = new FieldType(TextField.TYPE_STORED) { IndexOptions = IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS }; withOffsets.Freeze();
            using var writer = new IndexWriter(texts, new IndexWriterConfig(LuceneVersion.LUCENE_48, analyzer) { RAMBufferSizeMB = 64, MergeScheduler = new SerialMergeScheduler() });
            foreach (Product[] ten in Products(20_000).Chunk(10))
                writer.AddDocument([new Field("offsets", string.Join(". ", ten.Select(product => char.ToUpperInvariant(product.Text[0]) + product.Text[1..])) + ".", withOffsets)]);
            writer.ForceMerge(1);
        }

        using var opened = DirectoryReader.Open(texts); var search = new IndexSearcher(opened) { Similarity = new BM25Similarity() };
        Query query = new BooleanQuery { { new TermQuery(new Term("offsets", often)), Occur.SHOULD }, { new TermQuery(new Term("offsets", medium)), Occur.SHOULD } };
        TopDocs hits = search.Search(query, 20); var highlighter = new ICUPostingsHighlighter();
        Measure("highlight, postings offsets", () => highlighter.Highlight("offsets", query, search, hits, 2).Sum(text => text.Length));
    }
}

if (Only.IsMatch("index again"))
{
    Doc[] made = [.. Products(Documents).Select(Document)];
    foreach (string name in Enumerable.Repeat("index again", 4).Prepend("index again, first run"))
    {
        string other = keep + ".again"; GC.Collect();
        using (LDir copy = Open(other)) Index(copy, name, writer => Together((from, step) => { for (int i = from; i < made.Length; i += step) writer.AddDocument(made[i]); }));
        System.IO.Directory.Delete(other, true);
    }
}

End();

void Index(LDir directory, string name, Action<IndexWriter> add)
{
    var config = new IndexWriterConfig(LuceneVersion.LUCENE_48, analyzer) { OpenMode = OpenMode.CREATE, RAMBufferSizeMB = 64, MaxBufferedDocs = Documents / 8, MergeScheduler = new SerialMergeScheduler(), Similarity = new BM25Similarity() };
    var clock = Stopwatch.StartNew();
    using var writer = new IndexWriter(directory, config);
    add(writer);
    int segments; using (DirectoryReader written = DirectoryReader.Open(writer, true)) segments = written.Leaves.Count;
    double adding = clock.Elapsed.TotalSeconds; writer.ForceMerge(1);
    Report(name + ", per document", adding * 1e6 / Documents, 0, 0); Report(name + ", merge", (clock.Elapsed.TotalSeconds - adding) * 1e6 / Documents, 0, 0);
    Console.WriteLine($"{"",36}{segments,10} segments merged");
}

Doc Document(Product product, int number) =>
[
    new StringField("id", number.ToString(), Field.Store.YES),
    new Field("text", product.Text, stored),
    new Int32Field("price", product.Price, Field.Store.NO), new NumericDocValuesField("price", product.Price),
    new SortedDocValuesField("brand", new BytesRef(product.Brand)),
];

sealed class ProductItems(IEnumerable<Product> products) : IInputEnumerator
{
    private readonly IEnumerator<Product> items = products.GetEnumerator(); private int n = -1;
    public bool MoveNext() { if (!items.MoveNext()) return false; n++; Current = new BytesRef(items.Current.Text); return true; }
    public BytesRef Current { get; private set; } = null!;
    public IComparer<BytesRef> Comparer => null!;
    public long Weight => 1 + n % 1000;
    public BytesRef Payload => null!;
    public bool HasPayloads => false;
    public ICollection<BytesRef> Contexts => null!;
    public bool HasContexts => false;
}
