using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Util;
using static Lucene.Facet.Taxonomy.TaxonomyReader;
using ChildrenIterator = Lucene.Facet.Taxonomy.TaxonomyReader.ChildrenIterator;

namespace Lucene.Facet.Taxonomy.Directories;

public class TestDirectoryTaxonomyReader : FacetTestCase
{
    private static readonly FacetLabel IllegalPath = new FacetLabel("PATH_THAT_CAUSED_IllegalArgumentException");

    public virtual void TestCloseAfterIncRef()
    {
        Directory dir = NewDirectory();
        DirectoryTaxonomyWriter ltw = new DirectoryTaxonomyWriter(dir);
        ltw.AddCategory(new FacetLabel("a"));
        ltw.Dispose();

        DirectoryTaxonomyReader ltr = new DirectoryTaxonomyReader(dir);
        ltr.IncRef();
        ltr.Dispose();

        // should not fail as we incRef() before close
        _ = ltr.Size;
        ltr.DecRef();

        dir.Dispose();
    }

    public virtual void TestCloseTwice()
    {
        Directory dir = NewDirectory();
        DirectoryTaxonomyWriter ltw = new DirectoryTaxonomyWriter(dir);
        ltw.AddCategory(new FacetLabel("a"));
        ltw.Dispose();

        DirectoryTaxonomyReader ltr = new DirectoryTaxonomyReader(dir);
        ltr.Dispose();
        ltr.Dispose(); // no exception should be thrown

        dir.Dispose();
    }

    public virtual void TestOpenIfChangedResult()
    {
        Directory dir = null;
        DirectoryTaxonomyWriter ltw = null;
        DirectoryTaxonomyReader ltr = null;

        try
        {
            dir = NewDirectory();
            ltw = new DirectoryTaxonomyWriter(dir);

            ltw.AddCategory(new FacetLabel("a"));
            ltw.Commit();

            ltr = new DirectoryTaxonomyReader(dir);
            AssertNull("Nothing has changed", TaxonomyReader.OpenIfChanged(ltr));

            ltw.AddCategory(new FacetLabel("b"));
            ltw.Commit();

            DirectoryTaxonomyReader newtr = TaxonomyReader.OpenIfChanged(ltr);
            AssertNotNull("changes were committed", newtr);
            AssertNull("Nothing has changed", TaxonomyReader.OpenIfChanged(newtr));
            newtr.Dispose();
        }
        finally
        {
            IOUtils.Dispose(ltw, ltr, dir);
        }
    }

    public virtual void TestAlreadyClosed()
    {
        Directory dir = NewDirectory();
        DirectoryTaxonomyWriter ltw = new DirectoryTaxonomyWriter(dir);
        ltw.AddCategory(new FacetLabel("a"));
        ltw.Dispose();

        DirectoryTaxonomyReader ltr = new DirectoryTaxonomyReader(dir);
        ltr.Dispose();
        ExpectThrows<ObjectDisposedException>(typeof(ObjectDisposedException), () => _ = ltr.Size);

        dir.Dispose();
    }

    /// <summary>
    /// recreating a taxonomy should work well with a freshly opened taxonomy reader
    /// </summary>
    public virtual void TestFreshReadRecreatedTaxonomy()
    {
        DoTestReadRecreatedTaxonomy(Random(), true);
    }

    public virtual void TestOpenIfChangedReadRecreatedTaxonomy()
    {
        DoTestReadRecreatedTaxonomy(Random(), false);
    }

