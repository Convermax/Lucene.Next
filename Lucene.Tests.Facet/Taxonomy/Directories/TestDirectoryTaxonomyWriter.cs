using System.Collections.Concurrent;
using System.Globalization;
using Lucene.Documents;
using Lucene.Facet.Taxonomy.WriterCache;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
using MemoryOrdinalMap = Lucene.Facet.Taxonomy.Directories.DirectoryTaxonomyWriter.MemoryOrdinalMap;

namespace Lucene.Facet.Taxonomy.Directories;

public class TestDirectoryTaxonomyWriter : FacetTestCase
{
    // A No-Op TaxonomyWriterCache which always discards all given categories, and
    // always returns true in put(), to indicate some cache entries were cleared.
    private static readonly ITaxonomyWriterCache NoOpCache = new AnonymousTaxonomyWriterCache();

    private sealed class AnonymousTaxonomyWriterCache() : ITaxonomyWriterCache
    {
        public void Dispose()
        {
        }

        public int Get(FacetLabel categoryPath)
        {
            return -1;
        }

        public bool Put(FacetLabel categoryPath, int ordinal)
        {
            return true;
        }

        public bool IsFull => true;

        public void Clear()
        {
        }

        public int Count => 0;
    }

    public virtual void TestCommit()
    {
        // Verifies that nothing is committed to the underlying Directory, if
        // commit() wasn't called.
        Directory dir = NewDirectory();
        DirectoryTaxonomyWriter ltw = new DirectoryTaxonomyWriter(dir, OpenMode.CreateOrAppend, NoOpCache);
        AssertFalse(DirectoryReader.IndexExists(dir));
        ltw.Commit(); // first commit, so that an index will be created
        ltw.AddCategory(new FacetLabel("a"));

        IndexReader r = DirectoryReader.Open(dir);
        AssertEquals("No categories should have been committed to the underlying directory", 1, r.NumDocs);
        r.Dispose();
        ltw.Dispose();
        dir.Dispose();
    }

    public virtual void TestCommitUserData()
    {
        // Verifies taxonomy commit data
        Directory dir = NewDirectory();
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(dir, OpenMode.CreateOrAppend, NoOpCache);
        AssertTrue(taxoWriter.Cache == NoOpCache);
        taxoWriter.AddCategory(new FacetLabel("a"));
        taxoWriter.AddCategory(new FacetLabel("b"));
        Dictionary<string, string> userCommitData = new Dictionary<string, string>();
        userCommitData.Put("testing", "1 2 3");
        taxoWriter.SetLiveCommitData(userCommitData.GetEntrySet());
        taxoWriter.Dispose();
        DirectoryReader r = DirectoryReader.Open(dir);
        AssertEquals("2 categories plus root should have been committed to the underlying directory", 3, r.NumDocs);
        IDictionary<string, string> readUserCommitData = r.IndexCommit.UserData;
        AssertTrue("wrong value extracted from commit data", "1 2 3".Equals(readUserCommitData.TryGetValue("testing", out string v) ? v : null));
        AssertNotNull(DirectoryTaxonomyWriter.IndexEpoch + " not found in commitData", readUserCommitData.TryGetValue(DirectoryTaxonomyWriter.IndexEpoch, out string e1) ? e1 : null);
        r.Dispose();

        // open DirTaxoWriter again and commit, INDEX_EPOCH should still exist
        // in the commit data, otherwise DirTaxoReader.refresh() might not detect
        // that the taxonomy index has been recreated.
        taxoWriter = new DirectoryTaxonomyWriter(dir, OpenMode.CreateOrAppend, NoOpCache);
        taxoWriter.AddCategory(new FacetLabel("c")); // add a category so that commit will happen
        taxoWriter.SetLiveCommitData(new AnonymousHashMap().GetEntrySet());
        taxoWriter.Commit();

        // verify taxoWriter.getCommitData()
        Dictionary<string, string> data = new Dictionary<string, string>();
        IEnumerable<KeyValuePair<string, string>> iter = taxoWriter.LiveCommitData;
        if (iter != null)
        {
            foreach (KeyValuePair<string, string> ent in iter)
            {
                data.Put(ent.Key, ent.Value);
            }
        }

        AssertNotNull(DirectoryTaxonomyWriter.IndexEpoch + " not found in taoxWriter.commitData", data.GetValueOrDefault(DirectoryTaxonomyWriter.IndexEpoch));
        taxoWriter.Dispose();

        r = DirectoryReader.Open(dir);
        readUserCommitData = r.IndexCommit.UserData;
        AssertNotNull(DirectoryTaxonomyWriter.IndexEpoch + " not found in commitData", readUserCommitData.TryGetValue(DirectoryTaxonomyWriter.IndexEpoch, out string e2) ? e2 : null);
        r.Dispose();

        dir.Dispose();
    }

