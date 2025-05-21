using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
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
public class TestIndexTooManyDocs : LuceneTestCase
{
    /*
     * This test produces a boat load of very small segments with lot of deletes which are likely deleting
     * the entire segment. see https://issues.apache.org/jira/browse/LUCENE-8043
     */
    public virtual void DoTestIndexTooManyDocs()
    {
        Lucene.Store.Directory dir = NewDirectory();
        int numMaxDoc = 25;
        Lucene.Index.IndexWriterConfig config = new Lucene.Index.IndexWriterConfig();
        config.SetRAMBufferSizeMB(0.000001); // force lots of small segments and logs of concurrent deletes
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, config);
        try
        {
            IndexWriter.SetMaxDocs(numMaxDoc);
            int numThreads = AtLeast(2);
            ThreadWrapper[] threads = new ThreadWrapper[numThreads];
            CountDownLatch latch = new CountDownLatch(numThreads);
            CountDownLatch indexingDone = new CountDownLatch(numThreads - 2);
            AtomicBoolean done = new AtomicBoolean(false);
            for (int i = 0; i < numThreads; i++)
            {
                if (i >= 2)
                {
                    threads[i] = new ThreadWrapper((() =>
                    {
                        latch.CountDown();
                        try
                        {
                            try
                            {
                                latch.Await();
                            }
                            catch (System.Threading.ThreadInterruptedException e)
                            {
                                throw new InvalidOperationException(nameof(System.Threading.ThreadInterruptedException), e);
                            }

                            for (int d = 0; d < 100; d++)
                            {
                                Lucene.Document.Document doc = new Lucene.Document.Document();
                                string id = Convert.ToString(Random().NextInt(numMaxDoc * 2));
                                doc.Add(new StringField("id", id, Field.Store.NO));
                                try
                                {
                                    Term t = new Term("id", id);
                                    if (Random().NextInt(5) == 0)
                                    {
                                        writer.DeleteDocuments(new TermQuery(t));
                                    }

                                    writer.UpdateDocument(t, doc);
                                }
                                catch (System.IO.IOException e)
                                {
                                    throw new InvalidOperationException(nameof(IOException), e);
                                }
                                catch (ArgumentException e)
                                {
                                    AssertEquals("number of documents in the index cannot exceed " + IndexWriter.GetActualMaxDocs(), e.GetMessage());
                                }
                            }
                        }
                        finally
                        {
                            indexingDone.CountDown();
                        }
                    }));
                }
                else
                {
                    threads[i] = new ThreadWrapper((() =>
                    {
                        try
                        {
                            latch.CountDown();
                            latch.Await();
                            Lucene.Index.DirectoryReader open = DirectoryReader.Open(writer, true, true);
                            while (done.Get() == false)
                            {
                                Lucene.Index.DirectoryReader directoryReader = DirectoryReader.OpenIfChanged(open);
                                if (directoryReader != null)
                                {
                                    open.Dispose();
                                    open = directoryReader;
                                }
                            }

                            IOUtils.CloseWhileHandlingException(open);
                        }
                        catch (Exception e)
                        {
                            throw new InvalidOperationException(nameof(Exception), e);
                        }
                    }));
                }

                threads[i].Start();
            }

            indexingDone.Await();
            done.Set(true);
            for (int i = 0; i < numThreads; i++)
            {
                threads[i].Join();
            }

            writer.Dispose();
            dir.Dispose();
        }
        finally
        {
            IndexWriter.SetMaxDocs(IndexWriter.MAX_DOCS);
        }
    }
}