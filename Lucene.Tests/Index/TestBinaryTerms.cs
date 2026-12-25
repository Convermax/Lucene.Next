using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestBinaryTerms : LuceneTestCase
{
    public virtual void TestBinary()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        BytesRef bytes = new BytesRef(2);
        for (int i = 0; i < 256; i++)
        {
            bytes.Bytes[0] = (byte)i;
            bytes.Bytes[1] = (byte)(255 - i);
            bytes.Length = 2;
            Document doc = new Document();
            FieldType customType = new FieldType();
            customType.SetStored(true);
            doc.Add(NewField("id", "" + i, customType));
            doc.Add(NewStringField("bytes", bytes, Field.Store.No));
            iw.AddDocument(doc);
        }

        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher @is = NewSearcher(ir);
        for (int i = 0; i < 256; i++)
        {
            bytes.Bytes[0] = (byte)i;
            bytes.Bytes[1] = (byte)(255 - i);
            bytes.Length = 2;
            TopDocs docs = @is.Search(new TermQuery(new Term("bytes", bytes)), 5);
            AssertEquals(1, docs.TotalHits.Value);
            AssertEquals("" + i, @is.GetStoredFields().GetDocument(docs.ScoreDocs[0].Doc)["id"]);
        }

        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestToString()
    {
        Term term = new Term("foo", new BytesRef(new byte[] { (byte)0xff, (byte)0xfe }));
        AssertEquals("foo:[ff fe]", term.ToString());
    }
}
