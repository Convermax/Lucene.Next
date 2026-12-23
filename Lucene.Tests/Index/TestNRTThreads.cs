using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Store;
using static Lucene.Tests.Util.LuceneTestCase;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Index;
[SuppressCodecs("SimpleText", "Direct")]
public class TestNRTThreads : ThreadedIndexingAndSearchingTestCase
{
    private bool useNonNrtReaders = true;
    public TestNRTThreads()
    {
        useNonNrtReaders = Random().NextBoolean();
    }

    protected override void DoSearching(ExecutorService es, int maxIterations)
    {
        bool anyOpenDelFiles = false;
        Lucene.Index.DirectoryReader r = DirectoryReader.Open(writer);
        int iterations = 0;
        while (++iterations < maxIterations && !failed.Get())
        {
            if (Random().NextBoolean())
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: now reopen r=" + r);
                }

                Lucene.Index.DirectoryReader r2 = DirectoryReader.OpenIfChanged(r);
                if (r2 != null)
                {
                    r.Dispose();
                    r = r2;
                }
            }
            else
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: now close reader=" + r);
                }

                r.Dispose();
                writer.Commit();
                HashSet<string> subopenDeletedFiles = ((MockDirectoryWrapper)(dir)).GetOpenDeletedFiles();
                if (subopenDeletedFiles.Count > 0)
                {
                    DummySystem.@out.Println("OBD files: " + subopenDeletedFiles);
                }

                anyOpenDelFiles |= subopenDeletedFiles.Count > 0;
                // assertEquals("open but deleted: " + openDeletedFiles, 0, openDeletedFiles.size());
                if (VERBOSE)
                {
                    DummySystem.@out.Println("TEST: now open");
                }

                r = DirectoryReader.Open(writer);
            }

            if (VERBOSE)
            {
                DummySystem.@out.Println("TEST: got new reader=" + r);
            }

            if (r.NumDocs() > 0)
            {
                fixedSearcher = new IndexSearcher(r, es);
                SmokeTestSearcher(fixedSearcher);
                RunSearchThreads(100);
            }
        }

        r.Dispose();
        // System.out.println("numDocs=" + r.numDocs() + " openDelFileCount=" +
        // dir.openDeleteFileCount());
        HashSet<string> openDeletedFiles = ((MockDirectoryWrapper)(dir)).GetOpenDeletedFiles();
        if (openDeletedFiles.Count > 0)
        {
            DummySystem.@out.Println("OBD files: " + openDeletedFiles);
        }

        anyOpenDelFiles |= openDeletedFiles.Count > 0;
        AssertFalse("saw non-zero open-but-deleted count", anyOpenDelFiles);
    }

    protected override Lucene.Store.Directory GetDirectory(Lucene.Store.Directory @in)
    {
        if (Asserts.Enabled && !(@in is MockDirectoryWrapper))
            throw new InvalidOperationException("@inisMockDirectoryWrapper");
        if (!useNonNrtReaders)
            ((MockDirectoryWrapper)(@in)).SetAssertNoDeleteOpenFile(true);
        return @in;
    }

    protected override void DoAfterWriter(ExecutorService es)
    {
        // Force writer to do reader pooling, always, so that
        // all merged segments, even for merges before
        // doSearching is called, are warmed:
        DirectoryReader.Open(writer).Dispose();
    }

    private IndexSearcher fixedSearcher;
    protected override IndexSearcher GetCurrentSearcher()
    {
        return fixedSearcher;
    }

    protected override void ReleaseSearcher(IndexSearcher s)
    {
        if (s != fixedSearcher)
        {
            // Final searcher:
            s.GetIndexReader().Dispose();
        }
    }

    protected override IndexSearcher GetFinalSearcher()
    {
        IndexReader r2;
        if (useNonNrtReaders)
        {
            if (Random().NextBoolean())
            {
                r2 = DirectoryReader.Open(writer);
            }
            else
            {
                writer.Commit();
                r2 = DirectoryReader.Open(dir);
            }
        }
        else
        {
            r2 = DirectoryReader.Open(writer);
        }

        return NewSearcher(r2);
    }

    [Nightly]
    public virtual void DoTestNRTThreads()
    {
        RunTest("TestNRTThreads");
    }
}