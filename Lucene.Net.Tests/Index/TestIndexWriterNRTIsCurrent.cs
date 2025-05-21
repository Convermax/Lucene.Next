using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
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
public class TestIndexWriterNRTIsCurrent : LuceneTestCase
{
    public class ReaderHolder
    {
        internal volatile Lucene.Index.DirectoryReader reader;
        internal volatile bool stop = false;
    }

    public virtual void TestIsCurrentWithThreads()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        ReaderHolder holder = new ReaderHolder();
        int numReaderThreads = TEST_NIGHTLY ? TestUtil.NextInt(Random(), 2, 5) : 2;
        ReaderThread[] threads = new ReaderThread[numReaderThreads];
        CountDownLatch latch = new CountDownLatch(1);
        WriterThread writerThread = new WriterThread(holder, writer, AtLeast(200), Random(), latch);
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new ReaderThread(holder, latch);
            threads[i].Start();
        }

        writerThread.Start();
        writerThread.Join();
        bool failed = writerThread.failed != null;
        if (failed)
            writerThread.failed.PrintStackTrace();
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i].Join();
            if (threads[i].failed != null)
            {
                threads[i].failed.PrintStackTrace();
                failed = true;
            }
        }

        AssertFalse(failed);
        writer.Dispose();
        dir.Dispose();
    }

    public class WriterThread : ThreadWrapper
    {
        private readonly ReaderHolder holder;
        private readonly Lucene.Index.IndexWriter writer;
        private readonly int numOps;
        private bool countdown = true;
        private readonly CountDownLatch latch;
        internal Exception failed;
        internal WriterThread(ReaderHolder holder, Lucene.Index.IndexWriter writer, int numOps, Random random, CountDownLatch latch) : base()
        {
            this.holder = holder;
            this.writer = writer;
            this.numOps = numOps;
            this.latch = latch;
        }

        public override void Run()
        {
            Lucene.Index.DirectoryReader currentReader = null;
            Random random = LuceneTestCase.Random();
            try
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new TextField("id", "1", Field.Store.NO));
                writer.AddDocument(doc);
                holder.reader = currentReader = DirectoryReader.Open(writer);
                Term term = new Term("id");
                for (int i = 0; i < numOps && !holder.stop; i++)
                {
                    float nextOp = random.NextFloat();
                    if (nextOp < 0.3)
                    {
                        term["id"] = new BytesRef("1");
                        writer.UpdateDocument(term, doc);
                    }
                    else if (nextOp < 0.5)
                    {
                        writer.AddDocument(doc);
                    }
                    else
                    {
                        term["id"] = new BytesRef("1");
                        writer.DeleteDocuments(term);
                    }

                    if (holder.reader != currentReader)
                    {
                        holder.reader = currentReader;
                        if (countdown)
                        {
                            countdown = false;
                            latch.CountDown();
                        }
                    }

                    if (random.NextInt(7) == 0)
                    {
                        writer.Commit();
                        Lucene.Index.DirectoryReader newReader = DirectoryReader.OpenIfChanged(currentReader);
                        if (newReader != null)
                        {
                            currentReader.DecRef();
                            currentReader = newReader;
                        }

                        if (currentReader.NumDocs() == 0)
                        {
                            writer.AddDocument(doc);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                failed = e;
            }
            finally
            {
                holder.reader = null;
                if (countdown)
                {
                    latch.CountDown();
                }

                if (currentReader != null)
                {
                    try
                    {
                        currentReader.DecRef();
                    }
                    catch (System.IO.IOException _)
                    {
                    }
                }
            }

            if (VERBOSE)
            {
                DummySystem.@out.Println("writer stopped - forced by reader: " + holder.stop);
            }
        }
    }

    public sealed class ReaderThread : ThreadWrapper
    {
        private readonly ReaderHolder holder;
        private readonly CountDownLatch latch;
        internal Exception failed;
        internal ReaderThread(ReaderHolder holder, CountDownLatch latch) : base()
        {
            this.holder = holder;
            this.latch = latch;
        }

        public override void Run()
        {
            try
            {
                latch.Await();
            }
            catch (System.Threading.ThreadInterruptedException e)
            {
                failed = e;
                return;
            }

            Lucene.Index.DirectoryReader reader;
            while ((reader = holder.reader) != null)
            {
                if (reader.TryIncRef())
                {
                    try
                    {
                        bool current = reader.IsCurrent();
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("Thread: " + Thread.CurrentThread + " Reader: " + reader + " isCurrent:" + current);
                        }

                        AssertFalse(current);
                    }
                    catch (Exception e)
                    {
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("FAILED Thread: " + Thread.CurrentThread + " Reader: " + reader + " isCurrent: false");
                        }

                        failed = e;
                        holder.stop = true;
                        return;
                    }
                    finally
                    {
                        try
                        {
                            reader.DecRef();
                        }
                        catch (System.IO.IOException e)
                        {
                            if (failed == null)
                            {
                                failed = e;
                            }
                        }
                    }
                }
            }
        }
    }
}