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
        IndexWriter w = new IndexWriter(d, new IndexWriterConfig(new MockAnalyzer(Random())) { MaxBufferedDocs = 7, MergePolicy = NewLogMergePolicy() });
        for (int iter = 0; iter < 2; iter++)
        {
            if (iter == 0)
            {
                Document doc = new Document();
                doc.Add(NewTextField("field1", "this is field1", Field.Store.No));
                doc.Add(NewTextField("field2", "this is field2", Field.Store.No));
                doc.Add(NewTextField("field3", "aaa", Field.Store.No));
                doc.Add(NewTextField("field4", "bbb", Field.Store.No));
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
            TermsEnum terms = MultiTerms.GetTerms(r, "field3").GetIterator();
            AssertEquals(TermsEnum.SeekStatus.End, terms.SeekCeil(new BytesRef("abc")));
            r.Dispose();
        }

        w.Dispose();
        d.Dispose();
    }

    public virtual void TestTermOrd()
    {
        Directory d = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.Codec = TestUtil.AlwaysPostingsFormat(TestUtil.GetDefaultPostingsFormat());
        IndexWriter w = new IndexWriter(d, iwc);
        Document doc = new Document();
        doc.Add(NewTextField("f", "a b c", Field.Store.No));
        w.AddDocument(doc);
        w.ForceMerge(1);
        DirectoryReader r = DirectoryReader.Open(w);
        TermsEnum terms = GetOnlyLeafReader(r).GetTerms("f").GetIterator();
        AssertTrue(terms.Next() != null);
        try
        {
            AssertEquals(0, terms.Ord);
        }
        catch (NotSupportedException)
        {
        }

        r.Dispose();
        w.Dispose();
        d.Dispose();
    }
}
