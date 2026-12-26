using System.Text;
using Lucene.Analysis;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.UHighlight;

public class TestUnifiedHighlighterRanking : UnifiedHighlighterTestBase
{
    public TestUnifiedHighlighterRanking() : base(RandomFieldType(Random()))
    {
    }

    /// <summary>
    /// indexes a bunch of gibberish, and then highlights top(n). asserts that top(n) highlights is a
    /// subset of top(n+1) up to some max N
    /// </summary>
    // TODO: this only tests single-valued fields. we should also index multiple values per field!
    public virtual void TestRanking()
    {
        // number of documents: we will check each one
        int numDocs = AtLeast(20);
        // number of top-N snippets, we will check 1 .. N
        int maxTopN = 3;
        // maximum number of elements to put in a sentence.
        int maxSentenceLength = 10;
        // maximum number of sentences in a document
        int maxNumSentences = 20;

        RandomIndexWriter iw = NewIndexOrderPreservingWriter();
        Document document = new Document();
        Field id = new StringField("id", "", Field.Store.No);
        Field body = new Field("body", "", fieldType);
        document.Add(id);
        document.Add(body);

        for (int i = 0; i < numDocs; i++)
        {
            StringBuilder bodyText = new StringBuilder();
            int numSentences = TestUtil.NextInt(Random(), 1, maxNumSentences);
            for (int j = 0; j < numSentences; j++)
            {
                bodyText.Append(NewSentence(Random(), maxSentenceLength));
            }

            body.SetStringValue(bodyText.ToString());
            id.SetStringValue(JavaText.Format(i));
            iw.AddDocument(document);
        }

        IndexReader ir = iw.GetReader();
        IndexSearcher searcher = NewSearcher(ir);
        for (int i = 0; i < numDocs; i++)
        {
            CheckDocument(searcher, i, maxTopN);
        }

        iw.Dispose();
        ir.Dispose();
        dir.Dispose();
    }

    private void CheckDocument(IndexSearcher @is, int doc, int maxTopN)
    {
        for (int ch = 'a'; ch <= 'z'; ch++)
        {
            Term term = new Term("body", "" + (char)ch);
            // check a simple term query
            CheckQuery(@is, new TermQuery(term), doc, maxTopN);
            // check a boolean query
            Term nextTerm = new Term("body", "" + (char)(ch + 1));
            BooleanQuery bq = new BooleanQuery.Builder().Add(new TermQuery(term), Occur.Should).Add(new TermQuery(nextTerm), Occur.Should).Build();
            CheckQuery(@is, bq, doc, maxTopN);
        }
    }

    private void CheckQuery(IndexSearcher @is, Query query, int doc, int maxTopN)
    {
        for (int n = 1; n < maxTopN; n++)
        {
            FakePassageFormatter f1 = new FakePassageFormatter();
            UnifiedHighlighter p1 = CreatUHObjectForCurrentTestSuite(@is, indexAnalyzer, UnifiedHighlighter.GetBuilder(@is, indexAnalyzer).WithFormatter(f1).WithMaxLength(int.MaxValue - 1));
            FakePassageFormatter f2 = new FakePassageFormatter();
            UnifiedHighlighter p2 = CreatUHObjectForCurrentTestSuite(@is, indexAnalyzer, UnifiedHighlighter.GetBuilder(@is, indexAnalyzer).WithFormatter(f2).WithMaxLength(int.MaxValue - 1));

            BooleanQuery.Builder queryBuilder = new BooleanQuery.Builder();
            queryBuilder.Add(query, Occur.Must);
            queryBuilder.Add(new TermQuery(new Term("id", JavaText.Format(doc))), Occur.Must);
            BooleanQuery bq = queryBuilder.Build();
            TopDocs td = @is.Search(bq, 1);
            p1.Highlight("body", bq, td, n);
            p2.Highlight("body", bq, td, n + 1);
            AssertTrue(f2.seen.ContainsAll(f1.seen));
        }
    }

    /// <summary>
    /// returns a new random sentence, up to maxSentenceLength "words" in length. each word is a single
    /// character (a-z). The first one is capitalized.
    /// </summary>
    private string NewSentence(Random r, int maxSentenceLength)
    {
        StringBuilder sb = new StringBuilder();
        int numElements = TestUtil.NextInt(r, 1, maxSentenceLength);
        for (int i = 0; i < numElements; i++)
        {
            if (sb.Length > 0)
            {
                sb.Append(' ');
                sb.Append((char)TestUtil.NextInt(r, 'a', 'z'));
            }
            else
            {
                // capitalize the first word to help breakiterator
                sb.Append((char)TestUtil.NextInt(r, 'A', 'Z'));
            }
        }

        sb.Append(". "); // finalize sentence
        return sb.ToString();
    }

    /// <summary>
    /// a fake formatter that doesn't actually format passages. instead it just collects them for
    /// asserts!
    /// </summary>
    internal class FakePassageFormatter : PassageFormatter
    {
        internal HashSet<Pair> seen = new HashSet<Pair>();

