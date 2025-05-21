using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Memory;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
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
public class TestRollingUpdates : LuceneTestCase
{
    public virtual void TestRollingUpdates()
    {
        Random random = new Random(Random().NextLong());
        BaseDirectoryWrapper dir = NewDirectory();
        LineFileDocs docs = new LineFileDocs(random);
        if (Random().NextBoolean())
        {
            Codec.SetDefault(TestUtil.AlwaysPostingsFormat(new DirectPostingsFormat()));
        }

        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer));
        int SIZE = AtLeast(20);
        int id = 0;
        IndexReader r = null;
        IndexSearcher s = null;
        int numUpdates = (int)((SIZE * (2 + (TEST_NIGHTLY ? 200 * Random().NextDouble() : 5 * Random().NextDouble()))));
        if (VERBOSE)
        {
            System.@out.Println("TEST: numUpdates=" + numUpdates);
        }

        int updateCount = 0;
        // TODO: sometimes update ids not in order...
        for (int docIter = 0; docIter < numUpdates; docIter++)
        {
            Org.Apache.Lucene.Document.Document doc = docs.NextDoc();
            string myID = Convert.ToString(id);
            if (id == SIZE - 1)
            {
                id = 0;
            }
            else
            {
                id++;
            }

            if (VERBOSE)
            {
                System.@out.Println("  docIter=" + docIter + " id=" + id);
            }

            ((Org.Apache.Lucene.Document.Field)(doc.GetField("docid"))).SetStringValue(myID);
            Term idTerm = new Term("docid", myID);
            bool doUpdate;
            if (s != null && updateCount < SIZE)
            {
                TopDocs hits = s.Search(new TermQuery(idTerm), 1);
                AssertEquals(1, hits.totalHits.Value());
                doUpdate = w.TryDeleteDocument(r, hits.scoreDocs[0].doc) == -1;
                if (VERBOSE)
                {
                    if (doUpdate)
                    {
                        System.@out.Println("  tryDeleteDocument failed");
                    }
                    else
                    {
                        System.@out.Println("  tryDeleteDocument succeeded");
                    }
                }
            }
            else
            {
                doUpdate = true;
                if (VERBOSE)
                {
                    System.@out.Println("  no searcher: doUpdate=true");
                }
            }

            updateCount++;
            if (doUpdate)
            {
                if (Random().NextBoolean())
                {
                    w.UpdateDocument(idTerm, doc);
                }
                else
                {
                    // It's OK to not be atomic for this test (no separate thread reopening readers):
                    w.DeleteDocuments(new TermQuery(idTerm));
                    w.AddDocument(doc);
                }
            }
            else
            {
                w.AddDocument(doc);
            }

            if (docIter >= SIZE && Random().NextInt(50) == 17)
            {
                if (r != null)
                {
                    r.Dispose();
                }

                bool applyDeletions = Random().NextBoolean();
                if (VERBOSE)
                {
                    System.@out.Println("TEST: reopen applyDeletions=" + applyDeletions);
                }

                r = w.GetReader(applyDeletions, false);
                if (applyDeletions)
                {
                    s = NewSearcher(r);
                }
                else
                {
                    s = null;
                }

                AssertTrue("applyDeletions=" + applyDeletions + " r.numDocs()=" + r.NumDocs() + " vs SIZE=" + SIZE, !applyDeletions || r.NumDocs() == SIZE);
                updateCount = 0;
            }
        }

        if (r != null)
        {
            r.Dispose();
        }

        w.Commit();
        AssertEquals(SIZE, w.GetDocStats().numDocs);
        w.Dispose();
        TestIndexWriter.AssertNoUnreferencedFiles(dir, "leftover files after rolling updates");
        docs.Dispose();
        // LUCENE-4455:
        SegmentInfos infos = SegmentInfos.ReadLatestCommit(dir);
        long totalBytes = 0;
        foreach (SegmentCommitInfo sipc in infos)
        {
            totalBytes += sipc.SizeInBytes();
        }

        long totalBytes2 = 0;
        foreach (string fileName in dir.ListAll())
        {
            if (IndexFileNames.CODEC_FILE_PATTERN.Matcher(fileName).Matches())
            {
                totalBytes2 += dir.FileLength(fileName);
            }
        }

        AssertEquals(totalBytes2, totalBytes);
        dir.Dispose();
    }

    public virtual void TestUpdateSameDoc()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        LineFileDocs docs = new LineFileDocs(Random());
        for (int r = 0; r < 3; r++)
        {
            Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2));
            int numUpdates = AtLeast(20);
            int numThreads = TestUtil.NextInt(Random(), 2, 6);
            IndexingThread[] threads = new IndexingThread[numThreads];
            for (int i = 0; i < numThreads; i++)
            {
                threads[i] = new IndexingThread(docs, w, numUpdates);
                threads[i].Start();
            }

            for (int i = 0; i < numThreads; i++)
            {
                threads[i].Join();
            }

            w.Dispose();
        }

        IndexReader open = DirectoryReader.Open(dir);
        AssertEquals(1, open.NumDocs());
        open.Dispose();
        docs.Dispose();
        dir.Dispose();
    }

    internal class IndexingThread : ThreadWrapper
    {
        internal readonly LineFileDocs docs;
        internal readonly Org.Apache.Lucene.Index.IndexWriter writer;
        internal readonly int num;
        public IndexingThread(LineFileDocs docs, Org.Apache.Lucene.Index.IndexWriter writer, int num) : base()
        {
            this.docs = docs;
            this.writer = writer;
            this.num = num;
        }

        public virtual void Run()
        {
            try
            {
                Org.Apache.Lucene.Index.DirectoryReader open = null;
                for (int i = 0; i < num; i++)
                {
                    // docs.nextDoc();
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    BytesRef br = new BytesRef("test");
                    doc.Add(NewStringField("id", br, Field.Store.NO));
                    writer.UpdateDocument(new Term("id", br), doc);
                    if (Random().NextInt(3) == 0)
                    {
                        if (open == null)
                        {
                            open = DirectoryReader.Open(writer);
                        }

                        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.OpenIfChanged(open);
                        if (reader != null)
                        {
                            open.Dispose();
                            open = reader;
                        }

                        AssertEquals("iter: " + i + " numDocs: " + open.NumDocs() + " del: " + open.NumDeletedDocs() + " max: " + open.MaxDoc(), 1, open.NumDocs());
                    }
                }

                if (open != null)
                {
                    open.Dispose();
                }
            }
            catch (Exception e)
            {
                throw new Exception(e);
            }
        }
    }
}