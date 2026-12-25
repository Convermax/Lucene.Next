using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search;

public class TestNeedsScores : LuceneTestCase, IDisposable
{
    internal Directory dir;
    internal IndexReader reader;
    internal IndexSearcher searcher;
    public TestNeedsScores()
    {
        dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 5; i++)
        {
            Document doc = new Document();
            doc.Add(new TextField("field", "this is document " + i, Field.Store.No));
            iw.AddDocument(doc);
        }

        reader = iw.GetReader();
        searcher = NewSearcher(reader);
        // Needed so that the cache doesn't consume weights with ScoreMode.CompleteNoScores for the
        // purpose of populating the cache.
        searcher.SetQueryCache(null);
        iw.Dispose();
    }

    public override void Dispose()
    {
        IOUtils.Dispose(reader, dir);
        base.Dispose();
    }

    /// <summary>
    /// prohibited clauses in booleanquery don't need scoring
    /// </summary>
    public virtual void TestProhibitedClause()
    {
        Query required = new TermQuery(new Term("field", "this"));
        Query prohibited = new TermQuery(new Term("field", "3"));
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new AssertNeedsScores(required, ScoreMode.TopScores), Occur.Must);
        bq.Add(new AssertNeedsScores(prohibited, ScoreMode.CompleteNoScores), Occur.MustNot);
        // we exclude 3
        AssertEquals(4, searcher.Search(bq.Build(), 5).totalHits.value);
    }

    /// <summary>
    /// nested inside constant score query
    /// </summary>
    public virtual void TestConstantScoreQuery()
    {
        Query term = new TermQuery(new Term("field", "this"));
        // Counting queries and top-score queries that compute the hit count should use
        // CompleteNoScores
        Query constantScore = new ConstantScoreQuery(new AssertNeedsScores(term, ScoreMode.CompleteNoScores));
        AssertEquals(5, searcher.Count(constantScore));
        TopDocs hits = searcher.Search(constantScore, new TopScoreDocCollectorManager(5, null, int.MaxValue));
        AssertEquals(5, hits.totalHits.value);
        // Queries that support dynamic pruning like top-score or top-doc queries that do not compute
        // the hit count should use TopDocs
        constantScore = new ConstantScoreQuery(new AssertNeedsScores(term, ScoreMode.TopDocs));
        AssertEquals(5, searcher.Search(constantScore, 5).totalHits.value);
        AssertEquals(5, searcher.Search(constantScore, 5, new Sort(SortField.FieldDoc)).totalHits.value);
        AssertEquals(5, searcher.Search(constantScore, 5, new Sort(SortField.FieldDoc, SortField.FieldScore)).totalHits.value);
    }

    /// <summary>
    /// when not sorting by score
    /// </summary>
    public virtual void TestSortByField()
    {
        Query query = new AssertNeedsScores(MatchAllDocsQuery.Instance, ScoreMode.TopDocs);
        AssertEquals(5, searcher.Search(query, 5, Sort.Indexorder).totalHits.value);
    }

    /// <summary>
    /// when sorting by score
    /// </summary>
    public virtual void TestSortByScore()
    {
        Query query = new AssertNeedsScores(MatchAllDocsQuery.Instance, ScoreMode.TopScores);
        AssertEquals(5, searcher.Search(query, 5, Sort.Relevance).totalHits.value);
    }

    /// <summary>
    /// Wraps a query, checking that the needsScores param passed to Weight.scorer is the expected
    /// value.
    /// </summary>
    internal class AssertNeedsScores : Query
    {
        internal readonly Query @in;
        internal readonly ScoreMode value;
        internal AssertNeedsScores(Query @in, ScoreMode value)
        {
            this.@in = Objects.RequireNonNull(@in);
            this.value = value;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            Weight w = @in.CreateWeight(searcher, scoreMode, boost);
            return new AnonymousFilterWeight(this, w, scoreMode);
        }

        private sealed class AnonymousScorerSupplier : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                AssertEquals("query=" + this.pclass.@in, this.pclass.value, scoreMode);
                return scorer;
            }

            public override long Cost()
            {
                return scorer.GetEnumerator().Cost();
            }

            private readonly AssertNeedsScores pclass;
            private readonly Scorer scorer;
            private readonly ScoreMode scoreMode;

            public AnonymousScorerSupplier(AssertNeedsScores pclass, Scorer scorer, ScoreMode scoreMode)
            {
                this.pclass = pclass;
                this.scorer = scorer;
                this.scoreMode = scoreMode;
            }
        }

        private sealed class AnonymousFilterWeight : FilterWeight
        {
            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                var scorerSupplier = w.ScorerSupplier(context);
                if (scorerSupplier == null)
                {
                    return null;
                }

                var scorer = scorerSupplier[long.MaxValue];
                return new AnonymousScorerSupplier(pclass, scorer, scoreMode);
            }

            private readonly Weight w;
            private readonly ScoreMode scoreMode;
            private readonly AssertNeedsScores pclass;

            public AnonymousFilterWeight(AssertNeedsScores pclass, Weight w, ScoreMode scoreMode) : base(w)
            {
                this.pclass = pclass;
                this.w = w;
                this.scoreMode = scoreMode;
            }
        }

        public override Query Rewrite(IndexSearcher indexSearcher)
        {
            Query in2 = @in.Rewrite(indexSearcher);
            if (in2 == @in)
            {
                return base.Rewrite(indexSearcher);
            }
            else
            {
                return new AssertNeedsScores(in2, value);
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
            @in.Visit(visitor);
        }

        public override int GetHashCode()
        {
            int prime = 31;
            int result = ClassHash();
            result = prime * result + @in.GetHashCode();
            result = prime * result + value.GetHashCode();
            return result;
        }

        public override bool Equals(Query other)
        {
            return SameClassAs(other) && EqualsTo(GetType().Cast<AssertNeedsScores>(other));
        }

        private bool EqualsTo(AssertNeedsScores other)
        {
            return @in.Equals(other.@in) && value == other.value;
        }

        public override string ToString(string field)
        {
            return "asserting(" + @in.ToString(field) + ")";
        }
    }
}
