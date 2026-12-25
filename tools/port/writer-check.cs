#!/usr/bin/env dotnet
#:project ../../Lucene/Lucene.csproj

// Uses an index the way a server does: many threads, operations that fail, readers reopened again and again, commits that must last.
// Each check exists because it once failed. Takes about a minute and a half; exit code 1 when a check fails.
//
// usage: dotnet tools/port/writer-check.cs [check]...      all by default: startup, locks, readers, mapped, vectors, documents, rejected, cache,
//                                                          commits, failures, refused, clock, culture, disk

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using Lucene.Analysis;
using Lucene.Analysis.Standard;
using Lucene.Analysis.TokenAttributes;
using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using Directory = System.IO.Directory;
using Field = Lucene.Documents.Field;

if (args is ["first-use", string codec, string postings, string docValues]) return FirstUse(codec, postings, docValues);
string root = Directory.CreateTempSubdirectory("writer-check-").FullName;
int failed = 0;
(string Name, Action Run)[] checks = [("startup", Startup), ("locks", Locks), ("readers", Readers), ("mapped", Mapped), ("vectors", Vectors), ("documents", Documents), ("rejected", Rejected), ("cache", Cache), ("commits", Commits), ("failures", Failures), ("refused", Refused), ("clock", Clock), ("culture", Culture), ("disk", Disk)];
Console.WriteLine($"Lucene {typeof(IndexWriter).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion} on .NET {Environment.Version}");
foreach (string unknown in args.Except(checks.Select(c => c.Name))) { Console.WriteLine($"unknown check: {unknown}"); return 2; }
foreach ((string name, Action run) in checks) if (args.Length == 0 || args.Contains(name)) run();
Directory.Delete(root, true);
Console.WriteLine(failed == 0 ? "all passed" : $"{failed} FAILED");
return failed == 0 ? 0 : 1;

void Report(string name, bool ok, string result, Errors? errors = null)
{
    if (!ok) failed++;
    Console.WriteLine($"{(ok ? "ok    " : "FAILED")} {name,-10} {result}");
    foreach ((string error, int count) in (errors ?? new()).OrderByDescending(e => e.Value).Take(4)) Console.WriteLine($"                    {count} x {error}");
}

// The first use of the codecs by many threads at once, as when a server opens all its indexes. Static constructors that wait for each other show only in a new process.
void Startup()
{
    static string Any(ICollection<string> names) => names.ElementAt(Random.Shared.Next(names.Count));
    Errors errors = new();
    const int runs = 30;
    for (int i = 0; i < runs; i++) errors.Catch(() =>
    {
        ProcessStartInfo start = new(Environment.ProcessPath!) { RedirectStandardOutput = true };
        if (Path.GetFileNameWithoutExtension(start.FileName) == "dotnet") start.ArgumentList.Add(typeof(Errors).Assembly.Location);
        foreach (string argument in new[] { "first-use", Any(Codec.AvailableCodecs), Any(PostingsFormat.AvailablePostingsFormats), Any(DocValuesFormat.AvailableDocValuesFormats) }) start.ArgumentList.Add(argument);
        using Process process = Process.Start(start)!;
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        if (!process.WaitForExit(30_000)) { process.Kill(); throw new TimeoutException("a process that did not end"); }
        if (process.ExitCode != 0) throw new InvalidOperationException(output.Result);
    });
    Report("startup", errors.Total == 0, $"{errors.Total} of {runs} processes failed when their threads used the codecs for the first time", errors);
}

static int FirstUse(string codec, string postings, string docValues)
{
    Action[] uses =
    [
        () => _ = Codec.Default, () => Codec.ForName(codec), () => PostingsFormat.ForName(postings), () => DocValuesFormat.ForName(docValues),
        () => _ = Codec.AvailableCodecs, () => _ = PostingsFormat.AvailablePostingsFormats, () => _ = DocValuesFormat.AvailableDocValuesFormats,
        () => RuntimeHelpers.RunClassConstructor(typeof(IndexWriter).TypeHandle), () => RuntimeHelpers.RunClassConstructor(typeof(SegmentReader).TypeHandle),
        () => { using ByteBuffersDirectory directory = new(); using IndexWriter writer = new(directory, Config()); Add(writer, "1"); writer.Commit(); Count(directory); },
    ];
    Errors errors = new();
    using Barrier barrier = new(2 * uses.Length);
    InThreads(2 * uses.Length, t => { barrier.SignalAndWait(); errors.Catch(uses[t % uses.Length]); });
    foreach (string error in errors.Keys) Console.WriteLine(error);
    return errors.Total;
}