    private sealed class AnonymousHashMap : Dictionary<string, string>
    {
        public AnonymousHashMap()
        {
            this["just"] = "data";
        }
    }

    public virtual void TestRollback()
    {
        // Verifies that if rollback is called, DTW is closed.
        Directory dir = NewDirectory();
        DirectoryTaxonomyWriter dtw = new DirectoryTaxonomyWriter(dir);
        AssertTrue(dtw.Cache is LruTaxonomyWriterCache);
        dtw.AddCategory(new FacetLabel("a"));
        dtw.Rollback();
        // should not have succeeded to add a category following rollback.
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () =>
        {
            dtw.AddCategory(new FacetLabel("a"));
        });

        dir.Dispose();
    }

    public virtual void TestRecreateRollback()
    {
        // Tests rollback with OpenMode.CREATE
        Directory dir = NewDirectory();
        new DirectoryTaxonomyWriter(dir).Dispose();
        AssertEquals(1, GetEpoch(dir));
        new DirectoryTaxonomyWriter(dir, OpenMode.Create).Rollback();
        AssertEquals(1, GetEpoch(dir));

        dir.Dispose();
    }

    public virtual void TestEnsureOpen()
    {
        // verifies that an exception is thrown if DTW was closed
        Directory dir = NewDirectory();
        DirectoryTaxonomyWriter dtw = new DirectoryTaxonomyWriter(dir);
        dtw.Dispose();
        // should not succeed to add a category following close.
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () =>
        {
            dtw.AddCategory(new FacetLabel("a"));
        });

        dir.Dispose();
    }

    private void TouchTaxo(DirectoryTaxonomyWriter taxoWriter, FacetLabel cp)
    {
        taxoWriter.AddCategory(cp);
        taxoWriter.SetLiveCommitData(new AnonymousHashMap1().GetEntrySet());
        taxoWriter.Commit();
    }

    private sealed class AnonymousHashMap1 : Dictionary<string, string>
    {
        public AnonymousHashMap1()
        {
            this["just"] = "data";
        }
    }

    public virtual void TestRecreateAndRefresh()
    {
        // DirTaxoWriter lost the INDEX_EPOCH property if it was opened in
        // CREATE_OR_APPEND (or commit(userData) called twice), which could lead to
        // DirTaxoReader succeeding to refresh().
        using (Directory dir = NewDirectory())
        {
            DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(dir, OpenMode.CreateOrAppend, NoOpCache);
            TouchTaxo(taxoWriter, new FacetLabel("a"));

            TaxonomyReader taxoReader = new DirectoryTaxonomyReader(dir);

            TouchTaxo(taxoWriter, new FacetLabel("b"));

            TaxonomyReader newtr = TaxonomyReader.OpenIfChanged(taxoReader);
            taxoReader.Dispose();
            taxoReader = newtr;
            AssertEquals(1, int.Parse(taxoReader.CommitUserData[DirectoryTaxonomyWriter.IndexEpoch], CultureInfo.InvariantCulture));

            // now recreate the taxonomy, and check that the epoch is preserved after opening DirTW again.
            taxoWriter.Dispose();

            taxoWriter = new DirectoryTaxonomyWriter(dir, OpenMode.Create, NoOpCache);
            TouchTaxo(taxoWriter, new FacetLabel("c"));
            taxoWriter.Dispose();

            taxoWriter = new DirectoryTaxonomyWriter(dir, OpenMode.CreateOrAppend, NoOpCache);
            TouchTaxo(taxoWriter, new FacetLabel("d"));
            taxoWriter.Dispose();

            newtr = TaxonomyReader.OpenIfChanged(taxoReader);
            taxoReader.Dispose();
            taxoReader = newtr;
            AssertEquals(2, int.Parse(taxoReader.CommitUserData[DirectoryTaxonomyWriter.IndexEpoch], CultureInfo.InvariantCulture));
            taxoReader.Dispose();
        }
    }

    public virtual void TestBackwardsCompatibility()
    {
        // tests that if the taxonomy index doesn't have the INDEX_EPOCH
        // property (supports pre-3.6 indexes), all still works.
        Directory dir = NewDirectory();

        // create an empty index first, so that DirTaxoWriter initializes indexEpoch to 1.
        new IndexWriter(dir, new IndexWriterConfig(null)).Dispose();

        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(dir, OpenMode.CreateOrAppend, NoOpCache);
        taxoWriter.Dispose();

        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(dir);
        AssertEquals(1, int.Parse(taxoReader.CommitUserData[DirectoryTaxonomyWriter.IndexEpoch], CultureInfo.InvariantCulture));
        AssertNull(TaxonomyReader.OpenIfChanged(taxoReader));
        taxoReader.Dispose();

        dir.Dispose();
    }

    public virtual void TestConcurrency()
    {
        int ncats = TestNightly ? AtLeast(100000) : AtLeast(1000); // at night, add many categories
        int range = ncats * 3; // affects the categories selection
        AtomicInt32 numCats = new AtomicInt32(ncats);
        Directory dir = NewDirectory();
        ConcurrentDictionary<string, string> values = new ConcurrentDictionary<string, string>();
        double d = Random().NextDouble();
        ITaxonomyWriterCache cache;
        if (d < 0.7)
        {
            // same as LruTaxonomyWriterCache but with the default cache size
            cache = DirectoryTaxonomyWriter.DefaultTaxonomyWriterCache();
        }
        else if (TestNightly && d > 0.98)
        {
            // this is the slowest, but tests the writer concurrency when no caching is done.
            // only pick it during NIGHTLY tests, and even then, with very low chances.
            cache = NoOpCache;
        }
        else
        {
            // this is slower than UTF8, but less memory consuming, and exercises finding categories on
            // disk too.
            cache = new LruTaxonomyWriterCache(ncats / 10);
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: use cache=" + cache);
        }

        DirectoryTaxonomyWriter tw = new DirectoryTaxonomyWriter(dir, OpenMode.Create, cache);
        ThreadWrapper[] addThreads = new ThreadWrapper[RandomNumbers.RandomIntBetween(Random(), 1, 12)];
        for (int z = 0; z < addThreads.Length; z++)
        {
            addThreads[z] = new ThreadWrapper(() =>
            {
                Random random = Random();
                while (numCats.DecrementAndGet() > 0)
                {
                    try
                    {
                        int value = random.NextInt(range);
                        FacetLabel cp = new FacetLabel(JavaText.Format(value / 1000), JavaText.Format(value / 10000), JavaText.Format(value / 100000), JavaText.Format(value));
                        int ord = tw.AddCategory(cp);
                        AssertTrue("invalid parent for ordinal " + ord + ", category " + cp, tw.GetParent(ord) != -1);
                        string l1 = FacetsConfig.PathToString(cp.Components, 1);
                        string l2 = FacetsConfig.PathToString(cp.Components, 2);
                        string l3 = FacetsConfig.PathToString(cp.Components, 3);
                        string l4 = FacetsConfig.PathToString(cp.Components, 4);
                        values.Put(l1, l1);
                        values.Put(l2, l2);
                        values.Put(l3, l3);
                        values.Put(l4, l4);
                    }
                    catch (IOException e)
                    {
                        throw new Exception(e.Message, e);
                    }
                }
            });
        }

        foreach (ThreadWrapper t in addThreads)
            t.Start();
        foreach (ThreadWrapper t in addThreads)
            t.Join();
        tw.Dispose();

        DirectoryTaxonomyReader dtr = new DirectoryTaxonomyReader(dir);
        // +1 for root category
        if (values.Count + 1 != dtr.Size)
        {
            foreach (string value in values.KeySet())
            {
                FacetLabel label = new FacetLabel(FacetsConfig.StringToPath(value));
                if (dtr.GetOrdinal(label) == -1)
                {
                    JavaSystem.Out.Println("FAIL: path=" + label + " not recognized");
                }
            }

            Fail("mismatch number of categories");
        }

        ParallelTaxonomyArrays.IntArray parents = dtr.ParallelTaxonomyArrays.Parents();
        foreach (string cat in values.KeySet())
        {
            FacetLabel cp = new FacetLabel(FacetsConfig.StringToPath(cat));
            AssertTrue("category not found " + cp, dtr.GetOrdinal(cp) > 0);
            int level = cp.Length;
            int parentOrd = 0; // for root, parent is always virtual ROOT (ord=0)
            FacetLabel path = new FacetLabel();
            for (int i = 0; i < level; i++)
            {
                path = cp.Subpath(i + 1);
                int ord = dtr.GetOrdinal(path);
                AssertEquals("invalid parent for cp=" + path, parentOrd, parents.Get(ord));
                parentOrd = ord; // next level should have this parent
            }
        }

        IOUtils.Dispose(dtr, dir);
    }

    private long GetEpoch(Directory taxoDir)
    {
        SegmentInfos infos = SegmentInfos.ReadLatestCommit(taxoDir);
        return long.Parse(infos.UserData[DirectoryTaxonomyWriter.IndexEpoch], CultureInfo.InvariantCulture);
    }

    public virtual void TestReplaceTaxonomy()
    {
        Directory input = NewDirectory();
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(input);
        int ordA = taxoWriter.AddCategory(new FacetLabel("a"));
        taxoWriter.Dispose();

        Directory dir = NewDirectory();
        taxoWriter = new DirectoryTaxonomyWriter(dir);
        int ordB = taxoWriter.AddCategory(new FacetLabel("b"));
        taxoWriter.AddCategory(new FacetLabel("c"));
        taxoWriter.Commit();

        long origEpoch = GetEpoch(dir);

        // replace the taxonomy with the input one
        taxoWriter.ReplaceTaxonomy(input);

        // LUCENE-4633: make sure that category "a" is not added again in any case
        taxoWriter.AddTaxonomy(input, new MemoryOrdinalMap());
        AssertEquals("no categories should have been added", 2, taxoWriter.Size); // root + 'a'
        AssertEquals("category 'a' received new ordinal?", ordA, taxoWriter.AddCategory(new FacetLabel("a")));

        // add the same category again -- it should not receive the same ordinal !
        int newOrdB = taxoWriter.AddCategory(new FacetLabel("b"));
        AssertNotSame("new ordinal cannot be the original ordinal", ordB, newOrdB);
        AssertEquals("ordinal should have been 2 since only one category was added by replaceTaxonomy", 2, newOrdB);

        taxoWriter.Dispose();

        long newEpoch = GetEpoch(dir);
        AssertTrue("index epoch should have been updated after replaceTaxonomy", origEpoch < newEpoch);

        dir.Dispose();
        input.Dispose();
    }

    public virtual void TestReaderFreshness()
    {
        // ensures that the internal index reader is always kept fresh. Previously,
        // this simple scenario failed, if the cache just evicted the category that
        // is being added.
        Directory dir = NewDirectory();
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(dir, OpenMode.Create, NoOpCache);
        int o1 = taxoWriter.AddCategory(new FacetLabel("a"));
        int o2 = taxoWriter.AddCategory(new FacetLabel("a"));
        AssertTrue("ordinal for same category that is added twice should be the same !", o1 == o2);
        taxoWriter.Dispose();
        dir.Dispose();
    }

    public virtual void TestCommitNoEmptyCommits()
    {
        // LUCENE-4972: DTW used to create empty commits even if no changes were made
        Directory dir = NewDirectory();
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(dir);
        taxoWriter.AddCategory(new FacetLabel("a"));
        taxoWriter.Commit();

        long gen1 = SegmentInfos.GetLastCommitGeneration(dir);
        taxoWriter.Commit();
        long gen2 = SegmentInfos.GetLastCommitGeneration(dir);
        AssertEquals("empty commit should not have changed the index", gen1, gen2);

        taxoWriter.Dispose();
        dir.Dispose();
    }

    public virtual void TestCloseNoEmptyCommits()
    {
        // LUCENE-4972: DTW used to create empty commits even if no changes were made
        Directory dir = NewDirectory();
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(dir);
        taxoWriter.AddCategory(new FacetLabel("a"));
        taxoWriter.Commit();

        long gen1 = SegmentInfos.GetLastCommitGeneration(dir);
        taxoWriter.Dispose();
        long gen2 = SegmentInfos.GetLastCommitGeneration(dir);
        AssertEquals("empty commit should not have changed the index", gen1, gen2);

        taxoWriter.Dispose();
        dir.Dispose();
    }

    public virtual void TestPrepareCommitNoEmptyCommits()
    {
        // LUCENE-4972: DTW used to create empty commits even if no changes were made
        Directory dir = NewDirectory();
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(dir);
        taxoWriter.AddCategory(new FacetLabel("a"));
        taxoWriter.PrepareCommit();
        taxoWriter.Commit();

        long gen1 = SegmentInfos.GetLastCommitGeneration(dir);
        taxoWriter.PrepareCommit();
        taxoWriter.Commit();
        long gen2 = SegmentInfos.GetLastCommitGeneration(dir);
        AssertEquals("empty commit should not have changed the index", gen1, gen2);

        taxoWriter.Dispose();
        dir.Dispose();
    }

    // TODO: this test can hit pathological cases: it adds only a few docs, what is going on?
    [Nightly]
    public virtual void TestHugeLabel()
    {
        Directory indexDir = NewDirectory(), taxoDir = NewDirectory();
        IndexWriter indexWriter = new IndexWriter(indexDir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create);
        FacetsConfig config = new FacetsConfig();

        // Add one huge label:
        string bigs = null;
        int ordinal = -1;

        int len = FacetLabel.MaxCategoryPathLength - 4; // for the dimension and separator
        bigs = TestUtil.RandomSimpleString(Random(), len, len);
        FacetField ff = new FacetField("dim", bigs);
        FacetLabel cp = new FacetLabel("dim", bigs);
        ordinal = taxoWriter.AddCategory(cp);
        Document doc = new Document();
        doc.Add(ff);
        indexWriter.AddDocument(config.Build(taxoWriter, doc));

        // Add tiny ones to cause a re-hash
        for (int i = 0; i < 3; i++)
        {
            string s = TestUtil.RandomSimpleString(Random(), 1, 10);
            taxoWriter.AddCategory(new FacetLabel("dim", s));
            doc = new Document();
            doc.Add(new FacetField("dim", s));
            indexWriter.AddDocument(config.Build(taxoWriter, doc));
        }

        // when too large components were allowed to be added, this resulted in a new added category
        AssertEquals(ordinal, taxoWriter.AddCategory(cp));

        indexWriter.Dispose();
        IOUtils.Dispose(taxoWriter);

        DirectoryReader indexReader = DirectoryReader.Open(indexDir);
        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(taxoDir);
        IndexSearcher searcher = new IndexSearcher(indexReader);
        DrillDownQuery ddq = new DrillDownQuery(new FacetsConfig());
        ddq.Add("dim", bigs);
        AssertEquals(1, searcher.Search(ddq, 10).TotalHits.Value);

        IOUtils.Dispose(indexReader, taxoReader, indexDir, taxoDir);
    }

    public virtual void TestReplaceTaxoWithLargeTaxonomy()
    {
        Directory srcTaxoDir = NewDirectory(), targetTaxoDir = NewDirectory();

        // build source, large, taxonomy
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(srcTaxoDir);
        int ord = taxoWriter.AddCategory(new FacetLabel("A", "1", "1", "1", "1", "1", "1"));
        taxoWriter.Dispose();

        taxoWriter = new DirectoryTaxonomyWriter(targetTaxoDir);
        int ordinal = taxoWriter.AddCategory(new FacetLabel("B", "1"));
        AssertEquals(1, taxoWriter.GetParent(ordinal)); // call getParent to initialize taxoArrays
        taxoWriter.Commit();

        taxoWriter.ReplaceTaxonomy(srcTaxoDir);
        AssertEquals(ord - 1, taxoWriter.GetParent(ord));
        taxoWriter.Dispose();

        srcTaxoDir.Dispose();
        targetTaxoDir.Dispose();
    }
}
