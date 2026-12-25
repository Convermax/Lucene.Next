#!/usr/bin/env dotnet
#:project ../../Lucene/Lucene.csproj

// Measures how long indexing and the usual searches take, on made-up products whose words are distributed as in real text.
//
// usage: dotnet build tools/port/speed-check.cs -o <folder> [-p:LucenePackage=<version>]     this checkout, or that package
//        dotnet <folder>/speed-check.dll [--docs 200000] [--only <regex>] [--mmap] [--no-vectors] [--threads 1] [--loop <seconds>] [--out <file.tsv>] [--index <folder>]
//        dotnet <folder>/speed-check.dll compare <before.tsv,...> <after.tsv,...>            the fastest run of each
//
// Run two builds in turn, three times or more, and compare all runs of each. --threads lets others search the same at the same
// time: what they share shows as time. --loop repeats what --only names, for a profiler:
// dotnet-trace collect -p <process> --profile dotnet-sampled-thread-time
//
// --index keeps the index, or takes the one that is there, and then builds it once more from what it holds. index-check/SpeedCheck.java does the
// same on the same index with Java's own Lucene: docs/performance.md.

using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using Lucene.Analysis.Standard;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Store;
using static Lucene.Search.BooleanClause;
using Doc = Lucene.Documents.Document;
using Field = Lucene.Documents.Field;
using LDir = Lucene.Store.Directory;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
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

// Once a part of it was built as Debug, and nobody saw it in the numbers
if (AppDomain.CurrentDomain.GetAssemblies().Concat([typeof(IndexWriter).Assembly, typeof(Lucene.Support.Arrays).Assembly])
    .FirstOrDefault(a => a.GetName().Name!.StartsWith("Lucene") && a.GetCustomAttribute<DebuggableAttribute>() is { IsJITOptimizerDisabled: true }) is { } slow)
    throw new InvalidOperationException($"{slow.GetName().Name} is not optimized, so there is nothing to measure");

// ahead of what else runs here, and on Intel's hybrid processors on the fast cores
if (OperatingSystem.IsWindows()) Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.High;
Thread.CurrentThread.Priority = ThreadPriority.Highest;
string? Option(string name) => Array.IndexOf(args, name) is var i and >= 0 ? args[i + 1] : null;
int documents = int.Parse(Option("--docs") ?? "200000"), loop = int.Parse(Option("--loop") ?? "0"), searching = int.Parse(Option("--threads") ?? "1");
var only = new Regex(Option("--only") ?? "");
var results = new List<string>();
Console.WriteLine($"Lucene {typeof(IndexWriter).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion} on .NET {Environment.Version}, {documents} documents, process {Environment.ProcessId}");

const int Vocabulary = 60_000, Dimensions = 96;
var random = new Random(7);
string[] words = [.. Enumerable.Range(0, Vocabulary).Select(Word).Distinct()];
double[] shares = new double[words.Length];
for (int i = 0; i < shares.Length; i++) shares[i] = (i == 0 ? 0 : shares[i - 1]) + 1 / Math.Pow(i + 2.7, 1.05);
string Pick() => words[Math.Min(words.Length - 1, Array.BinarySearch(shares, random.NextDouble() * shares[^1]) is var i && i < 0 ? ~i : i)];
string Text(int from, int to) => string.Join(' ', Enumerable.Range(0, random.Next(from, to)).Select(_ => Pick()));
float[] Point() { var v = new float[Dimensions]; for (int i = 0; i < v.Length; i++) v[i] = random.NextSingle() - 0.5f; return v; }

