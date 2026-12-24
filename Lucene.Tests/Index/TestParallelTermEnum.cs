using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestParallelTermEnum : LuceneTestCase
{
    private LeafReader ir1;
    private LeafReader ir2;
    private Directory rd1;
    private Directory rd2;
    public override void SetUp()
    {
        base.SetUp();
        Document doc;
        rd1 = NewDirectory();
        IndexWriter iw1 = new IndexWriter(rd1, NewIndexWriterConfig(new MockAnalyzer(Random())));
        doc = new Document();
        doc.Add(NewTextField("field1", "the quick brown fox jumps", Field.Store.YES));
        doc.Add(NewTextField("field2", "the quick brown fox jumps", Field.Store.YES));
        iw1.AddDocument(doc);
        iw1.Dispose();
        rd2 = NewDirectory();
        IndexWriter iw2 = new IndexWriter(rd2, NewIndexWriterConfig(new MockAnalyzer(Random())));
        doc = new Document();
        doc.Add(NewTextField("field1", "the fox jumps over the lazy dog", Field.Store.YES));
        doc.Add(NewTextField("field3", "the fox jumps over the lazy dog", Field.Store.YES));
        iw2.AddDocument(doc);
        iw2.Dispose();
        this.ir1 = GetOnlyLeafReader(DirectoryReader.Open(rd1));
        this.ir2 = GetOnlyLeafReader(DirectoryReader.Open(rd2));
    }

    public override void Dispose()
    {
        ir1.Dispose();
        ir2.Dispose();
        rd1.Dispose();
        rd2.Dispose();
        base.Dispose();
    }

    private void CheckTerms(Terms terms, params string[] termsList)
    {
        AssertNotNull(terms);
        TermsEnum te = terms.GetEnumerator();
        foreach (string t in termsList)
        {
            BytesRef b = te.Next();
            AssertNotNull(b);
            AssertEquals(t, b.Utf8ToString());
            PostingsEnum td = TestUtil.Docs(Random(), te, null, PostingsEnum.NONE);
            AssertTrue(td.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
            AssertEquals(0, td.DocID());
            AssertEquals(td.NextDoc(), DocIdSetIterator.NO_MORE_DOCS);
        }

        AssertNull(te.Next());
    }

    public virtual void Test1()
    {
        ParallelLeafReader pr = new ParallelLeafReader(ir1, ir2);
        AssertEquals(3, pr.GetFieldInfos().Count());
        CheckTerms(pr.Terms("field1"), "brown", "fox", "jumps", "quick", "the");
        CheckTerms(pr.Terms("field2"), "brown", "fox", "jumps", "quick", "the");
        CheckTerms(pr.Terms("field3"), "dog", "fox", "jumps", "lazy", "over", "the");
    }
}
