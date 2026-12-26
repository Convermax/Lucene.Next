using System.Text;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Misc.Index;

public class TestPKIndexSplitter : LuceneTestCase
{
    public virtual void TestSplit()
    {
        NumberFormat format = new DecimalFormat("000000000", DecimalFormatSymbols.GetInstance(Locale.Root));
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false), NoMergePolicy.Instance);
        iwc.OpenMode = OpenMode.Create;
        IndexWriter w = new IndexWriter(dir, iwc);
        for (int x = 0; x < 11; x++)
        {
            Document doc = CreateDocument(x, "1", 3, format);
            w.AddDocument(doc);
            if (x % 3 == 0)
                w.Commit();
        }

        for (int x = 11; x < 20; x++)
        {
            Document doc = CreateDocument(x, "2", 3, format);
            w.AddDocument(doc);
            if (x % 3 == 0)
                w.Commit();
        }

        w.Dispose();
        Term midTerm = new Term("id", format.Format(11));
        CheckSplitting(dir, midTerm, 11, 9);
        // delete some documents
        IndexWriterConfig iwc1 = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Whitespace, false), NoMergePolicy.Instance);
        iwc1.OpenMode = OpenMode.Append;
        w = new IndexWriter(dir, iwc1);
        w.DeleteDocuments(midTerm);
        w.DeleteDocuments(new Term("id", format.Format(2)));
        w.Dispose();
        CheckSplitting(dir, midTerm, 10, 8);
        dir.Dispose();
    }

    private void CheckSplitting(Directory dir, Term splitTerm, int leftCount, int rightCount)
    {
        Directory dir1 = NewDirectory();
        Directory dir2 = NewDirectory();
        PKIndexSplitter splitter = new PKIndexSplitter(dir, dir1, dir2, splitTerm, NewIndexWriterConfig(new MockAnalyzer(Random())), NewIndexWriterConfig(new MockAnalyzer(Random())));
        splitter.Split();
        IndexReader ir1 = DirectoryReader.Open(dir1);
        IndexReader ir2 = DirectoryReader.Open(dir2);
        AssertEquals(leftCount, ir1.NumDocs);
        AssertEquals(rightCount, ir2.NumDocs);
        CheckContents(ir1, "1");
        CheckContents(ir2, "2");
        ir1.Dispose();
        ir2.Dispose();
        dir1.Dispose();
        dir2.Dispose();
    }

    private void CheckContents(IndexReader ir, string indexname)
    {
        IBits liveDocs = MultiBits.GetLiveDocs(ir);
        for (int i = 0; i < ir.MaxDoc; i++)
        {
            if (liveDocs == null || liveDocs[i])
            {
                AssertEquals(indexname, ir.GetStoredFields().GetDocument(i)["indexname"]);
            }
        }
    }

    private Document CreateDocument(int n, string indexName, int numFields, NumberFormat format)
    {
        StringBuilder sb = new StringBuilder();
        Document doc = new Document();
        string id = format.Format(n);
        doc.Add(NewStringField("id", id, Field.Store.Yes));
        doc.Add(NewStringField("indexname", indexName, Field.Store.Yes));
        sb.Append("a");
        sb.Append(n);
        doc.Add(NewTextField("field1", sb.ToString(), Field.Store.Yes));
        sb.Append(" b");
        sb.Append(n);
        for (int i = 1; i < numFields; i++)
        {
            doc.Add(NewTextField("field" + (i + 1), sb.ToString(), Field.Store.Yes));
        }

        return doc;
    }
}
