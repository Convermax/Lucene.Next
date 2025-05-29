using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Index;
public class TestIndexWriterOutOfFileDescriptors : LuceneTestCase
{
    public virtual void Test()
    {
        MockDirectoryWrapper dir = NewMockFSDirectory(CreateTempDir("TestIndexWriterOutOfFileDescriptors"));
        double rate = Random().NextDouble() * 0.01;
        // System.out.println("rate=" + rate);
        dir.SetRandomIOExceptionRateOnOpen(rate);
        int iters = AtLeast(20);
        LineFileDocs docs = new LineFileDocs(Random());
        Org.Apache.Lucene.Index.DirectoryReader r = null;
        Org.Apache.Lucene.Index.DirectoryReader r2 = null;
        bool any = false;
        MockDirectoryWrapper dirCopy = null;
        int lastNumDocs = 0;
        for (int iter = 0; iter < iters; iter++)
        {
            Org.Apache.Lucene.Index.IndexWriter w = null;
            if (VERBOSE)
            {
                System.@out.Println("TEST: iter=" + iter);
            }

            try
            {
                MockAnalyzer analyzer = new MockAnalyzer(Random());
                analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
                Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
                if (VERBOSE)
                {
                    // Do this ourselves instead of relying on LTC so
                    // we see incrementing messageID:
                    iwc.SetInfoStream(new PrintStreamInfoStream(System.@out));
                }

                MergeScheduler ms = iwc.GetMergeScheduler();
                if (ms is ConcurrentMergeScheduler)
                {
                    ((ConcurrentMergeScheduler)(ms)).SetSuppressExceptions();
                }

                w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
                if (r != null && Random().NextInt(5) == 3)
                {
                    if (Random().NextBoolean())
                    {
                        if (VERBOSE)
                        {
                            System.@out.Println("TEST: addIndexes LR[]");
                        }

                        TestUtil.AddIndexesSlowly(w, r);
                    }
                    else
                    {
                        if (VERBOSE)
                        {
                            System.@out.Println("TEST: addIndexes Directory[]");
                        }

                        w.AddIndexes(new Org.Apache.Lucene.Store.Directory[] { dirCopy });
                    }
                }
                else
                {
                    if (VERBOSE)
                    {
                        System.@out.Println("TEST: addDocument");
                    }

                    w.AddDocument(docs.NextDoc());
                }

                dir.SetRandomIOExceptionRateOnOpen(0.0);
                if (ms is ConcurrentMergeScheduler)
                {
                    ((ConcurrentMergeScheduler)(ms)).Sync();
                }

                // If exc hit CMS then writer will be tragically closed:
                if (w.GetTragicException() == null)
                {
                    w.Dispose();
                }

                w = null;
                // NOTE: This is O(N^2)!  Only enable for temporary debugging:
                // dir.setRandomIOExceptionRateOnOpen(0.0);
                // _TestUtil.checkIndex(dir);
                // dir.setRandomIOExceptionRateOnOpen(rate);
                // Verify numDocs only increases, to catch IndexWriter
                // accidentally deleting the index:
                dir.SetRandomIOExceptionRateOnOpen(0.0);
                AssertTrue(DirectoryReader.IndexExists(dir));
                if (r2 == null)
                {
                    r2 = DirectoryReader.Open(dir);
                }
                else
                {
                    Org.Apache.Lucene.Index.DirectoryReader r3 = DirectoryReader.OpenIfChanged(r2);
                    if (r3 != null)
                    {
                        r2.Dispose();
                        r2 = r3;
                    }
                }

                AssertTrue("before=" + lastNumDocs + " after=" + r2.NumDocs(), r2.NumDocs() >= lastNumDocs);
                lastNumDocs = r2.NumDocs();
                // System.out.println("numDocs=" + lastNumDocs);
                dir.SetRandomIOExceptionRateOnOpen(rate);
                any = true;
                if (VERBOSE)
                {
                    System.@out.Println("TEST: iter=" + iter + ": success");
                }
            }
            catch (InvalidOperationException ioe)
            {
                if (VERBOSE)
                {
                    System.@out.Println("TEST: iter=" + iter + ": exception");
                    ioe.PrintStackTrace();
                }

                if (w != null)
                {
                    // NOTE: leave random IO exceptions enabled here,
                    // to verify that rollback does not try to write
                    // anything:
                    w.Rollback();
                }
            }
            catch (System.IO.IOException ioe)
            {
                if (VERBOSE)
                {
                    System.@out.Println("TEST: iter=" + iter + ": exception");
                    ioe.PrintStackTrace();
                }

                if (w != null)
                {
                    // NOTE: leave random IO exceptions enabled here,
                    // to verify that rollback does not try to write
                    // anything:
                    w.Rollback();
                }
            }
            catch (InvalidOperationException ioe)
            {
                if (VERBOSE)
                {
                    System.@out.Println("TEST: iter=" + iter + ": exception");
                    ioe.PrintStackTrace();
                }

                if (w != null)
                {
                    // NOTE: leave random IO exceptions enabled here,
                    // to verify that rollback does not try to write
                    // anything:
                    w.Rollback();
                }
            }

            if (any && r == null && Random().NextBoolean())
            {
                // Make a copy of a non-empty index so we can use
                // it to addIndexes later:
                dir.SetRandomIOExceptionRateOnOpen(0.0);
                r = DirectoryReader.Open(dir);
                dirCopy = NewMockFSDirectory(CreateTempDir("TestIndexWriterOutOfFileDescriptors.copy"));
                HashSet<string> files = new HashSet();
                foreach (string file in dir.ListAll())
                {
                    if (file.StartsWith(IndexFileNames.SEGMENTS) || IndexFileNames.CODEC_FILE_PATTERN.Matcher(file).Matches())
                    {
                        dirCopy.CopyFrom(dir, file, file, IOContext.DEFAULT);
                        files.Add(file);
                    }
                }

                dirCopy.Sync(files);
                // Have IW kiss the dir so we remove any leftover
                // files ... we can easily have leftover files at
                // the time we take a copy because we are holding
                // open a reader:
                new Org.Apache.Lucene.Index.IndexWriter(dirCopy, NewIndexWriterConfig(new MockAnalyzer(Random()))).Dispose();
                dirCopy.SetRandomIOExceptionRate(rate);
                dir.SetRandomIOExceptionRateOnOpen(rate);
            }
        }

        if (r2 != null)
        {
            r2.Dispose();
        }

        if (r != null)
        {
            r.Dispose();
            dirCopy.Dispose();
        }

        dir.Dispose();
    }
}