// Locks of unrelated indexes, taken and released by many threads at once. All of them pass through one shared set.
void Locks()
{
    Errors errors = new();
    InThreads(16, t =>
    {
        using FSDirectory directory = FSDirectory.Open(new DirectoryInfo(Path.Combine(root, $"lock-{t}")));
        for (int i = 0; i < 2000; i++) errors.Catch(() => directory.ObtainLock(IndexWriter.WriteLockName).Dispose());
        for (int i = 0; i < 20; i++) errors.Catch(() =>
        {
            using IndexWriter writer = new(directory, Config());
            Add(writer, i.ToString());
        });
    });
    Report("locks", errors.Total == 0, $"{errors.Total} errors in 32000 locks and 320 writers", errors);

    foreach (LockFactory factory in new LockFactory[] { NativeFSLockFactory.Instance, SimpleFSLockFactory.Instance })
    {
        using FSDirectory directory = FSDirectory.Open(new DirectoryInfo(Path.Combine(root, factory.GetType().Name)), factory);
        IndexWriter first = new(directory, Config());
        bool refused = false;
        try { new IndexWriter(directory, Config()).Dispose(); } catch (LockObtainFailedException) { refused = true; }
        errors.Catch(first.Dispose);
        Report("locks", refused, $"{factory.GetType().Name} {(refused ? "refuses" : "allows")} a second writer");
    }
}

