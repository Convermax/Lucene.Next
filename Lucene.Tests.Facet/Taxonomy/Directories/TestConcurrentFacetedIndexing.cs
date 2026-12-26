using System.Collections.Concurrent;
using Lucene.Documents;
using Lucene.Facet.Taxonomy.WriterCache;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Facet.Taxonomy.Directories;

/// <summary>
/// Tests concurrent indexing with facets.
/// </summary>
public class TestConcurrentFacetedIndexing : FacetTestCase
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

    internal static FacetField NewCategory()
    {
        Random r = Random();
        string l1 = "l1." + r.NextInt(10); // l1.0-l1.9 (10 categories)
        string l2 = "l2." + r.NextInt(30); // l2.0-l2.29 (30 categories)
        string l3 = "l3." + r.NextInt(100); // l3.0-l3.99 (100 categories)
        return new FacetField(l1, l2, l3);
    }

    internal static ITaxonomyWriterCache NewTaxoWriterCache(int ndocs)
    {
        double d = Random().NextDouble();
        if (d < 0.7)
        {
            // same as LruTaxonomyWriterCache but with the default cache size
            return DirectoryTaxonomyWriter.DefaultTaxonomyWriterCache();
        }
        else if (TestNightly && d > 0.98)
        {
            // this is the slowest, but tests the writer concurrency when no caching is done.
            // only pick it during NIGHTLY tests, and even then, with very low chances.
            return NoOpCache;
        }
        else
        {
            // this is slower than UTF8, but less memory consuming, and exercises finding categories on
            // disk too.
            return new LruTaxonomyWriterCache(ndocs / 10);
        }
    }

    public virtual void TestConcurrency()
    {
        AtomicInt32 numDocs = new AtomicInt32(AtLeast(1000));
        Directory indexDir = NewDirectory();
        Directory taxoDir = NewDirectory();
        ConcurrentDictionary<string, string> values = new ConcurrentDictionary<string, string>();
        IndexWriter iw = new IndexWriter(indexDir, NewIndexWriterConfig());
        DirectoryTaxonomyWriter tw = new DirectoryTaxonomyWriter(taxoDir, OpenMode.Create, NewTaxoWriterCache(numDocs.Get()));
        ThreadWrapper[] indexThreads = new ThreadWrapper[AtLeast(2)];
        FacetsConfig config = new FacetsConfig();
        for (int i = 0; i < 10; i++)
        {
            config.SetHierarchical("l1." + i, true);
            config.SetMultiValued("l1." + i, true);
        }

        for (int i = 0; i < indexThreads.Length; i++)
        {
            indexThreads[i] = new ThreadWrapper(() =>
            {
                Random random = Random();
                while (numDocs.DecrementAndGet() > 0)
                {
                    try
                    {
                        Document doc = new Document();
                        int numCats = random.NextInt(3) + 1; // 1-3
                        while (numCats-- > 0)
                        {
                            FacetField ff = NewCategory();
                            doc.Add(ff);

                            FacetLabel label = new FacetLabel(ff.Dim, ff.Path);
                            // add all prefixes to values
                            int level = label.Length;
                            while (level > 0)
                            {
                                string s = FacetsConfig.PathToString(label.Components, level);
                                values.Put(s, s);
                                --level;
                            }
                        }

                        iw.AddDocument(config.Build(tw, doc));
                    }
                    catch (IOException e)
                    {
                        throw new Exception(e.Message, e);
                    }
                }
            });
        }

        foreach (ThreadWrapper t in indexThreads)
            t.Start();
        foreach (ThreadWrapper t in indexThreads)
            t.Join();

        DirectoryTaxonomyReader tr = new DirectoryTaxonomyReader(tw);
        // +1 for root category
        if (values.Count + 1 != tr.Size)
        {
            foreach (string value in values.KeySet())
            {
                FacetLabel label = new FacetLabel(FacetsConfig.StringToPath(value));
                if (tr.GetOrdinal(label) == -1)
                {
                    JavaSystem.Out.Println("FAIL: path=" + label + " not recognized");
                }
            }

            Fail("mismatch number of categories");
        }

        ParallelTaxonomyArrays.IntArray parents = tr.ParallelTaxonomyArrays.Parents();
        foreach (string cat in values.KeySet())
        {
            FacetLabel cp = new FacetLabel(FacetsConfig.StringToPath(cat));
            AssertTrue("category not found " + cp, tr.GetOrdinal(cp) > 0);
            int level = cp.Length;
            int parentOrd = 0; // for root, parent is always virtual ROOT (ord=0)
            FacetLabel path = null;
            for (int i = 0; i < level; i++)
            {
                path = cp.Subpath(i + 1);
                int ord = tr.GetOrdinal(path);
                AssertEquals("invalid parent for cp=" + path, parentOrd, parents.Get(ord));
                parentOrd = ord; // next level should have this parent
            }
        }

        iw.Dispose();
        IOUtils.Dispose(tw, tr, taxoDir, indexDir);
    }
}
