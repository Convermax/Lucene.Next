#!/usr/bin/env dotnet
#:package Lucene.Net@4.8.0-beta00018
#:package Lucene.Net.Analysis.Common@4.8.0-beta00018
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
using Lucene.Net.Index;
using Lucene.Net.Search;
using Lucene.Net.Search.Similarities;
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
using (LDir directory = Open(keep))
{
    if (!ready) Index(directory, "index", Products(Documents).Select(Document));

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
}

if (Only.IsMatch("index again"))
{
    Doc[] made = [.. Products(Documents).Select(Document)];
    foreach (string name in new[] { "index again, first run", "index again" })
    {
        string other = keep + ".again"; GC.Collect();
        using (LDir copy = Open(other)) Index(copy, name, made);
        System.IO.Directory.Delete(other, true);
    }
}

End();

void Index(LDir directory, string name, IEnumerable<Doc> products)
{
    var config = new IndexWriterConfig(LuceneVersion.LUCENE_48, analyzer) { OpenMode = OpenMode.CREATE, RAMBufferSizeMB = 64, MergeScheduler = new SerialMergeScheduler(), Similarity = new BM25Similarity() };
    var clock = Stopwatch.StartNew();
    using var writer = new IndexWriter(directory, config);
    foreach (Doc doc in products) writer.AddDocument(doc);
    double adding = clock.Elapsed.TotalSeconds; writer.ForceMerge(1);
    Report(name + ", per document", adding * 1e6 / Documents, 0, 0); Report(name + ", merge", (clock.Elapsed.TotalSeconds - adding) * 1e6 / Documents, 0, 0);
}

Doc Document(Product product, int number) =>
[
    new StringField("id", number.ToString(), Field.Store.YES),
    new Field("text", product.Text, stored),
    new Int32Field("price", product.Price, Field.Store.NO), new NumericDocValuesField("price", product.Price),
    new SortedDocValuesField("brand", new BytesRef(product.Brand)),
];
