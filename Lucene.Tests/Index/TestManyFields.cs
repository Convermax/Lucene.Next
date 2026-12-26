using System.Text;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;

namespace Lucene.Index;

[LuceneTestCase.SuppressCodecs("SimpleText")]
public class TestManyFields : LuceneTestCase
{
    private static readonly FieldType storedTextType = new FieldType(TextField.TypeNotStored);
    public virtual void DoTestManyFields()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MaxBufferedDocs = 10;
        IndexWriter writer = new IndexWriter(dir, iwc);
        for (int j = 0; j < 100; j++)
        {
            Document doc = new Document();
            doc.Add(NewField("a" + j, "aaa" + j, storedTextType));
            doc.Add(NewField("b" + j, "aaa" + j, storedTextType));
            doc.Add(NewField("c" + j, "aaa" + j, storedTextType));
            doc.Add(NewField("d" + j, "aaa", storedTextType));
            doc.Add(NewField("e" + j, "aaa", storedTextType));
            doc.Add(NewField("f" + j, "aaa", storedTextType));
            writer.AddDocument(doc);
        }

        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        AssertEquals(100, reader.MaxDoc);
        AssertEquals(100, reader.NumDocs);
        for (int j = 0; j < 100; j++)
        {
            AssertEquals(1, reader.GetDocFreq(new Term("a" + j, "aaa" + j)));
            AssertEquals(1, reader.GetDocFreq(new Term("b" + j, "aaa" + j)));
            AssertEquals(1, reader.GetDocFreq(new Term("c" + j, "aaa" + j)));
            AssertEquals(1, reader.GetDocFreq(new Term("d" + j, "aaa")));
            AssertEquals(1, reader.GetDocFreq(new Term("e" + j, "aaa")));
            AssertEquals(1, reader.GetDocFreq(new Term("f" + j, "aaa")));
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDiverseDocs()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.RAMBufferSizeMB = 0.5;
        IndexWriter writer = new IndexWriter(dir, iwc);
        int n = AtLeast(1);
        for (int i = 0; i < n; i++)
        {
            // First, docs where every term is unique (heavy on
            // Posting instances)
            for (int j = 0; j < 100; j++)
            {
                Document doc = new Document();
                for (int k = 0; k < 100; k++)
                {
                    doc.Add(NewField("field", Convert.ToString(Random().NextInt()), storedTextType));
                }

                writer.AddDocument(doc);
            }

            // Next, many single term docs where only one term
            // occurs (heavy on byte blocks)
            for (int j = 0; j < 100; j++)
            {
                Document doc = new Document();
                doc.Add(NewField("field", "aaa aaa aaa aaa aaa aaa aaa aaa aaa aaa", storedTextType));
                writer.AddDocument(doc);
            }

            // Next, many single term docs where only one term
            // occurs but the terms are very long (heavy on
            // char[] arrays)
            for (int j = 0; j < 100; j++)
            {
                StringBuilder b = new StringBuilder();
                string x = Convert.ToString(j) + ".";
                for (int k = 0; k < 1000; k++)
                    b.Append(x);
                string longTerm = b.ToString();
                Document doc = new Document();
                doc.Add(NewField("field", longTerm, storedTextType));
                writer.AddDocument(doc);
            }
        }

        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(reader);
        long totalHits = searcher.Count(new TermQuery(new Term("field", "aaa")));
        AssertEquals(n * 100, totalHits);
        reader.Dispose();
        dir.Dispose();
    }

    // LUCENE-4398
    // TODO: incredibly slow
    [Nightly]
    public virtual void TestRotatingFieldNames()
    {
        Directory dir = NewFSDirectory(CreateTempDir("TestIndexWriter.testChangingFields"));
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.RAMBufferSizeMB = 0.2;
        iwc.MaxBufferedDocs = -1;
        IndexWriter w = new IndexWriter(dir, iwc);
        int upto = 0;
        FieldType ft = new FieldType(TextField.TypeNotStored);
        ft.OmitNorms = true;
        int firstDocCount = -1;
        for (int iter = 0; iter < 10; iter++)
        {
            int startFlushCount = w.FlushCount;
            int docCount = 0;
            while (w.FlushCount == startFlushCount)
            {
                Document doc = new Document();
                for (int i = 0; i < 10; i++)
                {
                    doc.Add(new Field("field" + upto++, "content", ft));
                }

                w.AddDocument(doc);
                docCount++;
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: iter=" + iter + " flushed after docCount=" + docCount);
            }

            if (iter == 0)
            {
                firstDocCount = docCount;
            }

            AssertTrue("flushed after too few docs: first segment flushed at docCount=" + firstDocCount + ", but current segment flushed after docCount=" + docCount + "; iter=" + iter, ((float)docCount) / firstDocCount > 0.9);
            if (upto > 5000)
            {
                // Start re-using field names after a while
                // ... important because otherwise we can OOME due
                // to too many FieldInfo instances.
                upto = 0;
            }
        }

        w.Dispose();
        dir.Dispose();
    }
}
