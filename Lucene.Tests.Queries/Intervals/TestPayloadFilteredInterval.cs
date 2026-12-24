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
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory, NewIndexWriterConfig(analyzer).SetMaxBufferedDocs(TestUtil.NextInt(Random(), 100, 1000)).SetMergePolicy(NewLogMergePolicy()));
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(NewTextField("field", "a sentence with words repeated words words quite often words", Field.Store.NO));
        writer.AddDocument(doc);
        IndexReader reader = writer.GetReader();
        writer.Dispose();
        IntervalsSource source = Intervals.Term("words", ((b) => b.Utf8ToString().EndsWith("5") == false));
        AssertEquals("PAYLOAD_FILTERED(words)", source.ToString());
        IntervalIterator it = source.Intervals("field", reader.Leaves()[0]);
        AssertEquals(0, it.NextDoc());
        AssertEquals(3, it.NextInterval());
        AssertEquals(6, it.NextInterval());
        AssertEquals(9, it.NextInterval());
        AssertEquals(IntervalIterator.NO_MORE_INTERVALS, it.NextInterval());
        MatchesIterator mi = source.Matches("field", reader.Leaves()[0], 0);
        AssertNotNull(mi);
        AssertTrue(mi.Next());
        AssertEquals(3, mi.StartPosition());
        AssertTrue(mi.Next());
        AssertEquals(6, mi.StartPosition());
        AssertTrue(mi.Next());
        AssertEquals(9, mi.StartPosition());
        AssertFalse(mi.Next());
        reader.Dispose();
        directory.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tok = new MockTokenizer(MockTokenizer.SIMPLE, true);
            return new TokenStreamComponents(tok, new SimplePayloadFilter(tok));
        }
    }

    public virtual void TestPayloadFilteredTermIntervalsSourceEquals()
    {
        IntervalsSource interval = Intervals.Term("test", ((_) => true));
        IntervalsSource sameInterval = Intervals.Term("test", ((_) => true));
        IntervalsSource differentInterval = Intervals.Term("test");
        AssertTrue(interval.Equals(sameInterval));
        AssertFalse(interval.Equals(differentInterval));
        AssertFalse(interval.Equals(null));
    }
}