    private void DoTestReadRecreatedTaxonomy(Random random, bool closeReader)
    {
        Directory dir = null;
        ITaxonomyWriter tw = null;
        TaxonomyReader tr = null;

        // prepare a few categories
        int n = 10;
        FacetLabel[] cp = new FacetLabel[n];
        for (int i = 0; i < n; i++)
        {
            cp[i] = new FacetLabel("a", JavaText.Format(i));
        }

        try
        {
            dir = NewDirectory();

            tw = new DirectoryTaxonomyWriter(dir);
            tw.AddCategory(new FacetLabel("a"));
            tw.Dispose();

            tr = new DirectoryTaxonomyReader(dir);
            int baseNumCategories = tr.Size;

            for (int i = 0; i < n; i++)
            {
                int k = random.NextInt(n);
                tw = new DirectoryTaxonomyWriter(dir, OpenMode.Create);
                for (int j = 0; j <= k; j++)
                {
                    tw.AddCategory(cp[j]);
                }

                tw.Dispose();
                if (closeReader)
                {
                    tr.Dispose();
                    tr = new DirectoryTaxonomyReader(dir);
                }
                else
                {
                    TaxonomyReader newtr = TaxonomyReader.OpenIfChanged(tr);
                    AssertNotNull(newtr);
                    tr.Dispose();
                    tr = newtr;
                }

                AssertEquals("Wrong #categories in taxonomy (i=" + i + ", k=" + k + ")", baseNumCategories + 1 + k, tr.Size);
            }
        }
        finally
        {
            IOUtils.Dispose(tr, tw, dir);
        }
    }

    public virtual void TestOpenIfChangedAndRefCount()
    {
        Directory dir = new ByteBuffersDirectory(); // no need for random directories here

        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(dir);
        taxoWriter.AddCategory(new FacetLabel("a"));
        taxoWriter.Commit();

        TaxonomyReader taxoReader = new DirectoryTaxonomyReader(dir);
        AssertEquals("wrong refCount", 1, taxoReader.RefCount);

        taxoReader.IncRef();
        AssertEquals("wrong refCount", 2, taxoReader.RefCount);

        taxoWriter.AddCategory(new FacetLabel("a", "b"));
        taxoWriter.Commit();
        TaxonomyReader newtr = TaxonomyReader.OpenIfChanged(taxoReader);
        AssertNotNull(newtr);
        taxoReader.Dispose();
        taxoReader = newtr;
        AssertEquals("wrong refCount", 1, taxoReader.RefCount);

        taxoWriter.Dispose();
        taxoReader.Dispose();
        dir.Dispose();
    }