string? keep = Option("--index"); bool ready = keep != null && System.IO.Directory.Exists(keep);
string folder = keep ?? Path.Combine(Path.GetTempPath(), $"speed-check-{Environment.ProcessId}");
using (LDir directory = args.Contains("--mmap") ? new MMapDirectory(new DirectoryInfo(folder)) : new NIOFSDirectory(new DirectoryInfo(folder)))
{
    var stored = new FieldType(TextField.TypeStored); stored.StoreTermVectors = true; stored.StoreTermVectorPositions = true;
    if (!ready) { Build("index, first run", Math.Min(documents, 40_000)); Build("index", documents); }

    using var reader = DirectoryReader.Open(directory);
    var searcher = new IndexSearcher(reader); searcher.QueryCache = null!;
    LeafReader leaf = reader.Leaves[0].Reader;
    var all = (Query)MatchAllDocsQuery.Instance;
    var byPrice = new Sort(new SortField("price", SortFieldType.Int)); var byBrand = new Sort(new SortField("brand", SortFieldType.String));
    string often = words[12], often2 = words[25], medium = words[300], medium2 = words[420], rare = words[6000];
    float[][] points = [.. Enumerable.Range(0, 64).Select(_ => Point())]; int next = 0;
    string page = Text(150, 151); var analyzer = new StandardAnalyzer();
    if (keep != null)
    {
        // what is asked has to be the same in every run, whoever built the index
        string questions = keep + ".questions";
        if (!ready) File.WriteAllLines(questions, [page, .. points.Select(point => string.Join(' ', point))]);
        string[] asked = File.ReadAllLines(questions); page = asked[0]; points = [.. asked.Skip(1).Select(line => line.Split(' ').Select(float.Parse).ToArray())];
    }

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
            Scorer scorer = one.CreateWeight(one.Rewrite(query), ScoreMode.Complete, 1).GetScorer(reader.Leaves[0]); DocIdSetIterator docs = scorer.GetIterator(); float sum = 0;
            for (int doc = docs.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = docs.NextDoc()) sum += scorer.Score();
            return (int)sum;
        });
    Measure("count, and", () => searcher.Count(Bool(Occur.Filter, often, often2)));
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
    if (!args.Contains("--no-vectors")) Measure("nearest vectors", () => searcher.Search(new KnnFloatVectorQuery("vector", points[next = (next + 1) % points.Length], 20), 20).ScoreDocs.Length);
    Measure("match all", () => (int)searcher.Search(all, 20).TotalHits.Value);
    Measure("analysis", () =>
    {
        int sum = 0; using var stream = analyzer.GetTokenStream("text", page); stream.Reset(); while (stream.IncrementToken()) sum++; stream.End(); return sum;
    });

    if (keep != null && only.IsMatch("index again")) Again();

    void Again()
    {
        var made = new Doc[documents]; Again again = new(leaf, stored);
        for (int i = 0; i < documents; i++) made[i] = again.Document(i);
        foreach (string name in new[] { "index again, first run", "index again" })
        {
            string other = keep + ".again"; using LDir copy = args.Contains("--mmap") ? new MMapDirectory(new DirectoryInfo(other)) : new NIOFSDirectory(new DirectoryInfo(other));
            var config = new IndexWriterConfig(new StandardAnalyzer()); config.SetOpenMode(OpenMode.Create); config.SetRAMBufferSizeMB(64); config.SetMergeScheduler(new SerialMergeScheduler());
            GC.Collect(); var clock = Stopwatch.StartNew();
            using (var writer = new IndexWriter(copy, config))
            {
                foreach (Doc doc in made) writer.AddDocument(doc);
                double adding = clock.Elapsed.TotalSeconds; writer.ForceMerge(1);
                Report(name + ", per document", adding * 1e6 / documents, 0, 0); Report(name + ", merge", (clock.Elapsed.TotalSeconds - adding) * 1e6 / documents, 0, 0);
            }

            System.IO.Directory.Delete(other, true);
        }
    }

    void Build(string name, int count)
    {
        var config = new IndexWriterConfig(new StandardAnalyzer()); config.SetOpenMode(OpenMode.Create); config.SetRAMBufferSizeMB(64); config.SetMergeScheduler(new SerialMergeScheduler());
        random = new Random(7); long bytes = GC.GetAllocatedBytesForCurrentThread(), reads = Reads(); var clock = Stopwatch.StartNew(); double merging;
        using (var writer = new IndexWriter(directory, config))
        {
            for (int i = 0; i < count; i++)
            {
                int price = random.Next(100_000);
                var doc = new Doc { };
                doc.Add(new StringField("id", i.ToString(), Field.Store.Yes));
                doc.Add(new Field("text", Text(10, 60), stored));
                doc.Add(new IntPoint("price", price)); doc.Add(new NumericDocValuesField("price", price));
                doc.Add(new SortedDocValuesField("brand", new Lucene.Util.BytesRef(words[random.Next(3000)])));
                if (i % 8 == 0 && !args.Contains("--no-vectors")) doc.Add(new KnnFloatVectorField("vector", Point()));
                writer.AddDocument(doc);
            }

            double adding = clock.Elapsed.TotalSeconds; writer.ForceMerge(1); merging = clock.Elapsed.TotalSeconds - adding;
            Report(name + ", per document", adding * 1e6 / count, (GC.GetAllocatedBytesForCurrentThread() - bytes) / count, 0);
        }

        Report(name + ", merge", merging * 1e6 / count, 0, (double)(Reads() - reads) / count);
    }
}

