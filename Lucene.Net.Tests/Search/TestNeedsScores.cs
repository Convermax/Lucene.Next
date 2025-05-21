using Lucene.Document;
using Lucene.Index;
using Lucene.Store;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Search;
public class TestNeedsScores : LuceneTestCase, IDisposable
{
    internal Lucene.Store.Directory dir;
    internal IndexReader reader;
    internal IndexSearcher searcher;
    public TestNeedsScores()
    {
        dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        for (int i = 0; i < 5; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new TextField("field", "this is document " + i, Field.Store.NO));
            iw.AddDocument(doc);
        }

        reader = iw.GetReader();
        searcher = NewSearcher(reader);
        // Needed so that the cache doesn't consume weights with ScoreMode.COMPLETE_NO_SCORES for the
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
        bq.Add(new AssertNeedsScores(required, ScoreMode.TOP_SCORES), BooleanClause.Occur.MUST);
        bq.Add(new AssertNeedsScores(prohibited, ScoreMode.COMPLETE_NO_SCORES), BooleanClause.Occur.MUST_NOT);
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
        // COMPLETE_NO_SCORES
        Query constantScore = new ConstantScoreQuery(new AssertNeedsScores(term, ScoreMode.COMPLETE_NO_SCORES));
        AssertEquals(5, searcher.Count(constantScore));
        TopDocs hits = searcher.Search(constantScore, new TopScoreDocCollectorManager(5, null, int.MaxValue));
        AssertEquals(5, hits.totalHits.Value());
        // Queries that support dynamic pruning like top-score or top-doc queries that do not compute
        // the hit count should use TOP_DOCS
        constantScore = new ConstantScoreQuery(new AssertNeedsScores(term, ScoreMode.TOP_DOCS));
        AssertEquals(5, searcher.Search(constantScore, 5).totalHits.value);
        AssertEquals(5, searcher.Search(constantScore, 5, new Sort(SortField.FIELD_DOC)).totalHits.value);
        AssertEquals(5, searcher.Search(constantScore, 5, new Sort(SortField.FIELD_DOC, SortField.FIELD_SCORE)).totalHits.value);
    }

    /// <summary>
    /// when not sorting by score
    /// </summary>
    public virtual void TestSortByField()
    {
        Query query = new AssertNeedsScores(MatchAllDocsQuery.INSTANCE, ScoreMode.TOP_DOCS);
        AssertEquals(5, searcher.Search(query, 5, Sort.INDEXORDER).totalHits.Value());
    }

    /// <summary>
    /// when sorting by score
    /// </summary>
    public virtual void TestSortByScore()
    {
        Query query = new AssertNeedsScores(MatchAllDocsQuery.INSTANCE, ScoreMode.TOP_SCORES);
        AssertEquals(5, searcher.Search(query, 5, Sort.RELEVANCE).totalHits.Value());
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
            private readonly Search.Scorer scorer;
            private readonly ScoreMode scoreMode;

            public AnonymousScorerSupplier(AssertNeedsScores pclass, Search.Scorer scorer, ScoreMode scoreMode)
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

            private readonly Lucene.Search.Weight w;
            private readonly ScoreMode scoreMode;
            private readonly AssertNeedsScores pclass;


            public AnonymousFilterWeight(AssertNeedsScores pclass, Lucene.Search.Weight w, ScoreMode scoreMode) : base(w)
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

        public override bool Equals(object other)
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