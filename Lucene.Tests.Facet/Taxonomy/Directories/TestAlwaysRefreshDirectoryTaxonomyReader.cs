using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Tests.MockFile.ExtrasFS;

namespace Lucene.Facet.Taxonomy.Directories;

// Nefarious FS will delay/stop deletion of index files and this test specifically does that
[LuceneTestCase.SuppressFileSystems("WindowsFS", "VirusCheckingFS")]
public class TestAlwaysRefreshDirectoryTaxonomyReader : FacetTestCase
{
    /// <summary>
    /// <para>
    /// Tests the behavior of the <see cref="AlwaysRefreshDirectoryTaxonomyReader"/> by testing if the
    /// associated <see cref="SearcherTaxonomyManager"/> can successfully refresh and serve queries if the
    /// underlying taxonomy index is changed to an older checkpoint. Ideally, each checkpoint should be
    /// self-sufficient and should allow serving search queries when <see cref="SearcherTaxonomyManager.MaybeRefresh()"/> is called.
    /// </para>
    /// <para>
    /// It does not check whether the private taxoArrays were actually recreated or no. We are
    /// (correctly) hiding away that complexity away from the user.
    /// </para>
    /// </summary>
    private void DoTestAlwaysRefreshDirectoryTaxonomyReader(Func<Directory, DirectoryTaxonomyReader> dtrProducer, Type exceptionType)
    {
        FileSystemInfo taxoPath1 = CreateTempDir();
        Directory dir1 = NewFSDirectory(taxoPath1);
        DirectoryTaxonomyWriter tw1 = new DirectoryTaxonomyWriter(dir1, OpenMode.Create);
        tw1.AddCategory(new FacetLabel("a"));
        tw1.Commit(); // commit1
        FileSystemInfo taxoPath2 = CreateTempDir();
        Directory commit1 = NewFSDirectory(taxoPath2);
        // copy all index files from dir1
        foreach (string file in dir1.ListAll())
        {
            if (IsExtra(file) == false)
            {
                // the test framework creates these devious extra files just to chaos test the edge cases
                commit1.CopyFrom(dir1, file, file, IOContext.Default);
            }
        }

        tw1.AddCategory(new FacetLabel("b"));
        tw1.Commit(); // commit2
        tw1.Dispose();
        DirectoryReader dr1 = DirectoryReader.Open(dir1);
        DirectoryTaxonomyReader dtr1 = dtrProducer(dir1);
        SearcherTaxonomyManager mgr = new SearcherTaxonomyManager(dr1, dtr1, null);
        FacetsConfig config = new FacetsConfig();
        SearcherTaxonomyManager.SearcherAndTaxonomy pair = mgr.Acquire();
        FacetsCollector sfc = new FacetsCollector();
        /*
        * the call flow here initializes {@link DirectoryTaxonomyReader#taxoArrays}. These reused
        * `taxoArrays` form the basis of the inconsistency *
        */
        GetTaxonomyFacetCounts(pair.TaxonomyReader, config, sfc);

        // now try to go back to checkpoint 1 and refresh the SearcherTaxonomyManager

        // delete all files from commit2
        foreach (string file in dir1.ListAll())
        {
            dir1.DeleteFile(file);
        }

        while (dir1.GetPendingDeletions().IsEmpty() == false)
        {
            // make the test more robust to the OS taking more time to actually delete files
            Thread.Sleep(5);
        }

        // copy all index files from commit1
        foreach (string file in commit1.ListAll())
        {
            if (IsExtra(file) == false)
            {
                dir1.CopyFrom(commit1, file, file, IOContext.Default);
            }
        }

        if (exceptionType != null)
        {
            ExpectThrows(exceptionType, () => mgr.MaybeRefresh());
        }
        else
        {
            mgr.MaybeRefresh();
            pair = mgr.Acquire();
            AssertEquals(new FacetLabel("a"), pair.TaxonomyReader.GetPath(1));
            AssertEquals(-1, pair.TaxonomyReader.GetOrdinal(new FacetLabel("b")));
        }

        mgr.Release(pair);
        IOUtils.Dispose(mgr, dtr1, dr1);
        // closing commit1 and dir1 throws exceptions because of checksum mismatches
        IOUtils.DeleteFiles(commit1, ListUtils.Of(commit1.ListAll()));
        IOUtils.DeleteFiles(dir1, ListUtils.Of(dir1.ListAll()));
        IOUtils.Dispose(commit1, dir1);
    }

    [Fact(Skip = "LUCENE-10482: need to make this work on Windows too")]
    public virtual void TestAlwaysRefresh()
    {
        DoTestAlwaysRefreshDirectoryTaxonomyReader(dir =>
        {
            try
            {
                return new DirectoryTaxonomyReader(dir);
            }
            catch (IOException e)
            {
                e.PrintStackTrace();
            }

            return null;
        }, typeof(IndexOutOfRangeException));
        DoTestAlwaysRefreshDirectoryTaxonomyReader(dir =>
        {
            try
            {
                return new AlwaysRefreshDirectoryTaxonomyReader(dir);
            }
            catch (IOException e)
            {
                e.PrintStackTrace();
            }

            return null;
        }, null);
    }

    /// <summary>
    /// A modified DirectoryTaxonomyReader that always recreates a new <see cref="AlwaysRefreshDirectoryTaxonomyReader"/> instance when <see cref="AlwaysRefreshDirectoryTaxonomyReader.DoOpenIfChanged()"/> is called. This enables us to easily go
    /// forward or backward in time by re-computing the ordinal space during each refresh. This results
    /// in an always O(#facet_label) taxonomy array construction time when refresh is called.
    /// </summary>
    private class AlwaysRefreshDirectoryTaxonomyReader : DirectoryTaxonomyReader
    {
        internal AlwaysRefreshDirectoryTaxonomyReader(Directory directory) : base(directory)
        {
        }

        internal AlwaysRefreshDirectoryTaxonomyReader(DirectoryReader indexReader) : base(indexReader, null, null, null, null)
        {
        }

        protected override DirectoryTaxonomyReader DoOpenIfChanged()
        {
            // the getInternalIndexReader() function performs the ensureOpen() check
            DirectoryReader reader = DirectoryReader.OpenIfChanged(base.InternalIndexReader);
            if (reader == null)
            {
                return null; // no changes in the directory at all, nothing to do
            }

            try
            {
                // It is important that we create an AlwaysRefreshDirectoryTaxonomyReader here and not a
                // DirectoryTaxonomyReader.
                // Returning a AlwaysRefreshDirectoryTaxonomyReader ensures that the recreated taxonomy
                // reader also uses the overridden doOpenIfChanged
                // method (that always recomputes values).
                return new AlwaysRefreshDirectoryTaxonomyReader(reader);
            }
            catch (Exception t)
            {
                IOUtils.CloseWhileSuppressingExceptions(t, reader);
                throw;
            }
        }
    }
}
