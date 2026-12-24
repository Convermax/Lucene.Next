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
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        BytesRef bytes = new BytesRef(2);
        for (int i = 0; i < 256; i++)
        {
            bytes.bytes[0] = (byte)(i);
            bytes.bytes[1] = (byte)((255 - i));
            bytes.length = 2;
            Lucene.Documents.Document doc = new Lucene.Documents.Document();
            FieldType customType = new FieldType();
            customType.SetStored(true);
            doc.Add(NewField("id", "" + i, customType));
            doc.Add(NewStringField("bytes", bytes, Field.Store.NO));
            iw.AddDocument(doc);
        }

        IndexReader ir = iw.GetReader();
        iw.Dispose();
        IndexSearcher @is = NewSearcher(ir);
        for (int i = 0; i < 256; i++)
        {
            bytes.bytes[0] = (byte)(i);
            bytes.bytes[1] = (byte)((255 - i));
            bytes.length = 2;
            TopDocs docs = @is.Search(new TermQuery(new Term("bytes", bytes)), 5);
            AssertEquals(1, docs.totalHits.value);
            AssertEquals("" + i, @is.StoredFields().Document(docs.scoreDocs[0].doc)["id"]);
        }

        ir.Dispose();
        dir.Dispose();
    }

    public virtual void TestToString()
    {
        Term term = new Term("foo", new BytesRef(new byte[] { (byte)(0xff), (byte)(0xfe) }));
        AssertEquals("foo:[ff fe]", term.ToString());
    }
}
