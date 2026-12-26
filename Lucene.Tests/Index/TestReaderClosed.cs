using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestReaderClosed : LuceneTestCase
{
    private DirectoryReader reader;
    private Directory dir;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Keyword, false));
        iwc.MaxBufferedDocs = TestUtil.NextInt(Random(), 50, 1000);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, iwc);
        Document doc = new Document();
        Field field = NewStringField("field", "", Field.Store.No);
        doc.Add(field);
        // we generate awful prefixes: good for testing.
        // but for preflex codec, the test can be very slow, so use less iterations.
        int num = AtLeast(10);
        for (int i = 0; i < num; i++)
        {
            field.SetStringValue(TestUtil.RandomUnicodeString(Random(), 10));
            writer.AddDocument(doc);
        }

        writer.ForceMerge(1);
        reader = writer.GetReader();
        writer.Dispose();
    }

    public virtual void Test()
    {
        AssertTrue(reader.RefCount > 0);
        IndexSearcher searcher = NewSearcher(reader);
        TermRangeQuery query = TermRangeQuery.NewStringRange("field", "a", "z", true, true);
        searcher.Search(query, 5);
        reader.Dispose();
        try
        {
            searcher.Search(query, 5);
        }
        catch (ObjectDisposedException)
        {
        }
        catch (RejectedExecutionException)
        {
        }
    }

    public override void Dispose()
    {
        dir.Dispose();
        base.Dispose();
    }
}
