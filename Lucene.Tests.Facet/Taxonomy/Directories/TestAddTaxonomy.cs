using Lucene.Tests.Util;
using Lucene.Util;
using DiskOrdinalMap = Lucene.Facet.Taxonomy.Directories.DirectoryTaxonomyWriter.DiskOrdinalMap;
using MemoryOrdinalMap = Lucene.Facet.Taxonomy.Directories.DirectoryTaxonomyWriter.MemoryOrdinalMap;
using OrdinalMap = Lucene.Facet.Taxonomy.Directories.DirectoryTaxonomyWriter.IOrdinalMap;

namespace Lucene.Facet.Taxonomy.Directories;

[LuceneTestCase.SuppressCodecs("SimpleText")]
public class TestAddTaxonomy : FacetTestCase
{
    private void Dotest(int ncats, int range)
    {
        AtomicInt32 numCats = new AtomicInt32(ncats);
        Directory[] dirs = new Directory[2];
        for (int i = 0; i < dirs.Length; i++)
        {
            dirs[i] = NewDirectory();
            DirectoryTaxonomyWriter twLocal = new DirectoryTaxonomyWriter(dirs[i]);
            ThreadWrapper[] addThreads = new ThreadWrapper[4];
            for (int j = 0; j < addThreads.Length; j++)
            {
                addThreads[j] = new ThreadWrapper(() =>
                {
                    Random random = Random();
                    while (numCats.DecrementAndGet() > 0)
                    {
                        string cat = JavaText.Format(random.NextInt(range));
                        try
                        {
                            twLocal.AddCategory(new FacetLabel("a", cat));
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
            twLocal.Dispose();
        }

        DirectoryTaxonomyWriter tw = new DirectoryTaxonomyWriter(dirs[0]);
        OrdinalMap map = RandomOrdinalMap();
        tw.AddTaxonomy(dirs[1], map);
        tw.Dispose();

        Validate(dirs[0], dirs[1], map);

        IOUtils.Dispose(dirs);
    }

    private OrdinalMap RandomOrdinalMap()
    {
        if (Random().NextBoolean())
        {
            return new DiskOrdinalMap(CreateTempFile("taxoMap", ""));
        }
        else
        {
            return new MemoryOrdinalMap();
        }
    }

    private void Validate(Directory dest, Directory src, OrdinalMap ordMap)
    {
        using (DirectoryTaxonomyReader destTR = new DirectoryTaxonomyReader(dest))
        {
            int destSize = destTR.Size;
            using (DirectoryTaxonomyReader srcTR = new DirectoryTaxonomyReader(src))
            {
                int[] map = ordMap.Map;

                // validate taxo sizes
                int srcSize = srcTR.Size;
                AssertTrue("destination taxonomy expected to be larger than source; dest=" + destSize + " src=" + srcSize, destSize >= srcSize);

                // validate that all source categories exist in destination, and their
                // ordinals are as expected.
                for (int j = 1; j < srcSize; j++)
                {
                    FacetLabel cp = srcTR.GetPath(j);
                    int destOrdinal = destTR.GetOrdinal(cp);
                    AssertTrue(cp + " not found in destination", destOrdinal > 0);
                    AssertEquals(destOrdinal, map[j]);
                }
            }
        }
    }

    public virtual void TestAddEmpty()
    {
        Directory dest = NewDirectory();
        DirectoryTaxonomyWriter destTW = new DirectoryTaxonomyWriter(dest);
        destTW.AddCategory(new FacetLabel("Author", "Rob Pike"));
        destTW.AddCategory(new FacetLabel("Aardvarks", "Bob"));
        destTW.Commit();

        Directory src = NewDirectory();
        new DirectoryTaxonomyWriter(src).Dispose(); // create an empty taxonomy

        OrdinalMap map = RandomOrdinalMap();
        destTW.AddTaxonomy(src, map);
        destTW.Dispose();

        Validate(dest, src, map);

        IOUtils.Dispose(dest, src);
    }

    public virtual void TestAddToEmpty()
    {
        Directory dest = NewDirectory();

        Directory src = NewDirectory();
        DirectoryTaxonomyWriter srcTW = new DirectoryTaxonomyWriter(src);
        srcTW.AddCategory(new FacetLabel("Author", "Rob Pike"));
        srcTW.AddCategory(new FacetLabel("Aardvarks", "Bob"));
        srcTW.Dispose();

        DirectoryTaxonomyWriter destTW = new DirectoryTaxonomyWriter(dest);
        OrdinalMap map = RandomOrdinalMap();
        destTW.AddTaxonomy(src, map);
        destTW.Dispose();

        Validate(dest, src, map);

        IOUtils.Dispose(dest, src);
    }

    // A more comprehensive and big random test.
    // TODO: TOO BIG
    [Nightly]
    public virtual void TestBig()
    {
        Dotest(200, 10000);
        Dotest(1000, 20000);
        Dotest(400000, 1000000);
    }

    // a reasonable random test
    public virtual void TestMedium()
    {
        Random random = Random();
        int numTests = AtLeast(3);
        for (int i = 0; i < numTests; i++)
        {
            Dotest(TestUtil.NextInt(random, 2, 100), TestUtil.NextInt(random, 100, 1000));
        }
    }

    public virtual void TestSimple()
    {
        Directory dest = NewDirectory();
        DirectoryTaxonomyWriter tw1 = new DirectoryTaxonomyWriter(dest);
        tw1.AddCategory(new FacetLabel("Author", "Mark Twain"));
        tw1.AddCategory(new FacetLabel("Animals", "Dog"));
        tw1.AddCategory(new FacetLabel("Author", "Rob Pike"));

        Directory src = NewDirectory();
        DirectoryTaxonomyWriter tw2 = new DirectoryTaxonomyWriter(src);
        tw2.AddCategory(new FacetLabel("Author", "Rob Pike"));
        tw2.AddCategory(new FacetLabel("Aardvarks", "Bob"));
        tw2.Dispose();

        OrdinalMap map = RandomOrdinalMap();

        tw1.AddTaxonomy(src, map);
        tw1.Dispose();

        Validate(dest, src, map);

        IOUtils.Dispose(dest, src);
    }

    public virtual void TestConcurrency()
    {
        // tests that addTaxonomy and addCategory work in parallel
        int numCategories = AtLeast(10000);

        // build an input taxonomy index
        Directory src = NewDirectory();
        DirectoryTaxonomyWriter tw = new DirectoryTaxonomyWriter(src);
        for (int i = 0; i < numCategories; i++)
        {
            tw.AddCategory(new FacetLabel("a", JavaText.Format(i)));
        }

        tw.Dispose();

        // now add the taxonomy to an empty taxonomy, while adding the categories
        // again, in parallel -- in the end, no duplicate categories should exist.
        Directory dest = NewDirectory();
        DirectoryTaxonomyWriter destTW = new DirectoryTaxonomyWriter(dest);
        ThreadWrapper t = new ThreadWrapper(() =>
        {
            for (int i = 0; i < numCategories; i++)
            {
                try
                {
                    destTW.AddCategory(new FacetLabel("a", JavaText.Format(i)));
                }
                catch (IOException e)
                {
                    // shouldn't happen - if it does, let the test fail on uncaught exception.
                    throw new Exception(e.Message, e);
                }
            }
        });
        t.Start();

        OrdinalMap map = new MemoryOrdinalMap();
        destTW.AddTaxonomy(src, map);
        t.Join();
        destTW.Dispose();

        // now validate
        DirectoryTaxonomyReader dtr = new DirectoryTaxonomyReader(dest);
        // +2 to account for the root category + "a"
        AssertEquals(numCategories + 2, dtr.Size);
        HashSet<FacetLabel> categories = new HashSet<FacetLabel>();
        for (int i = 1; i < dtr.Size; i++)
        {
            FacetLabel cat = dtr.GetPath(i);
            AssertTrue("category " + cat + " already existed", categories.Add(cat));
        }

        dtr.Dispose();

        IOUtils.Dispose(src, dest);
    }
}
