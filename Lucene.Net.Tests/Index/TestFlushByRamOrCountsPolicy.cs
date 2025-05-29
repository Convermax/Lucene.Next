using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Store;
using Org.Apache.Lucene.Tests.Util;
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
public class TestFlushByRamOrCountsPolicy : LuceneTestCase
{
    private static LineFileDocs lineDocFile;
    public static void BeforeClass()
    {
        lineDocFile = new LineFileDocs(Random());
    }

    public static void AfterClass()
    {
        lineDocFile.Dispose();
        lineDocFile = null;
    }

    public virtual void TestFlushByRam()
    {
        double ramBuffer = (TEST_NIGHTLY ? 1 : 10) + AtLeast(2) + Random().NextDouble();
        RunFlushByRam(1 + Random().NextInt(TEST_NIGHTLY ? 5 : 1), ramBuffer, false);
    }

    public virtual void TestFlushByRamLargeBuffer()
    {
        // with a 256 mb ram buffer we should never stall
        RunFlushByRam(1 + Random().NextInt(TEST_NIGHTLY ? 5 : 1), 256.D, true);
    }

    protected virtual void RunFlushByRam(int numThreads, double maxRamMB, bool ensureNotStalled)
    {
        int numDocumentsToIndex = 10 + AtLeast(30);
        AtomicInt32 numDocs = new AtomicInt32(numDocumentsToIndex);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        MockDefaultFlushPolicy flushPolicy = new MockDefaultFlushPolicy();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer).SetFlushPolicy(flushPolicy);
        iwc.SetRAMBufferSizeMB(maxRamMB);
        iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        flushPolicy = (MockDefaultFlushPolicy)(writer.GetConfig().GetFlushPolicy());
        AssertFalse(flushPolicy.FlushOnDocCount());
        AssertTrue(flushPolicy.FlushOnRAM());
        DocumentsWriter docsWriter = writer.GetDocsWriter();
        AssertNotNull(docsWriter);
        DocumentsWriterFlushControl flushControl = docsWriter.flushControl;
        AssertEquals(" bytes must be 0 after init", 0, writer.GetFlushingBytes());
        IndexThread[] threads = new IndexThread[numThreads];
        for (int x = 0; x < threads.Length; x++)
        {
            threads[x] = new IndexThread(numDocs, numThreads, writer, lineDocFile, false);
            threads[x].Start();
        }

        for (int x = 0; x < threads.Length; x++)
        {
            threads[x].Join();
        }

        long maxRAMBytes = (long)((iwc.GetRAMBufferSizeMB() * 1024. * 1024.));
        AssertEquals(" all flushes must be due numThreads=" + numThreads, 0, writer.GetFlushingBytes());
        AssertEquals(numDocumentsToIndex, writer.GetDocStats().numDocs);
        AssertEquals(numDocumentsToIndex, writer.GetDocStats().maxDoc);
        AssertTrue("peak bytes without flush exceeded watermark", flushPolicy.peakBytesWithoutFlush <= maxRAMBytes);
        AssertActiveBytesAfter(flushControl);
        if (flushPolicy.hasMarkedPending)
        {
            AssertTrue(maxRAMBytes < flushControl.GetPeakActiveBytes());
        }

        if (ensureNotStalled)
        {
            AssertFalse(docsWriter.flushControl.stallControl.WasStalled());
        }