// A reader reopened again and again while one large segment stays the same.
void Readers()
{
    using ByteBuffersDirectory directory = new();
    using IndexWriter writer = new(directory, Config());
    for (int i = 0; i < 2000; i++) Add(writer, i.ToString());
    writer.ForceMerge(1);
    writer.Commit();
    List<WeakReference> old = [];
    DirectoryReader last = Reopen(directory, writer, old);
    for (int i = 0; i < 5; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
    int alive = old.Count(r => r.IsAlive);
    Report("readers", alive < 5, $"{alive} of {old.Count} closed readers still in memory");
    last.Dispose();
}

[MethodImpl(MethodImplOptions.NoInlining)]
DirectoryReader Reopen(ByteBuffersDirectory directory, IndexWriter writer, List<WeakReference> old)
{
    DirectoryReader reader = DirectoryReader.Open(directory);
    for (int i = 0; i < 200; i++)
    {
        Add(writer, $"new {i}");
        writer.Commit();
        if (DirectoryReader.OpenIfChanged(reader) is not { } newer) continue;
        old.Add(new WeakReference(reader));
        reader.Dispose();
        reader = newer;
    }
    return reader;
}

// Mapped files that are closed while other threads read them. A read of memory that is no longer mapped cannot be caught: it ends this process.
void Mapped()
{
    const int count = 100_000;
    using MMapDirectory directory = new(new DirectoryInfo(Path.Combine(root, "mapped")));
    using (IndexOutput output = directory.CreateOutput("numbers", IOContext.Default)) for (int i = 0; i < count; i++) output.WriteInt(i);
    IndexInput? open = null;
    bool done = false;
    int closed = 0;
    long reads = 0, wrong = 0;
    Errors errors = new();
    InThreads(9, t =>
    {
        Random random = new(t);
        for (Stopwatch clock = Stopwatch.StartNew(); t == 0 && clock.Elapsed.TotalSeconds < 4; closed++)
        {
            IndexInput input = directory.OpenInput("numbers", IOContext.Default);
            Volatile.Write(ref open, input);
            Thread.SpinWait(random.Next(20_000));
            input.Dispose();
        }

        if (t == 0) Volatile.Write(ref done, true);
        int[] some = new int[256];
        while (!Volatile.Read(ref done))
        {
            if (Volatile.Read(ref open) is not { } input) continue;
            IndexInput? mine = null;
            try
            {
                mine = (IndexInput)input.Clone();
                IRandomAccessInput numbers = mine.GetRandomAccessSlice(0, mine.Length);
                while (true)
                {
                    int i = random.Next(count - some.Length);
                    mine.Seek(i * 4L);
                    mine.ReadInts(some, 0, some.Length);
                    if (numbers.ReadInt(i * 4L) != i || some[0] != i || some[^1] != i + some.Length - 1) Interlocked.Increment(ref wrong);
                    Interlocked.Increment(ref reads);
                }
            }
            catch (ObjectDisposedException) { }
            // As in the Java, a clone made at the very moment of closing finds no memory to share.
            catch (NullReferenceException) when (mine == null) { }
            catch (Exception e) { errors.Catch(() => throw e); }
        }
    });
    Report("mapped", wrong == 0 && errors.Total == 0 && reads > 0, $"{wrong} of {reads} reads wrong, {errors.Total} errors while {closed} mapped files were closed", errors);
}

// The same for vectors, which are compared where they are in the mapped file, by the graph and one after the other.
void Vectors()
{
    const int count = 2_000, dimensions = 300;
    DirectoryInfo folder = new(Path.Combine(root, "vectors"));
    float[][] vectors = [.. Enumerable.Range(0, count).Select(seed => new Random(seed)).Select(random => Enumerable.Range(0, dimensions).Select(_ => random.NextSingle() - 0.5f).ToArray())];
    using (MMapDirectory directory = new(folder))
    using (IndexWriter writer = new(directory, new IndexWriterConfig(new StandardAnalyzer()).SetRAMBufferSizeMB(64)))
    {
        foreach (float[] vector in vectors)
        {
            Document document = new();
            document.Add(new KnnFloatVectorField("vector", vector, VectorSimilarityFunction.Euclidean));
            writer.AddDocument(document);
        }
    }

    DirectoryReader? open = null;
    bool done = false;
    int closed = 0;
    long searches = 0, wrong = 0;
    Errors errors = new();
    InThreads(9, t =>
    {
        Random random = new(t);
        for (Stopwatch clock = Stopwatch.StartNew(); t == 0 && clock.Elapsed.TotalSeconds < 4; closed++)
        {
            using MMapDirectory directory = new(folder);
            DirectoryReader reader = DirectoryReader.Open(directory);
            Volatile.Write(ref open, reader);
            Thread.SpinWait(random.Next(200_000));
            reader.Dispose();
        }

        if (t == 0) Volatile.Write(ref done, true);
        while (!Volatile.Read(ref done))
        {
            if (Volatile.Read(ref open) is not { } reader) continue;
            errors.Catch(() =>
            {
                try
                {
                    float[] asked = vectors[random.Next(count)];
                    TopKnnCollector collector = new(random.Next(2) == 0 ? 30 : count, int.MaxValue);
                    reader.Leaves[0].Reader.SearchNearestVectors("vector", asked, collector, AcceptDocs.FromLiveDocs(null, count));
                    foreach (ScoreDoc hit in collector.GetTopDocs().ScoreDocs)
                        if (Math.Abs(hit.Score - VectorSimilarityFunction.Euclidean.Compare(asked, vectors[hit.Doc])) > 1e-5) Interlocked.Increment(ref wrong);
                    Interlocked.Increment(ref searches);
                }
                catch (ObjectDisposedException) { }
            });
        }
    });
    Report("vectors", wrong == 0 && errors.Total == 0 && searches > 0, $"{wrong} hits of {searches} searches wrong, {errors.Total} errors while {closed} indexes were closed", errors);
}

// Threads that add documents while another one commits, with a buffer small enough to flush all the time.
void Documents()
{
    Errors errors = new();
    int runs = 0, stuck = 0, missing = 0;
    for (long end = Environment.TickCount64 + 15_000; Environment.TickCount64 < end && stuck == 0; runs++)
    {
        using ByteBuffersDirectory directory = new();
        IndexWriterConfig config = Config();
        config.SetRAMBufferSizeMB(0.2);
        IndexWriter writer = new(directory, config);
        int added = 0;
        bool stop = false;
        string text = new('x', 300);
        List<Thread> threads = [.. Enumerable.Range(0, 10).Select(t => new Thread(() => errors.Catch(() =>
        {
            for (int i = 0; i < 1500; i++) { Add(writer, $"{t}-{i}-{text}"); Interlocked.Increment(ref added); }
        })) { IsBackground = true })];
        Thread committer = new(() => errors.Catch(() => { while (!Volatile.Read(ref stop)) writer.Commit(); })) { IsBackground = true };
        threads.ForEach(thread => thread.Start());
        committer.Start();
        bool ended = threads.All(thread => thread.Join(20_000));
        Volatile.Write(ref stop, true);
        if (!ended || !committer.Join(20_000)) { stuck++; break; }
        errors.Catch(() => { writer.Dispose(); missing += added - Count(directory); });
    }
    Report("documents", missing == 0 && stuck == 0 && errors.Total == 0, $"{missing} documents lost, {stuck} writers stuck, {errors.Total} errors in {runs} runs", errors);
}

// Documents that are empty, or turn out to be invalid while they are added, and a reader of the same writer reopened all the time.
void Rejected()
{
    Errors errors = new();
    IEnumerable<Document> invalid = Enumerable.Range(0, 1).Select<int, Document>(_ => throw new InvalidDataException());
    int added = 0, found = 0;
    for (int run = 0; run < 5; run++)
    {
        using ByteBuffersDirectory directory = new();
        IndexWriter writer = new(directory, Config());
        bool done = false;
        Thread reopen = new(() => errors.Catch(() =>
        {
            DirectoryReader reader = DirectoryReader.Open(writer, true, true);
            while (!Volatile.Read(ref done)) if (DirectoryReader.OpenIfChanged(reader) is { } newer) { reader.Dispose(); reader = newer; }
            reader.Dispose();
        }));
        reopen.Start();
        InThreads(8, t =>
        {
            Random random = new(run * 100 + t);
            for (int i = 0; i < 2000; i++) errors.Catch(() =>
            {
                int kind = random.Next(3);
                if (kind == 0) try { writer.AddDocuments(invalid); } catch (InvalidDataException) { }
                else if (kind == 1) writer.AddDocuments(Array.Empty<Document>());
                else { Add(writer, $"{t}-{i}"); Interlocked.Increment(ref added); }
            });
        });
        Volatile.Write(ref done, true);
        reopen.Join();
        errors.Catch(() => { writer.Dispose(); found += Count(directory); });
    }
    Report("rejected", errors.Total == 0 && found == added, $"{errors.Total} errors, {found} of {added} good documents in the index", errors);
}

// More distinct queries than the query cache holds.
void Cache()
{
    using ByteBuffersDirectory directory = new();
    using (IndexWriter writer = new(directory, Config()))
    {
        for (int i = 0; i < 30_000; i++) { Document document = []; document.Add(new IntPoint("n", i)); document.Add(new StringField("s", (i % 100).ToString(), Field.Store.No)); writer.AddDocument(document); }
        writer.ForceMerge(1);
    }
    using DirectoryReader reader = DirectoryReader.Open(directory);
    LRUQueryCache cache = new(50, 100_000_000);
    IndexSearcher searcher = new(reader);
    searcher.QueryCache = cache;
    searcher.QueryCachingPolicy = new Always();
    long smallest = long.MaxValue, wrong = 0;
    for (int i = 0; i < 1000; i++)
    {
        int low = i * 7 % 10_000, high = low + 10_000 + i % 97;
        Query range = IntPoint.NewRangeQuery("n", low, high);
        if (searcher.Count(new ConstantScoreQuery(range)) != high - low + 1) wrong++;
        searcher.Search(new BooleanQuery.Builder().Add(range, Occur.Filter).Build(), 1);
        if (i > 60) smallest = Math.Min(smallest, cache.CacheSize);
    }
    Report("cache", smallest > 25 && wrong == 0, $"never below {smallest} of 50 entries once full, {wrong} wrong counts");

    long before = cache.HitCount;
    for (int i = 0; i < 10; i++) searcher.Search(new BooleanQuery.Builder().Add(new TermInSetQuery("s", [.. Enumerable.Range(0, 40).Select(term => new BytesRef(term.ToString()))]), Occur.Filter).Build(), 1);
    long hits = cache.HitCount - before;
    Report("cache", hits == 9, $"{hits} of 9 repeated sets of terms came from the cache");
}

// Commits whose small merges take longer than the writer is told to wait.
void Commits()
{
    Errors errors = new();
    using ByteBuffersDirectory directory = new();
    IndexWriterConfig config = Config();
    config.SetMaxFullFlushMergeWaitMillis(1);
    IndexWriter writer = new(directory, config);
    for (int i = 0; i < 400; i++)
    {
        for (int j = 0; j < 40; j++) Add(writer, $"{i}-{j}");
        errors.Catch(() => writer.Commit());
    }
    errors.Catch(writer.Dispose);
    int found = Count(directory);
    Report("commits", errors.Total == 0 && found == 16_000, $"{errors.Total} of 400 commits failed, {found} of 16000 documents in the index", errors);
}

// An operation that fails once with an ordinary error. The writer must go on and lose nothing.
void Failures()
{
    foreach (string operation in new[] { "sync", "create", "rename" })
    {
        using FailingDirectory directory = new(FSDirectory.Open(new DirectoryInfo(Path.Combine(root, "fail-" + operation))));
        Errors errors = new();
        int found = 0;
        errors.Catch(() =>
        {
            IndexWriter writer = new(directory, Config());
            for (int i = 0; i < 10; i++) Add(writer, i.ToString());
            directory.Next = operation;
            try { writer.Commit(); } catch (IOException) { }
            for (int i = 10; i < 20; i++) Add(writer, i.ToString());
            writer.Dispose();
            found = Count(directory);
        });
        Report("failures", found == 20, $"{found} of 20 documents after a commit whose {operation} failed", errors);
    }
}

// Merging while Windows denies the deletion of the old files. The writer has to go on and delete them later.
void Refused()
{
    DirectoryInfo folder = new(Path.Combine(root, "refused"));
    using FSDirectory directory = FSDirectory.Open(folder);
    Errors errors = new();
    int found = 0, left = 0;
    errors.Catch(() =>
    {
        IndexWriter writer = new(directory, Config());
        for (int i = 0; i < 4; i++) { Add(writer, i.ToString()); writer.Commit(); }
        FileInfo[] old = folder.GetFiles("_*");
        foreach (FileInfo file in old) file.IsReadOnly = true;
        writer.ForceMerge(1);
        writer.Commit();
        foreach (FileInfo file in old.Where(file => File.Exists(file.FullName))) new FileInfo(file.FullName).IsReadOnly = false;
        Add(writer, "4");
        writer.Dispose();
        found = Count(directory);
        left = old.Count(file => File.Exists(file.FullName));
    });
    foreach (FileInfo file in folder.GetFiles()) file.IsReadOnly = false;
    Report("refused", found == 5 && left == 0, $"{found} of 5 documents, {left} old files left after their deletion was refused", errors);
}

// At ten megabytes a second, two of them take 0.2 seconds. That is how merges are throttled; the time is measured with the stand-in for System.nanoTime().
void Clock()
{
    RateLimiter limiter = new RateLimiter.SimpleRateLimiter(10);
    Stopwatch watch = Stopwatch.StartNew();
    bool ended = Task.Run(() => limiter.Pause(2 << 20)).Wait(5000);
    double seconds = watch.Elapsed.TotalSeconds;
    Report("clock", ended && seconds is > 0.15 and < 2, $"a pause of 0.2 seconds {(ended ? $"took {seconds:F2}" : "did not end in 5")}");
}

// The machine's culture must not change what is indexed. Turkish has a letter of its own for the lower case of I, and a bare Linux container has no culture.
void Culture()
{
    CultureInfo before = CultureInfo.CurrentCulture;
    List<string> found = [];
    foreach (string name in new[] { "en-US", "tr-TR", "" })
    {
        CultureInfo.CurrentCulture = new CultureInfo(name);
        using StandardAnalyzer analyzer = new();
        using TokenStream stream = analyzer.GetTokenStream("text", "TITLE \u0130zmir");
        ICharTermAttribute term = stream.GetAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        List<string> terms = [];
        stream.Reset();
        while (stream.IncrementToken()) terms.Add(term.ToString());
        stream.End();
        found.Add(string.Join(' ', terms));
    }
    CultureInfo.CurrentCulture = before;
    Report("culture", found.All(terms => terms == "title izmir"), $"the terms are '{string.Join("', '", found)}'");
}

// The kernel counts the flushes of every disk. None means that a power failure loses what was committed.
void Disk()
{
    if (!OperatingSystem.IsLinux()) { Console.WriteLine("-      disk       only Linux counts disk flushes, run it there"); return; }
    // a drive that survives a power failure by itself says "write through", and the kernel sends it no flush. strace -e fsync shows the calls there
    if (!System.IO.Directory.EnumerateDirectories("/sys/block").Any(disk => System.IO.Directory.Exists(disk + "/device") && File.ReadAllText(disk + "/queue/write_cache").StartsWith("write back")))
    {
        Console.WriteLine("-      disk       the drives here need no flush, so there is none to count");
        return;
    }

    using FSDirectory directory = FSDirectory.Open(new DirectoryInfo(Path.Combine(root, "disk")));
    using IndexWriter writer = new(directory, Config());
    long before = Flushes();
    for (int i = 0; i < 20; i++) { Add(writer, i.ToString()); writer.Commit(); }
    long flushes = Flushes() - before;
    Report("disk", flushes >= 20, $"{flushes} disk flushes for 20 commits into {root}");
}

static long Flushes() => File.ReadLines("/proc/diskstats").Sum(line => long.Parse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[18]));

