using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestSegmentTermEnum : LuceneTestCase
{
    internal Directory dir;

    public TestSegmentTermEnum(ITestOutputHelper output) : base(output)
    {
    }

    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
    }

    public override void Dispose()
    {
        dir.Dispose();
        base.Dispose();
    }

    public virtual void TestTermEnum()
    {
        IndexWriter writer = null;
        writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        // ADD 100 documents with term : aaa
        // add 100 documents with terms: aaa bbb
        // Therefore, term 'aaa' has document frequency of 200 and term 'bbb' 100
        for (int i = 0; i < 100; i++)
        {
            AddDoc(writer, "aaa");
            AddDoc(writer, "aaa bbb");
        }

        writer.Dispose();
        // verify document frequency of terms in an multi segment index
        VerifyDocFreq();
        // merge segments
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Append;
        writer = new IndexWriter(dir, iwc);
        writer.ForceMerge(1);
        writer.Dispose();
        // verify document frequency of terms in a single segment index
        VerifyDocFreq();
    }

    public virtual void TestPrevTermAtEnd()
    {
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.Codec = TestUtil.AlwaysPostingsFormat(TestUtil.GetDefaultPostingsFormat());
        IndexWriter writer = new IndexWriter(dir, iwc);
        AddDoc(writer, "aaa bbb");
        writer.Dispose();
        LeafReader reader = GetOnlyLeafReader(DirectoryReader.Open(dir));
        TermsEnum terms = reader.GetTerms("content").GetIterator();
        AssertNotNull(terms.Next());
        AssertEquals("aaa", terms.Term.Utf8ToString());
        AssertNotNull(terms.Next());
        long ordB;
        try
        {
            ordB = terms.Ord;
        }
        catch (NotSupportedException)
        {
            // ok -- codec is not required to support ord
            reader.Dispose();
            return;
        }

        AssertEquals("bbb", terms.Term.Utf8ToString());
        AssertNull(terms.Next());
        terms.SeekExact(ordB);
        AssertEquals("bbb", terms.Term.Utf8ToString());
        reader.Dispose();
    }

    private void VerifyDocFreq()
    {
        IndexReader reader = DirectoryReader.Open(dir);
        TermsEnum termEnum = MultiTerms.GetTerms(reader, "content").GetIterator();
        // create enumeration of all terms
        // go to the first term (aaa)
        termEnum.Next();
        // assert that term is 'aaa'
        AssertEquals("aaa", termEnum.Term.Utf8ToString());
        AssertEquals(200, termEnum.DocFreq);
        // go to the second term (bbb)
        termEnum.Next();
        // assert that term is 'bbb'
        AssertEquals("bbb", termEnum.Term.Utf8ToString());
        AssertEquals(100, termEnum.DocFreq);
        // create enumeration of terms after term 'aaa',
        // including 'aaa'
        termEnum.SeekCeil(new BytesRef("aaa"));
        // assert that term is 'aaa'
        AssertEquals("aaa", termEnum.Term.Utf8ToString());
        AssertEquals(200, termEnum.DocFreq);
        // go to term 'bbb'
        termEnum.Next();
        // assert that term is 'bbb'
        AssertEquals("bbb", termEnum.Term.Utf8ToString());
        AssertEquals(100, termEnum.DocFreq);
        reader.Dispose();
    }

    private void AddDoc(IndexWriter writer, string value)
    {
        Document doc = new Document();
        doc.Add(NewTextField("content", value, Field.Store.No));
        writer.AddDocument(doc);
    }
}