if (keep == null) System.IO.Directory.Delete(folder, true);
if (Option("--out") is { } file) File.WriteAllLines(file, results);

// deterministic, pronounceable, of the length words have
static string Word(int n) { string s = ""; for (long x = n * 2654435761L % 4294967296L | 1; s.Length < 4 + n % 7; x = x * 6364136223846793005L + 1442695040888963407L & long.MaxValue) s += "bcdfghklmnprstvz"[(int)(x >> 40 & 15)].ToString() + "aeiou"[(int)((x >> 33 & 1023) % 5)]; return s; }

void Report(string name, double microseconds, double bytes, double reads)
{
    results.Add($"{name}\t{microseconds:f3}\t{bytes:f0}\t{reads:f1}");
    Console.WriteLine($"{name,-36}{microseconds,10:n1} us{bytes / 1024,10:n1} KB{reads,10:n1} reads");
}

// how often this process has asked the system for a piece of a file
static long Reads()
{
    if (!OperatingSystem.IsWindows()) return long.Parse(File.ReadLines("/proc/self/io").First(line => line.StartsWith("syscr")).Split(' ')[1]);
    [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool GetProcessIoCounters(nint process, [System.Runtime.InteropServices.Out] long[] counters);
    var counters = new long[6]; GetProcessIoCounters(-1, counters); return counters[0];
}

// warm until the compiler has settled, then the fastest of fifteen rounds
void Measure(string name, Func<int> action)
{
    if (!only.IsMatch(name)) return;
    var clock = Stopwatch.StartNew(); int calls = 0, sink = 0;
    while (clock.Elapsed.TotalSeconds < 1.2 || calls < 60) { sink += action(); calls++; if (calls % 40 == 0 && clock.Elapsed.TotalSeconds < 1) Thread.Sleep(5); }
    for (clock.Restart(); clock.Elapsed.TotalSeconds < loop;) sink += action();
    bool stop = false; var others = Enumerable.Range(1, searching - 1).Select(_ => new Thread(() => { while (!Volatile.Read(ref stop)) action(); })).ToList(); others.ForEach(thread => thread.Start());
    clock.Restart(); sink += action(); int perRound = Math.Max(1, (int)(0.08 / clock.Elapsed.TotalSeconds));
    var rounds = new double[15]; long bytes = GC.GetAllocatedBytesForCurrentThread(), reads = Reads();
    for (int r = 0; r < rounds.Length; r++) { clock.Restart(); for (int i = 0; i < perRound; i++) sink += action(); rounds[r] = clock.Elapsed.TotalMicroseconds / perRound; }
    bytes = GC.GetAllocatedBytesForCurrentThread() - bytes; reads = Reads() - reads;
    Volatile.Write(ref stop, true); others.ForEach(thread => thread.Join());
    Report(name, rounds.Min(), (double)bytes / perRound / rounds.Length, (double)reads / perRound / rounds.Length);
    if (sink == int.MinValue) Console.WriteLine();
}

// the documents of an index as they were added
sealed class Again(LeafReader leaf, FieldType stored)
{
    private readonly StoredFields fields = leaf.GetStoredFields(); private readonly NumericDocValues price = leaf.GetNumericDocValues("price");
    private readonly SortedDocValues brand = leaf.GetSortedDocValues("brand"); private readonly FloatVectorValues? vectors = leaf.GetFloatVectorValues("vector"); private KnnVectorValues.DocIndexIterator? places;

    public Doc Document(int i)
    {
        Doc was = fields.GetDocument(i), doc = new(); price.AdvanceExact(i); brand.AdvanceExact(i);
        doc.Add(new StringField("id", was.Get("id"), Field.Store.Yes)); doc.Add(new Field("text", was.Get("text"), stored));
        doc.Add(new IntPoint("price", (int)price.LongValue)); doc.Add(new NumericDocValuesField("price", price.LongValue));
        doc.Add(new SortedDocValuesField("brand", Lucene.Util.BytesRef.DeepCopyOf(brand.LookupOrd(brand.OrdValue))));
        if (vectors == null) return doc;
        places ??= vectors.GetIterator(); if (places.DocID < i) places.Advance(i);
        if (places.DocID == i) doc.Add(new KnnFloatVectorField("vector", (float[])vectors.GetVectorValue(places.Index).Clone()));
        return doc;
    }
}