        writer.Dispose();
        AssertEquals(0, flushControl.ActiveBytes());
        dir.Dispose();
    }

    public virtual void TestFlushDocCount()
    {
        int[] numThreads = new int[]
        {
            2 + AtLeast(1),
            1
        };
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        for (int i = 0; i < numThreads.Length; i++)
        {
            int numDocumentsToIndex = 50 + AtLeast(30);
            AtomicInt32 numDocs = new AtomicInt32(numDocumentsToIndex);
            Org.Apache.Lucene.Store.Directory dir = NewDirectory();
            MockDefaultFlushPolicy flushPolicy = new MockDefaultFlushPolicy();
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer).SetFlushPolicy(flushPolicy);
            iwc.SetMaxBufferedDocs(2 + AtLeast(10));
            iwc.SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH);
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
            flushPolicy = (MockDefaultFlushPolicy)(writer.GetConfig().GetFlushPolicy());
            AssertTrue(flushPolicy.FlushOnDocCount());
            AssertFalse(flushPolicy.FlushOnRAM());
            DocumentsWriter docsWriter = writer.GetDocsWriter();
            AssertNotNull(docsWriter);
            DocumentsWriterFlushControl flushControl = docsWriter.flushControl;
            AssertEquals(" bytes must be 0 after init", 0, writer.GetFlushingBytes());
            IndexThread[] threads = new IndexThread[numThreads[i]];
            for (int x = 0; x < threads.Length; x++)
            {
                threads[x] = new IndexThread(numDocs, numThreads[i], writer, lineDocFile, false);
                threads[x].Start();
            }

            for (int x = 0; x < threads.Length; x++)
            {
                threads[x].Join();
            }

            AssertEquals(" all flushes must be due numThreads=" + numThreads[i], 0, writer.GetFlushingBytes());
            AssertEquals(numDocumentsToIndex, writer.GetDocStats().numDocs);
            AssertEquals(numDocumentsToIndex, writer.GetDocStats().maxDoc);
            AssertTrue("peak bytes without flush exceeded watermark", flushPolicy.peakDocCountWithoutFlush <= iwc.GetMaxBufferedDocs());
            AssertActiveBytesAfter(flushControl);
            writer.Dispose();
            AssertEquals(0, flushControl.ActiveBytes());
            dir.Dispose();
        }
    }

    public virtual void TestRandom()
    {
        int numThreads = 1 + Random().NextInt(8);
        int numDocumentsToIndex = 50 + AtLeast(70);
        AtomicInt32 numDocs = new AtomicInt32(numDocumentsToIndex);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        MockDefaultFlushPolicy flushPolicy = new MockDefaultFlushPolicy();
        iwc.SetFlushPolicy(flushPolicy);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        flushPolicy = (MockDefaultFlushPolicy)(writer.GetConfig().GetFlushPolicy());
        DocumentsWriter docsWriter = writer.GetDocsWriter();
        AssertNotNull(docsWriter);
        DocumentsWriterFlushControl flushControl = docsWriter.flushControl;
        AssertEquals(" bytes must be 0 after init", 0, writer.GetFlushingBytes());
        IndexThread[] threads = new IndexThread[numThreads];
        for (int x = 0; x < threads.Length; x++)
        {
            threads[x] = new IndexThread(numDocs, numThreads, writer, lineDocFile, true);
            threads[x].Start();
        }

        for (int x = 0; x < threads.Length; x++)
        {
            threads[x].Join();
        }

        AssertEquals(" all flushes must be due", 0, writer.GetFlushingBytes());
        AssertEquals(numDocumentsToIndex, writer.GetDocStats().numDocs);
        AssertEquals(numDocumentsToIndex, writer.GetDocStats().maxDoc);
        if (flushPolicy.FlushOnRAM() && !flushPolicy.FlushOnDocCount())
        {
            long maxRAMBytes = (long)((iwc.GetRAMBufferSizeMB() * 1024. * 1024.));
            AssertTrue("peak bytes without flush exceeded watermark", flushPolicy.peakBytesWithoutFlush <= maxRAMBytes);
            if (flushPolicy.hasMarkedPending)
            {
                AssertTrue("max: " + maxRAMBytes + " " + flushControl.GetPeakActiveBytes(), maxRAMBytes <= flushControl.GetPeakActiveBytes());
            }
        }

        AssertActiveBytesAfter(flushControl);
        writer.Commit();
        AssertEquals(0, flushControl.ActiveBytes());
        IndexReader r = DirectoryReader.Open(dir);
        AssertEquals(numDocumentsToIndex, r.NumDocs());
        AssertEquals(numDocumentsToIndex, r.MaxDoc());
        if (!flushPolicy.FlushOnRAM())
        {
            AssertFalse("never stall if we don't flush on RAM", docsWriter.flushControl.stallControl.WasStalled());
            AssertFalse("never block if we don't flush on RAM", docsWriter.flushControl.stallControl.HasBlocked());
        }

        r.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestStallControl()
    {
        int[] numThreads = new int[]
        {
            4 + Random().NextInt(8),
            1
        };
        int numDocumentsToIndex = 50 + Random().NextInt(50);
        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        for (int i = 0; i < numThreads.Length; i++)
        {
            AtomicInt32 numDocs = new AtomicInt32(numDocumentsToIndex);
            MockDirectoryWrapper dir = NewMockDirectory();
            // mock a very slow harddisk sometimes here so that flushing is very slow
            dir.SetThrottling(MockDirectoryWrapper.Throttling.SOMETIMES);
            Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
            iwc.SetMaxBufferedDocs(IndexWriterConfig.DISABLE_AUTO_FLUSH);
            FlushPolicy flushPolicy = new FlushByRamOrCountsPolicy();
            iwc.SetFlushPolicy(flushPolicy);
            // with such a small ram buffer we should be stalled quite quickly
            iwc.SetRAMBufferSizeMB(0.25);
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
            IndexThread[] threads = new IndexThread[numThreads[i]];
            for (int x = 0; x < threads.Length; x++)
            {
                threads[x] = new IndexThread(numDocs, numThreads[i], writer, lineDocFile, false);
                threads[x].Start();
            }

            for (int x = 0; x < threads.Length; x++)
            {
                threads[x].Join();
            }

            DocumentsWriter docsWriter = writer.GetDocsWriter();
            AssertNotNull(docsWriter);
            DocumentsWriterFlushControl flushControl = docsWriter.flushControl;
            AssertEquals(" all flushes must be due", 0, writer.GetFlushingBytes());
            AssertEquals(numDocumentsToIndex, writer.GetDocStats().numDocs);
            AssertEquals(numDocumentsToIndex, writer.GetDocStats().maxDoc);
            if (numThreads[i] == 1)
            {
                AssertFalse("single thread must not block numThreads: " + numThreads[i], docsWriter.flushControl.stallControl.HasBlocked());
            }

            if (docsWriter.flushControl.GetPeakNetBytes() > (2.D * iwc.GetRAMBufferSizeMB() * 1024.D * 1024.D))
            {
                AssertTrue(docsWriter.flushControl.stallControl.WasStalled());
            }

            AssertActiveBytesAfter(flushControl);
            writer.Dispose();
            dir.Dispose();
        }
    }

    protected virtual void AssertActiveBytesAfter(DocumentsWriterFlushControl flushControl)
    {
        IEnumerator<DocumentsWriterPerThread> allActiveWriter = flushControl.AllActiveWriters();
        long bytesUsed = 0;
        while (allActiveWriter.HasNext())
        {
            DocumentsWriterPerThread next = allActiveWriter.Next();
            bytesUsed += next.RamBytesUsed();
        }

        AssertEquals(bytesUsed, flushControl.ActiveBytes());
    }

    public class IndexThread : ThreadWrapper
    {
        internal Org.Apache.Lucene.Index.IndexWriter writer;
        internal LiveIndexWriterConfig iwc;
        internal LineFileDocs docs;
        private AtomicInt32 pendingDocs;
        private readonly bool doRandomCommit;
        public IndexThread(AtomicInt32 pendingDocs, int numThreads, Org.Apache.Lucene.Index.IndexWriter writer, LineFileDocs docs, bool doRandomCommit)
        {
            this.pendingDocs = pendingDocs;
            this.writer = writer;
            iwc = writer.GetConfig();
            this.docs = docs;
            this.doRandomCommit = doRandomCommit;
        }

        public virtual void Run()
        {
            try
            {
                long ramSize = 0;
                while (pendingDocs.DecrementAndGet() > -1)
                {
                    Org.Apache.Lucene.Document.Document doc = docs.NextDoc();
                    writer.AddDocument(doc);
                    long newRamSize = writer.RamBytesUsed();
                    if (newRamSize != ramSize)
                    {
                        ramSize = newRamSize;
                    }

                    if (doRandomCommit)
                    {
                        if (Rarely())
                        {
                            writer.Commit();
                        }
                    }
                }

                writer.Commit();
            }
            catch (Exception ex)
            {
                System.@out.Println("FAILED exc:");
                ex.PrintStackTrace(System.@out);
                throw new Exception(ex);
            }
        }
    }

    private class MockDefaultFlushPolicy : FlushByRamOrCountsPolicy
    {
        internal long peakBytesWithoutFlush = int.MinValue;
        internal long peakDocCountWithoutFlush = int.MinValue;
        internal bool hasMarkedPending = false;
        public override void OnChange(DocumentsWriterFlushControl control, DocumentsWriterPerThread dwpt)
        {
            List<DocumentsWriterPerThread> pending = new List();
            List<DocumentsWriterPerThread> notPending = new List();
            FindPending(control, pending, notPending);
            bool flushCurrent = dwpt.IsFlushPending();
            long activeBytes = control.ActiveBytes();
            DocumentsWriterPerThread toFlush;
            if (dwpt.IsFlushPending())
            {
                toFlush = dwpt;
            }
            else if (FlushOnDocCount() && dwpt.GetNumDocsInRAM() >= indexWriterConfig.GetMaxBufferedDocs())
            {
                toFlush = dwpt;
            }
            else if (FlushOnRAM() && activeBytes >= (long)((indexWriterConfig.GetRAMBufferSizeMB() * 1024. * 1024.)))
            {
                toFlush = FindLargestNonPendingWriter(control, dwpt);
                AssertFalse(toFlush.IsFlushPending());
            }
            else
            {
                toFlush = null;
            }

            base.OnChange(control, dwpt);
            if (toFlush != null)
            {
                if (flushCurrent)
                {
                    AssertTrue(pending.Remove(toFlush));
                }
                else
                {
                    AssertTrue(notPending.Remove(toFlush));
                }

                AssertTrue(toFlush.IsFlushPending());
                hasMarkedPending = true;
            }
            else
            {
                peakBytesWithoutFlush = Math.Max(activeBytes, peakBytesWithoutFlush);
                peakDocCountWithoutFlush = Math.Max(dwpt.GetNumDocsInRAM(), peakDocCountWithoutFlush);
            }

            foreach (DocumentsWriterPerThread perThread in notPending)
            {
                AssertFalse(perThread.IsFlushPending());
            }
        }
    }

    internal static void FindPending(DocumentsWriterFlushControl flushControl, List<DocumentsWriterPerThread> pending, List<DocumentsWriterPerThread> notPending)
    {
        IEnumerator<DocumentsWriterPerThread> allActiveThreads = flushControl.AllActiveWriters();
        while (allActiveThreads.HasNext())
        {
            DocumentsWriterPerThread next = allActiveThreads.Next();
            if (next.IsFlushPending())
            {
                pending.Add(next);
            }
            else
            {
                notPending.Add(next);
            }
        }
    }
}