static IndexWriterConfig Config() => new(new StandardAnalyzer());

static void Add(IndexWriter writer, string id)
{
    Document document = [];
    document.Add(new StringField("id", id, Field.Store.No));
    writer.AddDocument(document);
}

static int Count(Lucene.Store.Directory directory)
{
    using DirectoryReader reader = DirectoryReader.Open(directory);
    return reader.NumDocs;
}

static void InThreads(int count, Action<int> run)
{
    Thread[] threads = [.. Enumerable.Range(0, count).Select(t => new Thread(() => run(t)))];
    foreach (Thread thread in threads) thread.Start();
    foreach (Thread thread in threads) thread.Join();
}

class Errors : ConcurrentDictionary<string, int>
{
    public int Total => Values.Sum();

    public void Catch(Action run, Action? onError = null)
    {
        try { run(); }
        catch (Exception e)
        {
            while (e.InnerException != null) e = e.InnerException;
            string message = $"{e.GetType().Name}: {e.Message.Split('\n')[0]}", place = e.StackTrace?.Split('\n')[0].Trim() ?? "";
            AddOrUpdate($"{message[..Math.Min(150, message.Length)]} {place}", 1, (_, n) => n + 1);
            onError?.Invoke();
        }
    }
}

class Always : IQueryCachingPolicy
{
    public void OnUse(Query query) { }
    public bool ShouldCache(Query query) => true;
}

class FailingDirectory(Lucene.Store.Directory inner) : FilterDirectory(inner)
{
    public string? Next;

    private void Fail(string operation)
    {
        if (Next != operation) return;
        Next = null;
        throw new IOException("There is not enough space on the disk");
    }

    public override void Sync(ICollection<string> names) { Fail("sync"); base.Sync(names); }
    public override void Rename(string source, string dest) { Fail("rename"); base.Rename(source, dest); }
    public override IndexOutput CreateOutput(string name, IOContext context) { if (name.StartsWith("pending_segments")) Fail("create"); return base.CreateOutput(name, context); }
}
