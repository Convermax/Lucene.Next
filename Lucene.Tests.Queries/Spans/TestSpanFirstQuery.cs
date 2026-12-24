using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util.Automaton;
using static Lucene.Queries.Spans.SpanTestUtil;

namespace Lucene.Queries.Spans;

public class TestSpanFirstQuery : LuceneTestCase
{
    public virtual void TestStartPositions()
    {
        Lucene.Store.Directory dir = NewDirectory();
        // mimic StopAnalyzer
        CharacterRunAutomaton stopSet = new CharacterRunAutomaton(new RegExp("the|a|of").ToAutomaton());
        Analyzer analyzer = new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true, stopSet);
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, analyzer);
        Lucene.Documents.Document doc = new Lucene.Documents.Document();
        doc.Add(NewTextField("field", "the quick brown fox", Field.Store.NO));
        writer.AddDocument(doc);
        Lucene.Documents.Document doc2 = new Lucene.Documents.Document();
        doc2.Add(NewTextField("field", "quick brown fox", Field.Store.NO));
        writer.AddDocument(doc2);
        IndexReader reader = writer.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        // user queries on "starts-with quick"
        SpanQuery sfq = SpanFirstQuery(SpanTermQuery("field", "quick"), 1);
        AssertEquals(1, searcher.Search(sfq, 10).totalHits.value);
        // user queries on "starts-with the quick"
        SpanQuery include = SpanFirstQuery(SpanTermQuery("field", "quick"), 2);
        sfq = SpanNotQuery(include, sfq);
        AssertEquals(1, searcher.Search(sfq, 10).totalHits.value);
        writer.Dispose();
        reader.Dispose();
        dir.Dispose();
    }
}