    public virtual void TestOpenIfChangedManySegments()
    {
        // test openIfChanged() when the taxonomy contains many segments
        Directory dir = NewDirectory();

        DirectoryTaxonomyWriter writer = new AnonymousDirectoryTaxonomyWriter(dir);
        TaxonomyReader reader = new DirectoryTaxonomyReader(writer);

        int numRounds = Random().NextInt(10) + 10;
        int numCategories = 1; // one for root
        for (int i = 0; i < numRounds; i++)
        {
            int numCats = Random().NextInt(4) + 1;
            for (int j = 0; j < numCats; j++)
            {
                writer.AddCategory(new FacetLabel(JavaText.Format(i), JavaText.Format(j)));
            }

            numCategories += numCats + 1 /* one for round-parent */ ;
            TaxonomyReader newtr = TaxonomyReader.OpenIfChanged(reader);
            AssertNotNull(newtr);
            reader.Dispose();
            reader = newtr;

            // assert categories
            AssertEquals(numCategories, reader.Size);
            int roundOrdinal = reader.GetOrdinal(new FacetLabel(JavaText.Format(i)));
            ParallelTaxonomyArrays.IntArray parents = reader.ParallelTaxonomyArrays.Parents();
            AssertEquals(0, parents.Get(roundOrdinal)); // round's parent is root
            for (int j = 0; j < numCats; j++)
            {
                int ord = reader.GetOrdinal(new FacetLabel(JavaText.Format(i), JavaText.Format(j)));
                AssertEquals(roundOrdinal, parents.Get(ord)); // round's parent is root
            }
        }

        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousDirectoryTaxonomyWriter(Directory dir) : DirectoryTaxonomyWriter(dir)
    {
        protected override IndexWriterConfig CreateIndexWriterConfig(OpenMode openMode)
        {
            IndexWriterConfig conf = base.CreateIndexWriterConfig(openMode);
            LogMergePolicy lmp = (LogMergePolicy)conf.MergePolicy;
            lmp.MergeFactor = 2;
            return conf;
        }
    }

    public virtual void TestOpenIfChangedMergedSegment()
    {
        // test openIfChanged() when all index segments were merged - used to be
        // a bug in ParentArray, caught by testOpenIfChangedManySegments - only
        // this test is not random
        Directory dir = NewDirectory();

        // hold onto IW to forceMerge
        // note how we don't close it, since DTW will close it.
        IndexWriter iw = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())) { MergePolicy = new LogByteSizeMergePolicy() });
        DirectoryTaxonomyWriter writer = new AnonymousDirectoryTaxonomyWriter1(iw, dir);

        TaxonomyReader reader = new DirectoryTaxonomyReader(writer);
        AssertEquals(1, reader.Size);
        AssertEquals(1, reader.ParallelTaxonomyArrays.Parents().Length());

        // add category and call forceMerge -- this should flush IW and merge segments down to 1
        // in ParentArray.initFromReader, this used to fail assuming there are no parents.
        writer.AddCategory(new FacetLabel("1"));
        iw.ForceMerge(1);

        // now calling openIfChanged should trip on the bug
        TaxonomyReader newtr = TaxonomyReader.OpenIfChanged(reader);
        AssertNotNull(newtr);
        reader.Dispose();
        reader = newtr;
        AssertEquals(2, reader.Size);
        AssertEquals(2, reader.ParallelTaxonomyArrays.Parents().Length());

        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousDirectoryTaxonomyWriter1(IndexWriter iw, Directory dir) : DirectoryTaxonomyWriter(dir)
    {
        protected override IndexWriter OpenIndexWriter(Directory directory, IndexWriterConfig config)
        {
            return iw;
        }
    }

    public virtual void TestOpenIfChangedNoChangesButSegmentMerges()
    {
        // test openIfChanged() when the taxonomy hasn't really changed, but segments
        // were merged. The NRT reader will be reopened, and ParentArray used to assert
        // that the new reader contains more ordinals than were given from the old
        // TaxReader version
        Directory dir = NewDirectory();

        // hold onto IW to forceMerge
        // note how we don't close it, since DTW will close it.
        IndexWriter iw = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())) { MergePolicy = new LogByteSizeMergePolicy() });
        DirectoryTaxonomyWriter writer = new AnonymousDirectoryTaxonomyWriter2(iw, dir);

        // add a category so that the following DTR open will cause a flush and
        // a new segment will be created
        writer.AddCategory(new FacetLabel("a"));

        TaxonomyReader reader = new DirectoryTaxonomyReader(writer);
        AssertEquals(2, reader.Size);
        AssertEquals(2, reader.ParallelTaxonomyArrays.Parents().Length());

        // merge all the segments so that NRT reader thinks there's a change
        iw.ForceMerge(1);

        // now calling openIfChanged should trip on the wrong assert in ParentArray's ctor
        TaxonomyReader newtr = TaxonomyReader.OpenIfChanged(reader);
        AssertNotNull(newtr);
        reader.Dispose();
        reader = newtr;
        AssertEquals(2, reader.Size);
        AssertEquals(2, reader.ParallelTaxonomyArrays.Parents().Length());

        reader.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousDirectoryTaxonomyWriter2(IndexWriter iw, Directory dir) : DirectoryTaxonomyWriter(dir)
    {
        protected override IndexWriter OpenIndexWriter(Directory directory, IndexWriterConfig config)
        {
            return iw;
        }
    }

    public virtual void TestOpenIfChangedReuseAfterRecreate()
    {
        // tests that if the taxonomy is recreated, no data is reused from the previous taxonomy
        Directory dir = NewDirectory();
        DirectoryTaxonomyWriter writer = new DirectoryTaxonomyWriter(dir);
        FacetLabel cp_a = new FacetLabel("a");
        writer.AddCategory(cp_a);
        writer.Dispose();

        DirectoryTaxonomyReader r1 = new DirectoryTaxonomyReader(dir);
        // fill r1's caches
        AssertPathsAndOrdinals(r1, new int[] { 1 }, new FacetLabel[] { cp_a });

        // now recreate, add a different category
        writer = new DirectoryTaxonomyWriter(dir, OpenMode.Create);
        FacetLabel cp_b = new FacetLabel("b");
        writer.AddCategory(cp_b);
        writer.Dispose();

        DirectoryTaxonomyReader r2 = TaxonomyReader.OpenIfChanged(r1);
        AssertNotNull(r2);

        // fill r2's caches
        AssertPathsAndOrdinals(r2, new int[] { 1 }, new FacetLabel[] { cp_b });

        // check that r1 doesn't see cp_b
        AssertGettingOrdinals(r1, new int[] { 1, InvalidOrdinal }, new FacetLabel[] { cp_a, cp_b });
        AssertGettingPaths(r1, new FacetLabel[] { cp_a, IllegalPath }, new int[] { 1, 2 });

        // check that r2 doesn't see cp_a
        AssertGettingOrdinals(r2, new int[] { InvalidOrdinal, 1 }, new FacetLabel[] { cp_a, cp_b });
        AssertGettingPaths(r2, new FacetLabel[] { cp_b, IllegalPath }, new int[] { 1, 2 });

        r2.Dispose();
        r1.Dispose();
        dir.Dispose();
    }

    public virtual void TestOpenIfChangedReuse()
    {
        // test the reuse of data from the old DTR instance
        foreach (bool nrt in new bool[] { false, true })
        {
            Directory dir = NewDirectory();
            DirectoryTaxonomyWriter writer = new DirectoryTaxonomyWriter(dir);

            FacetLabel cp_a = new FacetLabel("a");
            writer.AddCategory(cp_a);
            if (!nrt)
                writer.Commit();

            DirectoryTaxonomyReader r1 = nrt ? new DirectoryTaxonomyReader(writer) : new DirectoryTaxonomyReader(dir);
            // fill r1's caches
            AssertPathsAndOrdinals(r1, new int[] { 1 }, new FacetLabel[] { cp_a });

            FacetLabel cp_b = new FacetLabel("b");
            writer.AddCategory(cp_b);
            if (!nrt)
                writer.Commit();

            DirectoryTaxonomyReader r2 = TaxonomyReader.OpenIfChanged(r1);
            AssertNotNull(r2);

            // add r2's categories to the caches
            AssertPathsAndOrdinals(r2, new int[] { 1, 2 }, new FacetLabel[] { cp_a, cp_b });

            // check that r1 doesn't see cp_b
            AssertGettingOrdinals(r1, new int[] { 1, InvalidOrdinal }, new FacetLabel[] { cp_a, cp_b });
            AssertGettingPaths(r1, new FacetLabel[] { cp_a, IllegalPath }, new int[] { 1, 2 });

            r1.Dispose();
            r2.Dispose();
            writer.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestOpenIfChangedReplaceTaxonomy()
    {
        // test openIfChanged when replaceTaxonomy is called, which is equivalent to recreate
        // only can work with NRT as well
        Directory src = NewDirectory();
        DirectoryTaxonomyWriter w = new DirectoryTaxonomyWriter(src);
        FacetLabel cp_b = new FacetLabel("b");
        w.AddCategory(cp_b);
        w.Dispose();

        foreach (bool nrt in new bool[] { false, true })
        {
            Directory dir = NewDirectory();
            DirectoryTaxonomyWriter writer = new DirectoryTaxonomyWriter(dir);

            FacetLabel cp_a = new FacetLabel("a");
            writer.AddCategory(cp_a);
            if (!nrt)
                writer.Commit();

            DirectoryTaxonomyReader r1 = nrt ? new DirectoryTaxonomyReader(writer) : new DirectoryTaxonomyReader(dir);
            // fill r1's caches
            AssertPathsAndOrdinals(r1, new int[] { 1 }, new FacetLabel[] { cp_a });

            // now replace taxonomy
            writer.ReplaceTaxonomy(src);
            if (!nrt)
                writer.Commit();

            DirectoryTaxonomyReader r2 = TaxonomyReader.OpenIfChanged(r1);
            AssertNotNull(r2);

            // fill r2's caches
            AssertPathsAndOrdinals(r2, new int[] { 1 }, new FacetLabel[] { cp_b });

            // check that r1 doesn't see cp_b
            AssertGettingOrdinals(r1, new int[] { 1, InvalidOrdinal }, new FacetLabel[] { cp_a, cp_b });
            AssertGettingPaths(r1, new FacetLabel[] { cp_a, IllegalPath }, new int[] { 1, 2 });

            // check that r2 doesn't see cp_a
            AssertGettingOrdinals(r2, new int[] { InvalidOrdinal, 1 }, new FacetLabel[] { cp_a, cp_b });
            AssertGettingPaths(r2, new FacetLabel[] { cp_b, IllegalPath }, new int[] { 1, 2 });

            r2.Dispose();
            r1.Dispose();
            writer.Dispose();
            dir.Dispose();
        }

        src.Dispose();
    }

    private void AssertGettingOrdinals(DirectoryTaxonomyReader reader, int[] expectedOrds, FacetLabel[] sourcePaths)
    {
        // To exercise mix of cache hit and cache misses for getOrdinal and getBulkOrdinals this method:
        // 1. Randomly gets a few ords using sequential calls.
        // 2. Call bulk get method.
        // 3. Continue sequential calls for the remaining items.
        AssertEquals(expectedOrds.Length, sourcePaths.Length);
        int bulkOperationsIteration = Random().NextInt(sourcePaths.Length);
        IList<int> indexesShuffled = new List<int>(IntStream.Range(0, sourcePaths.Length).Boxed().ToList());
        Collections.Shuffle(indexesShuffled, Random());

        for (int i = 0; i < bulkOperationsIteration; i++)
        {
            int nextIndex = indexesShuffled[i];
            AssertEquals(expectedOrds[nextIndex], reader.GetOrdinal(sourcePaths[nextIndex]));
        }

        int[] bulkOrdResult = reader.GetBulkOrdinals(sourcePaths);
        AssertArrayEquals(expectedOrds, bulkOrdResult);

        for (int i = bulkOperationsIteration; i < sourcePaths.Length; i++)
        {
            int nextIndex = indexesShuffled[i];
            AssertEquals(expectedOrds[nextIndex], reader.GetOrdinal(sourcePaths[nextIndex]));
        }
    }

    private void AssertGettingPaths(DirectoryTaxonomyReader reader, FacetLabel[] expectedPaths, int[] sourceOrds)
    {
        // To exercise mix of cache hit and cache misses for getPath and getBulkPath this method:
        // 1. Randomly gets a few paths using sequential calls.
        // 2. Call bulk get method.
        // 3. Continue sequential calls for the remaining items.
        // Note: expectedPaths should refer to ILLEGAL_PATH for ords from sourceOrds that are expected
        // to throw IllegalArgumentException
        AssertEquals(expectedPaths.Length, sourceOrds.Length);
        int bulkOperationsIteration = Random().NextInt(sourceOrds.Length);
        IList<int> indexesShuffled = new List<int>(IntStream.Range(0, sourceOrds.Length).Boxed().ToList());
        Collections.Shuffle(indexesShuffled, Random());

        bool illegalPathExceptionIsExpected = Arrays.Stream(expectedPaths).AnyMatch(x => x == IllegalPath);
        for (int i = 0; i < bulkOperationsIteration; i++)
        {
            int nextIndex = indexesShuffled[i];
            if (expectedPaths[nextIndex] == IllegalPath)
            {
                ExpectThrows<ArgumentException>(typeof(ArgumentException), () => reader.GetPath(sourceOrds[nextIndex]));
            }
            else
            {
                AssertEquals(expectedPaths[nextIndex], reader.GetPath(sourceOrds[nextIndex]));
            }
        }

        if (illegalPathExceptionIsExpected)
        {
            ExpectThrows<ArgumentException>(typeof(ArgumentException), () => reader.GetBulkPath(sourceOrds));
        }
        else
        {
            // clone because getBulkPath changes order of param's elements
            int[] sourceOrdsCopy = ((int[])sourceOrds.Clone());
            FacetLabel[] bulkPathsResult = reader.GetBulkPath(sourceOrdsCopy);
            AssertArrayEquals(expectedPaths, bulkPathsResult);
        }

        for (int i = bulkOperationsIteration; i < sourceOrds.Length; i++)
        {
            int nextIndex = indexesShuffled[i];
            if (expectedPaths[nextIndex] == IllegalPath)
            {
                ExpectThrows<ArgumentException>(typeof(ArgumentException), () => reader.GetPath(sourceOrds[nextIndex]));
            }
            else
            {
                AssertEquals(expectedPaths[nextIndex], reader.GetPath(sourceOrds[nextIndex]));
            }
        }
    }

    private void AssertPathsAndOrdinals(DirectoryTaxonomyReader reader, int[] ords, FacetLabel[] paths)
    {
        // use this method to assert "symmetric" ordinals and paths: when source ords and paths match
        // expected ords and paths. This works for valid ords and paths that exist in the index.
        AssertGettingPaths(reader, paths, ords);
        AssertGettingOrdinals(reader, ords, paths);
    }

    public virtual void TestGetChildren()
    {
        Directory dir = NewDirectory();
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(dir);
        int numCategories = AtLeast(10);
        int numA = 0, numB = 0;
        Random random = Random();
        // add the two categories for which we'll also add children (so asserts are simpler)
        taxoWriter.AddCategory(new FacetLabel("a"));
        taxoWriter.AddCategory(new FacetLabel("b"));
        for (int i = 0; i < numCategories; i++)
        {
            if (random.NextBoolean())
            {
                taxoWriter.AddCategory(new FacetLabel("a", JavaText.Format(i)));
                ++numA;
            }
            else
            {
                taxoWriter.AddCategory(new FacetLabel("b", JavaText.Format(i)));
                ++numB;
            }
        }
        // add category with no children
        taxoWriter.AddCategory(new FacetLabel("c"));
        taxoWriter.Dispose();

        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(dir);

        // non existing category
        ChildrenIterator it = taxoReader.GetChildren(taxoReader.GetOrdinal(new FacetLabel("invalid")));
        AssertEquals(InvalidOrdinal, it.Next());

        // a category with no children
        it = taxoReader.GetChildren(taxoReader.GetOrdinal(new FacetLabel("c")));
        AssertEquals(InvalidOrdinal, it.Next());

        // arbitrary negative ordinal
        it = taxoReader.GetChildren(-2);
        AssertEquals(InvalidOrdinal, it.Next());

        // root's children
        HashSet<string> roots = new HashSet<string>(Arrays.AsList("a", "b", "c"));
        it = taxoReader.GetChildren(TaxonomyReader.RootOrdinal);
        while (!roots.IsEmpty())
        {
            FacetLabel root = taxoReader.GetPath(it.Next());
            AssertEquals(1, root.Length);
            AssertTrue(roots.Remove(root.Components[0]));
        }

        AssertEquals(InvalidOrdinal, it.Next());

        for (int i = 0; i < 2; i++)
        {
            FacetLabel cp = i == 0 ? new FacetLabel("a") : new FacetLabel("b");
            int ordinal = taxoReader.GetOrdinal(cp);
            it = taxoReader.GetChildren(ordinal);
            int numChildren = 0;
            int child;
            while ((child = it.Next()) != InvalidOrdinal)
            {
                FacetLabel path = taxoReader.GetPath(child);
                AssertEquals(2, path.Length);
                AssertEquals(path.Components[0], i == 0 ? "a" : "b");
                ++numChildren;
            }

            int expected = i == 0 ? numA : numB;
            AssertEquals("invalid num children", expected, numChildren);
        }

        taxoReader.Dispose();

        dir.Dispose();
    }

    public virtual void TestAccountable()
    {
        Directory dir = NewDirectory();
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(dir);
        int numCategories = AtLeast(10);
        Random random = Random();
        // add the two categories for which we'll also add children (so asserts are simpler)
        taxoWriter.AddCategory(new FacetLabel("a"));
        taxoWriter.AddCategory(new FacetLabel("b"));
        for (int i = 0; i < numCategories; i++)
        {
            if (random.NextBoolean())
            {
                taxoWriter.AddCategory(new FacetLabel("a", JavaText.Format(i)));
            }
            else
            {
                taxoWriter.AddCategory(new FacetLabel("b", JavaText.Format(i)));
            }
        }
        // add category with no children
        taxoWriter.AddCategory(new FacetLabel("c"));
        taxoWriter.Dispose();

        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(dir);
        _ = taxoReader.ParallelTaxonomyArrays; // increases memory usage as a side-effect
        AssertTrue(taxoReader.RamBytesUsed > 0);
        AssertTrue(taxoReader.GetChildResources().Count > 0);
        taxoReader.Dispose();
        dir.Dispose();
    }

    public virtual void TestGetPathAndOrdinalsRandomMultithreading()
    {
        Directory src = NewDirectory();
        DirectoryTaxonomyWriter w = new DirectoryTaxonomyWriter(src);
        int maxNumberOfLabelsToIndex = 1000;
        int maxNumberOfUniqueLabelsToIndex = maxNumberOfLabelsToIndex / 2;
        int cacheSize = maxNumberOfUniqueLabelsToIndex / 2; // to cause some cache evictions
        string[] randomArray = new string[RandomizedTest.RandomIntBetween(1, maxNumberOfLabelsToIndex)];
        // adding a smaller bound on ints ensures that we will have some duplicate ordinals in random
        // test cases
        Arrays.SetAll(randomArray, _ => JavaText.Format(Random().NextInt(maxNumberOfUniqueLabelsToIndex)));

        FacetLabel[] allPaths = new FacetLabel[randomArray.Length];

        for (int i = 0; i < randomArray.Length; i++)
        {
            allPaths[i] = new FacetLabel(randomArray[i]);
            w.AddCategory(allPaths[i]);
            // add random commits to create multiple segments in the index
            if (Random().NextBoolean())
            {
                w.Commit();
            }
        }

        w.Commit();
        w.Dispose();

        DirectoryTaxonomyReader r1 = new DirectoryTaxonomyReader(src);
        r1.SetCacheSize(cacheSize);

        int[] allOrdinals = r1.GetBulkOrdinals(allPaths);

        // Assert getPath and getBulkPath first, then assert getOrdinal and getBulkOrdinals.
        // Create multiple threads to check result correctness and thread contention in the cache.
        foreach (bool assertGettingOrdinals in new bool[] { false, true })
        {
            ThreadWrapper[] addThreads = new ThreadWrapper[RandomNumbers.RandomIntBetween(Random(), 1, 12)];
            for (int z = 0; z < addThreads.Length; z++)
            {
                addThreads[z] = new ThreadWrapper(() =>
                {
                    // each thread iterates for numThreadIterations times
                    int numThreadIterations = Random().NextInt(10);
                    for (int threadIterations = 0; threadIterations < numThreadIterations; threadIterations++)
                    {
                        // length of the FacetLabel array that we are going to check
                        int numOfOrdinalsToCheck = RandomizedTest.RandomIntBetween(1, allOrdinals.Length);
                        int[] ordinals = new int[numOfOrdinalsToCheck];
                        FacetLabel[] path = new FacetLabel[numOfOrdinalsToCheck];

                        for (int i = 0; i < numOfOrdinalsToCheck; i++)
                        {
                            // we deliberately allow it to choose repeat indexes as this will exercise the
                            // cache
                            int ordinalIndex = Random().NextInt(allOrdinals.Length);
                            ordinals[i] = allOrdinals[ordinalIndex];
                            path[i] = allPaths[ordinalIndex];
                        }

                        try
                        {
                            // main check for correctness is done here
                            if (assertGettingOrdinals)
                            {
                                AssertGettingOrdinals(r1, ordinals, path);
                            }
                            else
                            {
                                AssertGettingPaths(r1, path, ordinals);
                            }
                        }
                        catch (IOException e)
                        {
                            // this should ideally never occur, but if it does just rethrow the error to
                            // the
                            // caller
                            throw new Exception(e.Message, e);
                        }
                    }
                });
            }

            foreach (ThreadWrapper t in addThreads)
                t.Start();
            foreach (ThreadWrapper t in addThreads)
                t.Join();
        }

        r1.Dispose();
        src.Dispose();
    }

    public virtual void TestGetBulkOrdinalsAllCached()
    {
        Directory dir = NewDirectory();
        DirectoryTaxonomyWriter taxoWriter = new DirectoryTaxonomyWriter(dir);
        FacetLabel a = new FacetLabel("a");
        FacetLabel b = new FacetLabel("b");
        int[] ords = new int[] { taxoWriter.AddCategory(a), taxoWriter.AddCategory(b) };
        taxoWriter.Dispose();

        DirectoryTaxonomyReader taxoReader = new DirectoryTaxonomyReader(dir);
        taxoReader.GetBulkOrdinals(a, b); // fills the ordinal cache
        // all ordinals are cached now, so the lookup must not touch the index reader at all
        taxoReader.InternalIndexReader.Dispose();
        AssertArrayEquals(ords, taxoReader.GetBulkOrdinals(a, b));

        taxoReader.Dispose();
        dir.Dispose();
    }
}
