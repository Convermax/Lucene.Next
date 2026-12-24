#!/usr/bin/env dotnet
#:project ../../Lucene/Lucene.csproj

// Indexes random documents and compares thirteen query shapes, top hits, sorting and nearest vectors with a brute-force answer,
// and the score of each first hit with the one its explanation prints. Takes about a minute; exit code 1 when a check fails.
//
// usage: dotnet tools/port/query-check.cs [number of seeds, 12 by default]

using System.Globalization;
using System.Reflection;
using Lucene.Analysis.Standard;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Doc = Lucene.Documents.Document;
using Field = Lucene.Documents.Field;
using LDir = Lucene.Store.Directory;

Console.WriteLine($"Lucene {typeof(IndexWriter).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion} on .NET {Environment.Version}");
int fails = 0, checks = 0; var bad = new Dictionary<string, int>();
void Check(string name, bool ok, string detail = "") { checks++; if (!ok) { fails++; bad[name] = bad.GetValueOrDefault(name) + 1; if (bad[name] <= 2) Console.WriteLine($"  FAIL {name} {detail}"); } }
void Guard(string name, Action a) { try { a(); } catch (Exception e) { while (e.InnerException != null) e = e.InnerException; Check(name, false, e.GetType().Name + ": " + e.Message.Split('\n')[0] + " @ " + string.Join("\n        ", (e.StackTrace ?? "").Split('\n').Select(x => x.Trim()).Take(9))); } }
int seeds = args.Length > 0 ? int.Parse(args[0]) : 12;
for (int seed = 1; seed <= seeds; seed++)
{
    var r = new Random(seed); int n = r.Next(2) == 0 ? r.Next(50, 800) : r.Next(5000, 14000); int vocab = r.Next(5, 40), dim = 16;
    var docs = new List<(string[] w, int num, float[] v)>();
    for (int i = 0; i < n; i++) docs.Add((Enumerable.Range(0, r.Next(1, 25)).Select(_ => "w" + (int)(Math.Pow(r.NextDouble(), 2) * vocab)).ToArray(), r.Next(0, 1000), Enumerable.Range(0, dim).Select(_ => (float)(r.NextDouble() - 0.5)).ToArray()));
    bool mmap = seed % 2 == 0; string path = Path.Combine(Path.GetTempPath(), $"smoke-{Environment.ProcessId}-{seed}");
    LDir dir = mmap ? new MMapDirectory(new DirectoryInfo(path)) : new ByteBuffersDirectory();
    var live = new HashSet<int>(Enumerable.Range(0, n));
    Guard("index", () =>
    {
        var cfg = new IndexWriterConfig(new StandardAnalyzer()); cfg.SetMaxBufferedDocs(r.Next(20, 5000));
        using var w = new IndexWriter(dir, cfg);
        for (int i = 0; i < n; i++)
        {
            var d = new Doc(); d.Add(new StringField("id", i.ToString(), Field.Store.YES)); d.Add(new TextField("t", string.Join(' ', docs[i].w), Field.Store.NO));
            d.Add(new IntPoint("p", docs[i].num)); d.Add(NumericDocValuesField.IndexedField("p", docs[i].num)); d.Add(new NumericDocValuesField("q", docs[i].num)); d.Add(new KnnFloatVectorField("v", docs[i].v)); w.AddDocument(d);
        }
        for (int i = 0; i < n / 20; i++) { int x = r.Next(n); w.DeleteDocuments(new Term("id", x.ToString())); live.Remove(x); }
        if (r.Next(3) == 0) w.ForceMerge(1); w.Commit();
    });
    if (fails > 0 && bad.ContainsKey("index")) continue;
    using var reader = DirectoryReader.Open(dir); var s = new IndexSearcher(reader); s.SetQueryCache(r.Next(2) == 0 ? null! : s.GetQueryCache());
    HashSet<int> Ids(Query q) => s.Search(q, n + 1).scoreDocs.Select(h => int.Parse(s.StoredFields().Document(h.doc).Get("id"))).ToHashSet();
    HashSet<int> Want(Func<(string[] w, int num, float[] v), bool> f) => live.Where(i => f(docs[i])).ToHashSet();
    Query T(string x) => new TermQuery(new Term("t", x)); string W() => "w" + r.Next(vocab);
    void Same(string name, Query q, Func<(string[] w, int num, float[] v), bool> f) => Guard(name, () =>
    {
        var want = Want(f); var got = Ids(q); Check(name, got.SetEquals(want), $"seed {seed} n {n} want {want.Count} got {got.Count} {q}"); Check(name + " count", s.Count(q) == want.Count, $"seed {seed} want {want.Count} got {s.Count(q)} {q}");
        var top = s.Search(q, 10).scoreDocs; var all = s.Search(q, n + 1).scoreDocs.Take(10).ToArray();
        Check(name + " top10", top.Length == all.Length && top.Zip(all).All(z => z.First.doc == z.Second.doc && Math.Abs(z.First.score - z.Second.score) < 1e-5), $"seed {seed} {q}");
        if (top.Length > 0) { string why = s.Explain(q, top[0].doc).ToString().Split('\n')[0]; Check(name + " explain", Math.Abs(float.Parse(why.Split(' ')[0], CultureInfo.InvariantCulture) - top[0].score) < 1e-4, $"seed {seed} score {top[0].score} explained as {why}"); }
    });
    for (int k = 0; k < 12; k++)
    {
        string a = W(), b = W(), c = W(); int lo = r.Next(1000), hi = lo + r.Next(400);
        BooleanQuery.Builder B() => new BooleanQuery.Builder();
        Same("term", T(a), x => x.w.Contains(a));
        Same("must", B().Add(T(a), BooleanClause.Occur.MUST).Add(T(b), BooleanClause.Occur.MUST).Add(T(c), BooleanClause.Occur.MUST).Build(), x => x.w.Contains(a) && x.w.Contains(b) && x.w.Contains(c));
        Same("filter", B().Add(T(a), BooleanClause.Occur.FILTER).Add(T(b), BooleanClause.Occur.FILTER).Add(T(c), BooleanClause.Occur.FILTER).Build(), x => x.w.Contains(a) && x.w.Contains(b) && x.w.Contains(c));
        Same("should", B().Add(T(a), BooleanClause.Occur.SHOULD).Add(T(b), BooleanClause.Occur.SHOULD).Add(T(c), BooleanClause.Occur.SHOULD).Build(), x => x.w.Contains(a) || x.w.Contains(b) || x.w.Contains(c));
        Same("must+not", B().Add(T(a), BooleanClause.Occur.MUST).Add(T(b), BooleanClause.Occur.MUST_NOT).Build(), x => x.w.Contains(a) && !x.w.Contains(b));
        if (a != b && b != c && a != c) Same("minShouldMatch", B().Add(T(a), BooleanClause.Occur.SHOULD).Add(T(b), BooleanClause.Occur.SHOULD).Add(T(c), BooleanClause.Occur.SHOULD).SetMinimumNumberShouldMatch(2).Build(), x => new[] { a, b, c }.Count(z => x.w.Contains(z)) >= 2);
        bool Phrase(string[] w, params string[] p) => Enumerable.Range(0, Math.Max(0, w.Length - p.Length + 1)).Any(i => p.Select((z, j) => w[i + j] == z).All(z => z));
        Same("phrase", new PhraseQuery("t", a, b), x => Phrase(x.w, a, b)); Same("phrase3", new PhraseQuery("t", a, b, c), x => Phrase(x.w, a, b, c));
        Same("phrase+filter", B().Add(new PhraseQuery("t", a, b), BooleanClause.Occur.FILTER).Add(T(c), BooleanClause.Occur.FILTER).Add(IntPoint.NewRangeQuery("p", lo, hi), BooleanClause.Occur.FILTER).Build(), x => Phrase(x.w, a, b) && x.w.Contains(c) && x.num >= lo && x.num <= hi);
        Same("pointRange", IntPoint.NewRangeQuery("p", lo, hi), x => x.num >= lo && x.num <= hi);
        Same("skipRange", NumericDocValuesField.NewSlowRangeQuery("p", lo, hi), x => x.num >= lo && x.num <= hi);
        Same("dvRange", NumericDocValuesField.NewSlowRangeQuery("q", lo, hi), x => x.num >= lo && x.num <= hi);
        Same("skipRange+terms", B().Add(NumericDocValuesField.NewSlowRangeQuery("p", lo, hi), BooleanClause.Occur.FILTER).Add(T(a), BooleanClause.Occur.FILTER).Add(T(b), BooleanClause.Occur.MUST).Build(), x => x.num >= lo && x.num <= hi && x.w.Contains(a) && x.w.Contains(b));
        Guard("sort", () => { var f = s.Search(T(a), 20, new Sort(new SortField("p", SortField.Type.INT))).scoreDocs.Select(h => docs[int.Parse(s.StoredFields().Document(h.doc).Get("id"))].num).ToArray(); var want = Want(x => x.w.Contains(a)).Select(i => docs[i].num).OrderBy(x => x).Take(20).ToArray(); Check("sort", f.SequenceEqual(want), $"seed {seed}"); });
        // The search is approximate and one may find only four of the ten: their average is what tells a broken graph.
        Guard("knn", () =>
        {
            int found = 0, wanted = 0;
            for (int i = 0; i < 20; i++)
            {
                var q = Enumerable.Range(0, dim).Select(_ => (float)(r.NextDouble() - 0.5)).ToArray(); var got = Ids(new KnnFloatVectorQuery("v", q, 10));
                var want = live.OrderBy(i => docs[i].v.Zip(q).Sum(z => (z.First - z.Second) * (z.First - z.Second))).Take(10).ToHashSet();
                Check("knn count", got.Count == want.Count, $"seed {seed} n {n} got {got.Count}"); found += got.Intersect(want).Count(); wanted += want.Count;
            }

            Check("knn recall", found > 0.75 * wanted, $"seed {seed} n {n} found {found} of {wanted}");
        });
    }
    Guard("close", () => { reader.Dispose(); dir.Dispose(); if (mmap) System.IO.Directory.Delete(path, true); });
}
Console.WriteLine($"{checks} checks, {fails} failed: {string.Join(", ", bad.Select(x => $"{x.Key} {x.Value}"))}");
return fails == 0 ? 0 : 1;
