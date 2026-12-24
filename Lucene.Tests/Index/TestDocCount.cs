using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestDocCount : LuceneTestCase
{
    public virtual void TestSimple()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; i++)
        {
            iw.AddDocument(Doc());
        }

        IndexReader ir = iw.GetReader();
        VerifyCount(ir);
        ir.Dispose();
        iw.ForceMerge(1);
        ir = iw.GetReader();
        VerifyCount(ir);
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    private Lucene.Documents.Document Doc()
    {
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        int numFields = TestUtil.NextInt(Random(), 1, 10);
        for (int i = 0; i < numFields; i++)
        {
            doc.Add(NewStringField("" + TestUtil.NextInt(Random(), 'a', 'z'), "" + TestUtil.NextInt(Random(), 'a', 'z'), Field.Store.NO));
        }

        return doc;
    }

    private void VerifyCount(IndexReader ir)
    {
        ICollection<string> fields = FieldInfos.GetIndexedFields(ir);
        foreach (string field in fields)
        {
            Terms terms = MultiTerms.GetTerms(ir, field);
            if (terms == null)
            {
                continue;
            }

            int docCount = terms.GetDocCount();
            FixedBitSet visited = new FixedBitSet(ir.MaxDoc());
            Lucene.Index.TermsEnum te = terms.GetEnumerator();
            while (te.Next() != null)
            {
                PostingsEnum de = TestUtil.Docs(Random(), te, null, PostingsEnum.NONE);
                while (de.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
                {
                    visited.Set(de.DocID());
                }
            }

            AssertEquals(visited.Cardinality(), docCount);
        }
    }
}
