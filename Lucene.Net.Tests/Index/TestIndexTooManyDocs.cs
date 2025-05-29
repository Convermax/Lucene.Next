using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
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
public class TestIndexTooManyDocs : LuceneTestCase
{
    /*
     * This test produces a boat load of very small segments with lot of deletes which are likely deleting
     * the entire segment. see https://issues.apache.org/jira/browse/LUCENE-8043
     */
    public virtual void TestIndexTooManyDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        int numMaxDoc = 25;
        Org.Apache.Lucene.Index.IndexWriterConfig config = new Org.Apache.Lucene.Index.IndexWriterConfig();
        config.SetRAMBufferSizeMB(0.000001); // force lots of small segments and logs of concurrent deletes
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, config);
        try
        {
            IndexWriter.SetMaxDocs(numMaxDoc);
            int numThreads = 5 + Random().NextInt(5);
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
                            catch (InterruptedException e)
                            {
                                throw new InvalidOperationException(e);
                            }

                            for (int d = 0; d < 100; d++)
                            {
                                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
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
                                    throw new InvalidOperationException(e);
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
                            Org.Apache.Lucene.Index.DirectoryReader open = DirectoryReader.Open(writer, true, true);
                            while (done.Get() == false)
                            {
                                Org.Apache.Lucene.Index.DirectoryReader directoryReader = DirectoryReader.OpenIfChanged(open);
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
                            throw new InvalidOperationException(e);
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