        public override string Format(Passage[] passages, string content)
        {
            foreach (Passage p in passages)
            {
                // verify some basics about the passage
                AssertTrue(p.Score >= 0);
                AssertTrue(p.NumMatches > 0);
                AssertTrue(p.StartOffset >= 0);
                AssertTrue(p.StartOffset <= content.Length);
                AssertTrue(p.EndOffset >= p.StartOffset);
                AssertTrue(p.EndOffset <= content.Length);
                // we use a very simple analyzer. so we can assert the matches are correct
                int lastMatchStart = -1;
                for (int i = 0; i < p.NumMatches; i++)
                {
                    BytesRef term = p.MatchTerms[i];
                    int matchStart = p.MatchStarts[i];
                    AssertTrue(matchStart >= 0);
                    // must at least start within the passage
                    AssertTrue(matchStart < p.EndOffset);
                    int matchEnd = p.MatchEnds[i];
                    AssertTrue(matchEnd >= 0);
                    // always moving forward
                    AssertTrue(matchStart >= lastMatchStart);
                    lastMatchStart = matchStart;
                    // single character terms
                    AssertEquals(matchStart + 1, matchEnd);
                    // and the offsets must be correct...
                    AssertEquals(1, term.Length);
                    AssertEquals((char)term.Bytes[term.Offset], CharUtils.ToLower(content.CharAt(matchStart)));
                }
                // record just the start/end offset for simplicity
                seen.Add(new Pair(p.StartOffset, p.EndOffset));
            }

            return "bogus!!!!!!";
        }
    }

    internal record Pair(int Start, int End)
    {
        public override string ToString()
        {
            return "Pair [start=" + Start + ", end=" + End + "]";
        }
    }

    /// <summary>
    /// sets b=0 to disable passage length normalization
    /// </summary>
    public virtual void TestCustomB()
    {
        IndexWriterConfig iwc = NewIndexWriterConfig(indexAnalyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);

        Field body = new Field("body", "", fieldType);
        Document doc = new Document();
        doc.Add(body);

        body.SetStringValue("This is a test.  This test is a better test but the sentence is excruiatingly long, " + "you have no idea how painful it was for me to type this long sentence into my IDE.");
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);
        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer);
        UnifiedHighlighter highlighter = new AnonymousUnifiedHighlighter(uhBuilder);
        Query query = new TermQuery(new Term("body", "test"));
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(1, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 1);
        AssertEquals(1, snippets.Length);
        AssertTrue(snippets[0].StartsWith("This <b>test</b> is a better <b>test</b>"));

        ir.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousUnifiedHighlighter(UnifiedHighlighter.Builder uhBuilder) : UnifiedHighlighter(uhBuilder)
    {
        protected internal override HashSet<HighlightFlag> GetFlags(string field)
        {
            if (Random().NextBoolean())
            {
                return EnumSet<HighlightFlag>.Of(HighlightFlag.MultiTermQuery, HighlightFlag.Phrases, HighlightFlag.WeightMatches);
            }
            else
            {
                return base.GetFlags(field);
            }
        }

        protected override PassageScorer GetScorer(string field)
        {
            return new PassageScorer(1.2F, 0, 87);
        }
    }

    /// <summary>
    /// sets k1=0 for simple coordinate-level match (# of query terms present)
    /// </summary>
    public virtual void TestCustomK1()
    {
        Directory dir = NewDirectory();
        Analyzer indexAnalyzer = new MockAnalyzer(Random(), MockTokenizer.Simple, true);
        IndexWriterConfig iwc = NewIndexWriterConfig(indexAnalyzer);
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);

        Field body = new Field("body", "", fieldType);
        Document doc = new Document();
        doc.Add(body);

        body.SetStringValue("This has only foo foo. " + "On the other hand this sentence contains both foo and bar. " + "This has only bar bar bar bar bar bar bar bar bar bar bar bar.");
        iw.AddDocument(doc);

        IndexReader ir = iw.GetReader();
        iw.Dispose();

        IndexSearcher searcher = NewSearcher(ir);

        UnifiedHighlighter.Builder uhBuilder = UnifiedHighlighter.GetBuilder(searcher, indexAnalyzer);
        UnifiedHighlighter highlighter = new AnonymousUnifiedHighlighter1(uhBuilder);
        BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("body", "foo")), Occur.Should).Add(new TermQuery(new Term("body", "bar")), Occur.Should).Build();
        TopDocs topDocs = searcher.Search(query, 10, Sort.Indexorder);
        AssertEquals(1, topDocs.TotalHits.Value);
        string[] snippets = highlighter.Highlight("body", query, topDocs, 1);
        AssertEquals(1, snippets.Length);
        AssertTrue(snippets[0].StartsWith("On the other hand"));

        ir.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousUnifiedHighlighter1(UnifiedHighlighter.Builder uhBuilder) : UnifiedHighlighter(uhBuilder)
    {
        protected internal override HashSet<HighlightFlag> GetFlags(string field)
        {
            if (Random().NextBoolean())
            {
                return EnumSet<HighlightFlag>.Of(HighlightFlag.MultiTermQuery, HighlightFlag.Phrases, HighlightFlag.WeightMatches);
            }
            else
            {
                return base.GetFlags(field);
            }
        }

        protected override PassageScorer GetScorer(string field)
        {
            return new PassageScorer(0, 0.75F, 87);
        }
    }

    private UnifiedHighlighter CreatUHObjectForCurrentTestSuite(IndexSearcher searcher, Analyzer indexAnalyzer, UnifiedHighlighter.Builder uhBuilder)
    {
        UnifiedHighlighter.Builder builder = new AnonymousBuilder(uhBuilder, searcher, indexAnalyzer);
        return builder.Build();
    }

    private sealed class AnonymousBuilder(UnifiedHighlighter.Builder uhBuilder, IndexSearcher searcher, Analyzer indexAnalyzer) : UnifiedHighlighter.Builder(searcher, indexAnalyzer)
    {
        public override UnifiedHighlighter Build()
        {
            return new AnonymousUnifiedHighlighter2(uhBuilder);
        }

        private sealed class AnonymousUnifiedHighlighter2(UnifiedHighlighter.Builder uhBuilder) : UnifiedHighlighter(uhBuilder)
        {
            protected internal override PassageFormatter GetFormatter(string field)
            {
                AssertEquals("body", field);
                return base.GetFormatter(field);
            }
        }
    }
}
