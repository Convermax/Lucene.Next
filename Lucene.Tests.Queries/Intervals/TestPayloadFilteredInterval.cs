using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Queries.Intervals;

public class TestPayloadFilteredInterval : LuceneTestCase
{
    public virtual void DoTestPayloadFilteredInterval()
    {
        Analyzer analyzer = new AnonymousAnalyzer();
        Directory directory = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(analyzer);
        iwc.MaxBufferedDocs = TestUtil.NextInt(Random(), 100, 1000);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, iwc);
        Document doc = new Document();
        doc.Add(NewTextField("field", "a sentence with words repeated words words quite often words", Field.Store.No));
        writer.AddDocument(doc);
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IntervalsSource source = Intervals.Term("words", (b) => b.Utf8ToString().EndsWith("5") == false);
        AssertEquals("PAYLOAD_FILTERED(words)", source.ToString());
        IntervalIterator it = source.GetIntervals("field", reader.Leaves[0]);
        AssertEquals(0, it.NextDoc());
        AssertEquals(3, it.NextInterval());
        AssertEquals(6, it.NextInterval());
        AssertEquals(9, it.NextInterval());
        AssertEquals(IntervalIterator.NoMoreIntervals, it.NextInterval());
        IMatchesIterator mi = source.Matches("field", reader.Leaves[0], 0);
        AssertNotNull(mi);
        AssertTrue(mi.Next());
        AssertEquals(3, mi.StartPosition);
        AssertTrue(mi.Next());
        AssertEquals(6, mi.StartPosition);
        AssertTrue(mi.Next());
        AssertEquals(9, mi.StartPosition);
        AssertFalse(mi.Next());
        reader.Dispose();
        directory.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tok = new MockTokenizer(MockTokenizer.Simple, true);
            return new TokenStreamComponents(tok, new SimplePayloadFilter(tok));
        }
    }

    public virtual void TestPayloadFilteredTermIntervalsSourceEquals()
    {
        IntervalsSource interval = Intervals.Term("test", (_) => true);
        IntervalsSource sameInterval = Intervals.Term("test", (_) => true);
        IntervalsSource differentInterval = Intervals.Term("test");
        AssertTrue(interval.Equals(sameInterval));
        AssertFalse(interval.Equals(differentInterval));
        AssertFalse(interval.Equals(null));
    }
}
