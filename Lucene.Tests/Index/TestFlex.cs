using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestFlex : LuceneTestCase
{
    // Test non-flex API emulated on flex index
    public virtual void TestNonFlex()
    {
        Directory d = NewDirectory();
        int DOC_COUNT = 177;
        IndexWriter w = new IndexWriter(d, new IndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(7).SetMergePolicy(NewLogMergePolicy()));
        for (int iter = 0; iter < 2; iter++)
        {
            if (iter == 0)
            {
                Document doc = new Document();
                doc.Add(NewTextField("field1", "this is field1", Field.Store.NO));
                doc.Add(NewTextField("field2", "this is field2", Field.Store.NO));
                doc.Add(NewTextField("field3", "aaa", Field.Store.NO));
                doc.Add(NewTextField("field4", "bbb", Field.Store.NO));
                for (int i = 0; i < DOC_COUNT; i++)
                {
                    w.AddDocument(doc);
                }
            }
            else
            {
                w.ForceMerge(1);
            }

            IndexReader r = DirectoryReader.Open(w);
            TermsEnum terms = MultiTerms.GetTerms(r, "field3").GetEnumerator();
            AssertEquals(TermsEnum.SeekStatus.END, terms.SeekCeil(new BytesRef("abc")));
            r.Dispose();
        }

        w.Dispose();
        d.Dispose();
    }

    public virtual void TestTermOrd()
    {
        Directory d = NewDirectory();
        IndexWriter w = new IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())).SetCodec(TestUtil.AlwaysPostingsFormat(TestUtil.GetDefaultPostingsFormat())));
        Document doc = new Document();
        doc.Add(NewTextField("f", "a b c", Field.Store.NO));
        w.AddDocument(doc);
        w.ForceMerge(1);
        DirectoryReader r = DirectoryReader.Open(w);
        TermsEnum terms = GetOnlyLeafReader(r).Terms("f").GetEnumerator();
        AssertTrue(terms.Next() != null);
        try
        {
            AssertEquals(0, terms.Ord());
        }
        catch (NotSupportedException _)
        {
        }

        r.Dispose();
        w.Dispose();
        d.Dispose();
    }
}
