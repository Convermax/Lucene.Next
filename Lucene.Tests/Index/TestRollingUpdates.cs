using Lucene.Codecs;
using Lucene.Codecs.Memory;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestRollingUpdates : LuceneTestCase
{
    public virtual void DoTestRollingUpdates()
    {
        Random random = new Random(Random().NextInt());
        BaseDirectoryWrapper dir = NewDirectory();
        LineFileDocs docs = new LineFileDocs(random);
        if (Random().NextBoolean())
        {
            Codec.Default = TestUtil.AlwaysPostingsFormat(new DirectPostingsFormat());
        }

        MockAnalyzer analyzer = new MockAnalyzer(Random());
        analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MaxTermLength));
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(analyzer));
        int SIZE = AtLeast(20);
        int id = 0;
        IndexReader r = null;
        IndexSearcher s = null;
        int numUpdates = (int)(SIZE * (2 + (TestNightly ? 200 * Random().NextDouble() : 5 * Random().NextDouble())));
        if (Verbose)
        {
            JavaSystem.Out.Println("TEST: numUpdates=" + numUpdates);
        }

        int updateCount = 0;
        // TODO: sometimes update ids not in order...
        for (int docIter = 0; docIter < numUpdates; docIter++)
        {
            Document doc = docs.NextDoc();
            string myID = Convert.ToString(id);
            if (id == SIZE - 1)
            {
                id = 0;
            }
            else
            {
                id++;
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("  docIter=" + docIter + " id=" + id);
            }

            ((Field)doc.GetField("docid")).SetStringValue(myID);
            Term idTerm = new Term("docid", myID);
            bool doUpdate;
            if (s != null && updateCount < SIZE)
            {
                TopDocs hits = s.Search(new TermQuery(idTerm), 1);
                AssertEquals(1, hits.TotalHits.Value);
                doUpdate = w.TryDeleteDocument(r, hits.ScoreDocs[0].Doc) == -1;
                if (Verbose)
                {
                    if (doUpdate)
                    {
                        JavaSystem.Out.Println("  tryDeleteDocument failed");
                    }
                    else
                    {
                        JavaSystem.Out.Println("  tryDeleteDocument succeeded");
                    }
                }
            }
            else
            {
                doUpdate = true;
                if (Verbose)
                {
                    JavaSystem.Out.Println("  no searcher: doUpdate=true");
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
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: reopen applyDeletions=" + applyDeletions);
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

                AssertTrue("applyDeletions=" + applyDeletions + " r.numDocs()=" + r.NumDocs + " vs SIZE=" + SIZE, !applyDeletions || r.NumDocs == SIZE);
                updateCount = 0;
            }
        }

        if (r != null)
        {
            r.Dispose();
        }

        w.Commit();
        AssertEquals(SIZE, w.GetDocStats().NumDocs);
        w.Dispose();
        TestIndexWriter.AssertNoUnreferencedFiles(dir, "leftover files after rolling updates");
        docs.Dispose();
        // LUCENE-4455:
        SegmentInfos infos = SegmentInfos.ReadLatestCommit(dir);
        long totalBytes = 0;
        foreach (SegmentCommitInfo sipc in infos)
        {
            totalBytes += sipc.SizeInBytes;
        }

        long totalBytes2 = 0;
        foreach (string fileName in dir.ListAll())
        {
            if (IndexFileNames.CodecFilePattern.Matcher(fileName).Matches())
            {
                totalBytes2 += dir.GetFileLength(fileName);
            }
        }

        AssertEquals(totalBytes2, totalBytes);
        dir.Dispose();
    }

    public virtual void TestUpdateSameDoc()
    {
        Directory dir = NewDirectory();
        LineFileDocs docs = new LineFileDocs(Random());
        for (int r = 0; r < 3; r++)
        {
            IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc.MaxBufferedDocs = 2;
            IndexWriter w = new IndexWriter(dir, iwc);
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
        AssertEquals(1, open.NumDocs);
        open.Dispose();
        docs.Dispose();
        dir.Dispose();
    }

    internal class IndexingThread : ThreadWrapper
    {
        internal readonly LineFileDocs docs;
        internal readonly IndexWriter writer;
        internal readonly int num;
        public IndexingThread(LineFileDocs docs, IndexWriter writer, int num) : base()
        {
            this.docs = docs;
            this.writer = writer;
            this.num = num;
        }

        public override void Run()
        {
            try
            {
                DirectoryReader open = null;
                for (int i = 0; i < num; i++)
                {
                    // docs.nextDoc();
                    Document doc = new Document();
                    BytesRef br = new BytesRef("test");
                    doc.Add(NewStringField("id", br, Field.Store.No));
                    writer.UpdateDocument(new Term("id", br), doc);
                    if (Random().NextInt(3) == 0)
                    {
                        if (open == null)
                        {
                            open = DirectoryReader.Open(writer);
                        }

                        DirectoryReader reader = DirectoryReader.OpenIfChanged(open);
                        if (reader != null)
                        {
                            open.Dispose();
                            open = reader;
                        }

                        AssertEquals("iter: " + i + " numDocs: " + open.NumDocs + " del: " + open.NumDeletedDocs + " max: " + open.MaxDoc, 1, open.NumDocs);
                    }
                }

                if (open != null)
                {
                    open.Dispose();
                }
            }
            catch (Exception e)
            {
                throw new Exception(nameof(Exception), e);
            }
        }
    }
}
