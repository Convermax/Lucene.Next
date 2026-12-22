using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Util;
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

namespace Lucene.Tests.Search;
public class CheckHits:DummyAssert
{
    /// <summary>
    /// Tests that all documents up to maxDoc which are *not* in the expected result set, have an
    /// explanation which indicates that the document does not match
    /// </summary>
    public static void CheckNoMatchExplanations(Query q, string defaultFieldName, IndexSearcher searcher, int[] results)
    {
        string d = q.ToString(defaultFieldName);
        ISet<int> ignore = new TreeSet<int>();
        for (int i = 0; i < results.Length; i++)
        {
            ignore.Add(results[i]);
        }

        int maxDoc = searcher.GetIndexReader().MaxDoc();
        for (int doc = 0; doc < maxDoc; doc++)
        {
            if (ignore.Contains(doc))
                continue;
            Explanation exp = searcher.Explain(q, doc);
            AssertNotNull("Explanation of [[" + d + "]] for #" + doc + " is null", exp);
            AssertFalse("Explanation of [[" + d + "]] for #" + doc + " doesn't indicate non-match: " + exp.ToString(), exp.IsMatch());
        }
    }

    /// <summary>
    /// Tests that a query matches the an expected set of documents using a HitCollector.
    /// 
    /// <p>Note that when using the HitCollector API, documents will be collected if they "match"
    /// regardless of what their score is.
    /// </summary>
    /// <param name = "query">the query to test</param>
    /// <param name = "searcher">the searcher to test the query against</param>
    /// <param name = "defaultFieldName">used for displaying the query in assertion messages</param>
    /// <param name = "results">a list of documentIds that must match the query</param>
    /// <remarks>@see#checkHits</remarks>
    public static void CheckHitCollector(Random random, Query query, string defaultFieldName, IndexSearcher searcher, int[] results)
    {
        QueryUtils.Check(random, query, searcher);
        ISet<int> correct = new TreeSet<int>();
        for (int i = 0; i < results.Length; i++)
        {
            correct.Add(results[i]);
        }

        ISet<int> actual = searcher.Search(query, new SetCollectorManager());
        AssertEquals("Simple: " + query.ToString(defaultFieldName), correct, actual);
        for (int i = -1; i < 2; i++)
        {
            actual.Clear();
            IndexSearcher s = QueryUtils.WrapUnderlyingReader(random, searcher, i);
            actual = s.Search(query, new SetCollectorManager());
            AssertEquals("Wrap Reader " + i + ": " + query.ToString(defaultFieldName), correct, actual);
        }
    }

    private class SetCollectorManager : CollectorManager<SetCollector, ISet<int>>
    {
        public virtual SetCollector NewCollector()
        {
            return new SetCollector(new HashSet<int>());
        }

        public virtual ISet<int> Reduce(ICollection<SetCollector> collectors)
        {
            ISet<int> ids = new TreeSet<int>();
            foreach (SetCollector collector in collectors)
            {
                ids.AddAll(collector.bag);
            }

            return ids;
        }
    }

    /// <summary>
    /// Just collects document ids into a set.
    /// </summary>
    public class SetCollector : SimpleCollector
    {
        internal readonly HashSet<int> bag;
        public SetCollector(HashSet<int> bag)
        {
            this.bag = bag;
        }

        private int @base = 0;
        public override void SetScorer(Scorable scorer)
        {
        }

        public override void Collect(int doc)
        {
            bag.Add(doc + @base);
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            @base = context.docBase;
        }

        public override ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE_NO_SCORES;
        }
    }

    /// <summary>
    /// Tests that a query matches the expected set of documents using Hits.
    /// 
    /// <p>Note that when using the Hits API, documents will only be returned if they have a positive
    /// normalized score.
    /// </summary>
    /// <param name = "query">the query to test</param>
    /// <param name = "searcher">the searcher to test the query against</param>
    /// <param name = "defaultFieldName">used for displaying the query in assertion messages</param>
    /// <param name = "results">a list of documentIds that must match the query</param>
    /// <remarks>@see#checkHitCollector</remarks>
    public static void DoCheckHits(Random random, Query query, string defaultFieldName, IndexSearcher searcher, int[] results)
    {
        ScoreDoc[] hits = searcher.Search(query, Math.Max(10, results.Length * 2)).scoreDocs;
        ISet<int> correct = new TreeSet<int>();
        foreach (int result in results)
        {
            correct.Add(result);
        }

        ISet<int> actual = new TreeSet<int>();
        foreach (ScoreDoc hit in hits)
        {
            actual.Add(hit.doc);
        }

        AssertEquals(query.ToString(defaultFieldName), correct, actual);
        QueryUtils.Check(random, query, searcher, LuceneTestCase.Rarely(random));
    }

    /// <summary>
    /// Tests that a Hits has an expected order of documents
    /// </summary>
    public static void CheckDocIds(string mes, int[] results, ScoreDoc[] hits)
    {
        AssertEquals(mes + " nr of hits", hits.Length, results.Length);
        for (int i = 0; i < results.Length; i++)
        {
            AssertEquals(mes + " doc nrs for hit " + i, results[i], hits[i].doc);
        }
    }

    /// <summary>
    /// Tests that two queries have an expected order of documents, and that the two queries have the
    /// same score values.
    /// </summary>
    public static void CheckHitsQuery(Query query, ScoreDoc[] hits1, ScoreDoc[] hits2, int[] results)
    {
        CheckDocIds("hits1", results, hits1);
        CheckDocIds("hits2", results, hits2);
        CheckEqual(query, hits1, hits2);
    }

    public static void CheckEqual(Query query, ScoreDoc[] hits1, ScoreDoc[] hits2)
    {
        float scoreTolerance = 1.0E-6F;
        if (hits1.Length != hits2.Length)
        {
            Fail("Unequal lengths: hits1=" + hits1.Length + ",hits2=" + hits2.Length);
        }

        for (int i = 0; i < hits1.Length; i++)
        {
            if (hits1[i].doc != hits2[i].doc)
            {
                Fail(("Hit " + i) + (" docnumbers don't match\n" + Hits2str(hits1, hits2, 0, 0)) + ("for query:" + query.ToString()));
            }

            if ((hits1[i].doc != hits2[i].doc) || Math.Abs(hits1[i].score - hits2[i].score) > scoreTolerance)
            {
                Fail(("Hit " + i) + (", doc nrs " + hits1[i].doc) + (" and " + hits2[i].doc) + ("\nunequal       : " + hits1[i].score) + ("\n           and: " + hits2[i].score) + ("\nfor query:" + query.ToString()));
            }
        }
    }

    public static string Hits2str(ScoreDoc[] hits1, ScoreDoc[] hits2, int start, int end)
    {
        StringBuilder sb = new StringBuilder();
        int len1 = hits1 == null ? 0 : hits1.Length;
        int len2 = hits2 == null ? 0 : hits2.Length;
        if (end <= 0)
        {
            end = Math.Max(len1, len2);
        }

        sb.Append("Hits length1=").Append(len1).Append("\tlength2=").Append(len2);
        sb.Append('\n');
        for (int i = start; i < end; i++)
        {
            sb.Append("hit=").Append(i).Append(':');
            if (i < len1)
            {
                sb.Append(" doc").Append(hits1[i].doc).Append('=').Append(hits1[i].score).Append(" shardIndex=").Append(hits1[i].shardIndex);
            }
            else
            {
                sb.Append("               ");
            }

            sb.Append(",\t");
            if (i < len2)
            {
                sb.Append(" doc").Append(hits2[i].doc).Append('=').Append(hits2[i].score).Append(" shardIndex=").Append(hits2[i].shardIndex);
            }

            sb.Append('\n');
        }

        return sb.ToString();
    }

    public static string TopdocsString(TopDocs docs, int start, int end)
    {
        StringBuilder sb = new StringBuilder();
        sb.Append("TopDocs totalHits=").Append(docs.totalHits).Append(" top=").Append(docs.scoreDocs.Length).Append('\n');
        if (end <= 0)
            end = docs.scoreDocs.Length;
        else
            end = Math.Min(end, docs.scoreDocs.Length);
        for (int i = start; i < end; i++)
        {
            sb.Append('\t');
            sb.Append(i);
            sb.Append(") doc=");
            sb.Append(docs.scoreDocs[i].doc);
            sb.Append("\tscore=");
            sb.Append(docs.scoreDocs[i].score);
            sb.Append('\n');
        }

        return sb.ToString();
    }

    /// <summary>
    /// Asserts that the explanation value for every document matching a query corresponds with the
    /// true score.
    /// </summary>
    /// <param name = "query">the query to test</param>
    /// <param name = "searcher">the searcher to test the query against</param>
    /// <param name = "defaultFieldName">used for displaying the query in assertion messages</param>
    /// <remarks>
    /// @seeExplanationAsserter
    /// @see#checkExplanations(Query, String, IndexSearcher, boolean) for a "deep" testing of the
    ///     explanation details.
    /// </remarks>
    public static void CheckExplanations(Query query, string defaultFieldName, IndexSearcher searcher)
    {
        CheckExplanations(query, defaultFieldName, searcher, false);
    }

    /// <summary>
    /// Asserts that the explanation value for every document matching a query corresponds with the
    /// true score. Optionally does "deep" testing of the explanation details.
    /// </summary>
    /// <param name = "query">the query to test</param>
    /// <param name = "searcher">the searcher to test the query against</param>
    /// <param name = "defaultFieldName">used for displaying the query in assertion messages</param>
    /// <param name = "deep">indicates whether a deep comparison of sub-Explanation details should be executed</param>
    /// <remarks>@seeExplanationAsserter</remarks>
    public static void CheckExplanations(Query query, string defaultFieldName, IndexSearcher searcher, bool deep)
    {
        searcher.Search(query, new AnonymousCollectorManager(query, defaultFieldName, searcher, deep));
    }

    private sealed class AnonymousCollectorManager : CollectorManager<ExplanationAsserter, DummyVoid>
    {
        private Query query;
        private string defaultFieldName;
        private IndexSearcher searcher;
        private bool deep;

        public AnonymousCollectorManager(Query query, string defaultFieldName, IndexSearcher searcher, bool deep)
        {
            this.query = query;
            this.defaultFieldName = defaultFieldName;
            this.searcher = searcher;
            this.deep = deep;
        }

        public ExplanationAsserter NewCollector()
        {
            return new ExplanationAsserter(query, defaultFieldName, searcher, deep);
        }

        public DummyVoid Reduce(ICollection<ExplanationAsserter> collectors)
        {
            return null;
        }
    }

    /// <summary>
    /// Asserts that the result of calling {@link Weight#matches(LeafReaderContext, int)} for every
    /// document matching a query returns a non-null {@link Matches}
    /// </summary>
    /// <param name = "query">the query to test</param>
    /// <param name = "searcher">the search to test against</param>
    public static void CheckMatches(Query query, IndexSearcher searcher)
    {
        searcher.Search(query, new AnonymousCollectorManager1(query, searcher));
    }

    private sealed class AnonymousCollectorManager1 : CollectorManager<MatchesAsserter, DummyVoid>
    {
        private Query query;
        private IndexSearcher searcher;

        public AnonymousCollectorManager1(Query query, IndexSearcher searcher)
        {
            this.query = query;
            this.searcher = searcher;
        }

        public MatchesAsserter NewCollector()
        {
            return new MatchesAsserter(query, searcher);
        }

        public DummyVoid Reduce(ICollection<MatchesAsserter> collectors)
        {
            return null;
        }
    }

    private static readonly Regex COMPUTED_FROM_PATTERN = new Regex(".*, computed as .* from:", RegexOptions.Compiled);
    /// <summary>
    /// Assert that an explanation has the expected score, and optionally that its sub-details
    /// max/sum/factor match to that score.
    /// </summary>
    /// <param name = "q">String representation of the query for assertion messages</param>
    /// <param name = "doc">Document ID for assertion messages</param>
    /// <param name = "score">Real score value of doc with query q</param>
    /// <param name = "deep">indicates whether a deep comparison of sub-Explanation details should be executed</param>
    /// <param name = "expl">The Explanation to match against score</param>
     // TODO: speed up this method to not be so slow
    public static void VerifyExplanation(string q, int doc, float score, bool deep, Explanation expl)
    {
        float value = expl.GetValue().FloatValue();
        // TODO: clean this up if we use junit 5 (the assert message is costly)
        try
        {
            AssertEquals(score, value, 0D);
        }
        catch (Exception _)
        {
            Fail(q + ": score(doc=" + doc + ")=" + score + " != explanationScore=" + value + " Explanation: " + expl);
        }

        if (!deep)
            return;
        Explanation[] detail = expl.GetDetails();
        // TODO: can we improve this entire method? it's really geared to work only with TF/IDF
        if (expl.GetDescription().EndsWith("computed from:", StringComparison.Ordinal))
        {
            // something more complicated.
            return;
        }

        string descr = expl.GetDescription().ToLowerCase(Locale.ROOT);
        if (descr.StartsWith("score based on ", StringComparison.Ordinal) && descr.Contains("child docs in range"))
        {
            AssertTrue("Child doc explanations are missing", detail.Length > 0);
        }

        if (detail.Length > 0 && expl.IsMatch())
        {
            if (detail.Length == 1 && COMPUTED_FROM_PATTERN.Matcher(descr).Matches() == false)
            {
                // simple containment, unless it's a freq of: (which lets a query explain how the freq is
                // calculated),
                // just verify contained expl has same score
                if (expl.GetDescription().EndsWith("with freq of:", StringComparison.Ordinal) == false && (score >= 0 || expl.GetDescription().EndsWith("times others of:", StringComparison.Ordinal) == false))
                {
                    VerifyExplanation(q, doc, score, deep, detail[0]);
                }
            }
            else
            {
                // explanation must either:
                // - end with one of: "product of:", "sum of:", "max of:", or
                // - have "max plus <x> times others" (where <x> is float).
                float x = 0;
                bool productOf = descr.EndsWith("product of:", StringComparison.Ordinal);
                bool sumOf = descr.EndsWith("sum of:", StringComparison.Ordinal);
                bool maxOf = descr.EndsWith("max of:", StringComparison.Ordinal);
                bool computedOf = descr.IndexOf("computed as", StringComparison.Ordinal) > 0 && COMPUTED_FROM_PATTERN.Matcher(descr).Matches();
                bool maxTimesOthers = false;
                if (!(productOf || sumOf || maxOf || computedOf))
                {
                    // maybe 'max plus x times others'
                    int k1 = descr.IndexOf("max plus ", StringComparison.Ordinal);
                    if (k1 >= 0)
                    {
                        k1 += "max plus ".Length;
                        int k2 = descr.IndexOf(' ', k1);
                        try
                        {
                            x = float.Parse(descr.SubstringFromTo(k1, k2).Trim());
                            if (descr.Substring(k2).Trim().Equals("times others of:"))
                            {
                                maxTimesOthers = true;
                            }
                        }
                        catch (NumberFormatException _)
                        {
                        }
                    }
                }

                // TODO: this is a TERRIBLE assertion!!!!
                if (false == (productOf || sumOf || maxOf || computedOf || maxTimesOthers))
                {
                    Fail(q + ": multi valued explanation description=\"" + descr + "\" must be 'max of plus x times others', 'computed as x from:' or end with 'product of'" + " or 'sum of:' or 'max of:' - " + expl);
                }

                double sum = 0;
                float product = 1;
                float max = float.NegativeInfinity;
                double maxError = 0;
                for (int i = 0; i < detail.Length; i++)
                {
                    float dval = detail[i].GetValue().FloatValue();
                    VerifyExplanation(q, doc, dval, deep, detail[i]);
                    product *= dval;
                    sum += dval;
                    max = Math.Max(max, dval);
                    if (sumOf)
                    {
                        // "sum of" is used by BooleanQuery. Making it accurate is not
                        // easy since ReqOptSumScorer casts some intermediate
                        // contributions to the score to a float before doing another sum.
                        // So we introduce some (reasonable) leniency.
                        // TODO: remove this leniency
                        maxError += MathUtils.Ulp(dval) * 2;
                    }
                }

                float combined;
                if (productOf)
                {
                    combined = product;
                }
                else if (sumOf)
                {
                    combined = (float)(sum);
                }
                else if (maxOf)
                {
                    combined = max;
                }
                else if (maxTimesOthers)
                {
                    combined = (float)((max + x * (sum - max)));
                }
                else
                {
                    AssertTrue("should never get here!", computedOf);
                    combined = value;
                }

                // TODO: clean this up if we use junit 5 (the assert message is costly)
                try
                {
                    AssertEquals(combined, value, maxError);
                }
                catch (Exception _)
                {
                    Fail(q + ": actual subDetails combined==" + combined + " != value=" + value + " Explanation: " + expl);
                }
            }
        }
    }

    /// <summary>
    /// an IndexSearcher that implicitly checks hte explanation of every match whenever it executes a
    /// search.
    /// </summary>
    /// <remarks>@seeExplanationAsserter</remarks>
    public class ExplanationAssertingSearcher : IndexSearcher
    {
        public ExplanationAssertingSearcher(IndexReader r) : base(r)
        {
        }

        protected virtual void CheckExplanations(Query q)
        {
            base.Search(q, new AnonymousCollectorManager2(q, this));
        }

        private sealed class AnonymousCollectorManager2 : CollectorManager<ExplanationAsserter, DummyVoid>
        {
            private Query q;
            private ExplanationAssertingSearcher pclass;

            public AnonymousCollectorManager2(Query q, ExplanationAssertingSearcher pclass)
            {
                this.q = q;
                this.pclass = pclass;
            }

            public ExplanationAsserter NewCollector()
            {
                return new ExplanationAsserter(q, null, pclass);
            }

            public DummyVoid Reduce(ICollection<ExplanationAsserter> collectors)
            {
                return null;
            }
        }

        public override TopFieldDocs Search(Query query, int n, Sort sort)
        {
            CheckExplanations(query);
            return base.Search(query, n, sort);
        }

        public override void Search(Query query, Collector collector)
        {
            CheckExplanations(query);
            base.Search(query, collector);
        }

        public override T Search<C, T>(Query query, CollectorManager<C, T> collectorManager)
            //where C : Collector
        {
            CheckExplanations(query);
            return base.Search(query, collectorManager);
        }

        public override TopDocs Search(Query query, int n)
        {
            CheckExplanations(query);
            return base.Search(query, n);
        }
    }

    /// <summary>
    /// Asserts that the score explanation for every document matching a query corresponds with the
    /// true score.
    /// 
    /// <p>NOTE: this HitCollector should only be used with the Query and Searcher specified at when it
    /// is constructed.
    /// </summary>
    /// <remarks>@seeCheckHits#verifyExplanation</remarks>
    public class ExplanationAsserter : SimpleCollector
    {
        internal Query q;
        internal IndexSearcher s;
        internal string d;
        internal bool deep;
        internal Scorable scorer;
        private int @base = 0;
        /// <summary>
        /// Constructs an instance which does shallow tests on the Explanation
        /// </summary>
        public ExplanationAsserter(Query q, string defaultFieldName, IndexSearcher s) : this(q, defaultFieldName, s, false)
        {
        }

        public ExplanationAsserter(Query q, string defaultFieldName, IndexSearcher s, bool deep)
        {
            this.q = q;
            this.s = s;
            this.d = q.ToString(defaultFieldName);
            this.deep = deep;
        }

        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public override void Collect(int doc)
        {
            Explanation exp = null;
            doc = doc + @base;
            try
            {
                exp = s.Explain(q, doc);
            }
            catch (System.IO.IOException e)
            {
                throw new Exception("exception in hitcollector of [[" + d + "]] for #" + doc, e);
            }

            AssertNotNull("Explanation of [[" + d + "]] for #" + doc + " is null", exp);
            VerifyExplanation(d, doc, scorer.Score(), deep, exp);
            AssertTrue("Explanation of [[" + d + "]] for #" + doc + " does not indicate match: " + exp.ToString(), exp.IsMatch());
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            @base = context.docBase;
        }

        public override ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE;
        }
    }

    /// <summary>
    /// Asserts that the {@link Matches} from a query is non-null whenever the document its created for
    /// is a hit.
    /// 
    /// <p>Also checks that the previous non-matching document has a {@code null} {@link Matches}
    /// </summary>
    public class MatchesAsserter : SimpleCollector
    {
        private readonly Weight weight;
        private LeafReaderContext context;
        internal int lastCheckedDoc = -1;
        // with intra-segment concurrency, we may start from a doc id that isn't -1. We need to make
        // sure that we don't go outside of the bounds of the current slice, meaning -1 can't be
        // reliably used to signal that we are collecting the first doc for a given segment partition.
        internal bool collectedOnce = false;
        public MatchesAsserter(Query query, IndexSearcher searcher)
        {
            this.weight = searcher.CreateWeight(searcher.Rewrite(query), Lucene.Search.ScoreMode.COMPLETE_NO_SCORES, 1);
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            this.context = context;
            this.lastCheckedDoc = -1;
        }

        public override void Collect(int doc)
        {
            Matches matches = this.weight.Matches(context, doc);
            AssertNotNull("Unexpected null Matches object in doc" + doc + " for query " + this.weight.GetQuery(), matches);
            if (collectedOnce && lastCheckedDoc != doc - 1)
            {
                AssertNull("Unexpected non-null Matches object in non-matching doc" + doc + " for query " + this.weight.GetQuery(), this.weight.Matches(context, doc - 1));
            }

            collectedOnce = true;
            lastCheckedDoc = doc;
        }

        public override ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE_NO_SCORES;
        }
    }

    public static void CheckTopScores(Random random, Query query, IndexSearcher searcher)
    {
        // Check it computed the top hits correctly
        DoCheckTopScores(query, searcher, 1);
        DoCheckTopScores(query, searcher, 10);
        // Now check that the exposed max scores and block boundaries are valid
        DoCheckMaxScores(random, query, searcher);
    }

    private static void DoCheckTopScores(Query query, IndexSearcher searcher, int numHits)
    {
        TopScoreDocCollectorManager complete = new TopScoreDocCollectorManager(numHits, null, int.MaxValue); // COMPLETE
        TopScoreDocCollectorManager topScores = new TopScoreDocCollectorManager(numHits, null, 1); // TOP_SCORES
        TopDocs completeTopDocs = searcher.Search(query, complete);
        TopDocs topScoresTopDocs = searcher.Search(query, topScores);
        CheckEqual(query, completeTopDocs.scoreDocs, topScoresTopDocs.scoreDocs);
    }

    private static void DoCheckMaxScores(Random random, Query query, IndexSearcher searcher)
    {
        query = searcher.Rewrite(query);
        Weight w1 = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1);
        Weight w2 = searcher.CreateWeight(query, ScoreMode.TOP_SCORES, 1);
        // Check boundaries and max scores when iterating all matches
        foreach (LeafReaderContext ctx in searcher.GetIndexReader().Leaves())
        {
            Scorer s1 = w1.Scorer(ctx);
            ScorerSupplier ss2 = w2.ScorerSupplier(ctx);
            Scorer s2;
            if (ss2 == null)
            {
                s2 = null;
            }
            else
            {
                // We'll call setMinCompetitiveScore on s2
                ss2.SetTopLevelScoringClause();
                s2 = ss2[long.MaxValue];
            }

            if (s1 == null)
            {
                AssertTrue(s2 == null || s2.GetEnumerator().NextDoc() == DocIdSetIterator.NO_MORE_DOCS);
                continue;
            }

            if (s2 == null)
            {
                AssertTrue(s1.GetEnumerator().NextDoc() == DocIdSetIterator.NO_MORE_DOCS);
                continue;
            }

            TwoPhaseIterator twoPhase1 = s1.TwoPhaseIterator();
            TwoPhaseIterator twoPhase2 = s2.TwoPhaseIterator();
            DocIdSetIterator approx1 = twoPhase1 == null ? s1.GetEnumerator() : twoPhase1.Approximation();
            DocIdSetIterator approx2 = twoPhase2 == null ? s2.GetEnumerator() : twoPhase2.Approximation();
            int upTo = -1;
            float maxScore = 0;
            float minScore = 0;
            for (int doc2 = approx2.NextDoc();; doc2 = approx2.NextDoc())
            {
                int doc1;
                for (doc1 = approx1.NextDoc(); doc1 < doc2; doc1 = approx1.NextDoc())
                {
                    if (twoPhase1 == null || twoPhase1.Matches())
                    {
                        AssertTrue(s1.Score() < minScore);
                    }
                }

                AssertEquals(doc1, doc2);
                if (doc2 == DocIdSetIterator.NO_MORE_DOCS)
                {
                    break;
                }

                if (doc2 > upTo)
                {
                    upTo = s2.AdvanceShallow(doc2);
                    AssertTrue(upTo >= doc2);
                    maxScore = s2.GetMaxScore(upTo);
                }

                if (twoPhase2 == null || twoPhase2.Matches())
                {
                    AssertTrue(twoPhase1 == null || twoPhase1.Matches());
                    float score = s2.Score();
                    AssertEquals(s1.Score(), score, 0);
                    AssertTrue(score + " > " + maxScore + " up to " + upTo, score <= maxScore);
                    if (score >= minScore && random.NextInt(10) == 0)
                    {
                        // On some scorers, changing the min score changes the way that docs are iterated
                        minScore = score;
                        s2.SetMinCompetitiveScore(minScore);
                    }
                }
            }
        }

        // Now check advancing
        foreach (LeafReaderContext ctx in searcher.GetIndexReader().Leaves())
        {
            Scorer s1 = w1.Scorer(ctx);
            ScorerSupplier ss2 = w2.ScorerSupplier(ctx);
            Scorer s2;
            if (ss2 == null)
            {
                s2 = null;
            }
            else
            {
                // We'll call setMinCompetitiveScore on s2
                ss2.SetTopLevelScoringClause();
                s2 = ss2[long.MaxValue];
            }

            if (s1 == null)
            {
                AssertTrue(s2 == null || s2.GetEnumerator().NextDoc() == DocIdSetIterator.NO_MORE_DOCS);
                continue;
            }

            if (s2 == null)
            {
                AssertTrue(s1.GetEnumerator().NextDoc() == DocIdSetIterator.NO_MORE_DOCS);
                continue;
            }

            TwoPhaseIterator twoPhase1 = s1.TwoPhaseIterator();
            TwoPhaseIterator twoPhase2 = s2.TwoPhaseIterator();
            DocIdSetIterator approx1 = twoPhase1 == null ? s1.GetEnumerator() : twoPhase1.Approximation();
            DocIdSetIterator approx2 = twoPhase2 == null ? s2.GetEnumerator() : twoPhase2.Approximation();
            int upTo = -1;
            float minScore = 0;
            float maxScore = 0;
            while (true)
            {
                int doc2 = s2.DocID();
                bool advance;
                int target;
                if (random.NextBoolean())
                {
                    advance = false;
                    target = doc2 + 1;
                }
                else
                {
                    advance = true;
                    int delta = Math.Min(1 + random.NextInt(512), DocIdSetIterator.NO_MORE_DOCS - doc2);
                    target = s2.DocID() + delta;
                }

                if (target > upTo && random.NextBoolean())
                {
                    int delta = Math.Min(random.NextInt(512), DocIdSetIterator.NO_MORE_DOCS - target);
                    upTo = target + delta;
                    int m = s2.AdvanceShallow(target);
                    AssertTrue(m >= target);
                    maxScore = s2.GetMaxScore(upTo);
                }

                if (advance)
                {
                    doc2 = approx2.Advance(target);
                }
                else
                {
                    doc2 = approx2.NextDoc();
                }

                int doc1;
                for (doc1 = approx1.Advance(target); doc1 < doc2; doc1 = approx1.NextDoc())
                {
                    if (twoPhase1 == null || twoPhase1.Matches())
                    {
                        AssertTrue(s1.Score() < minScore);
                    }
                }

                AssertEquals(doc1, doc2);
                if (doc2 == DocIdSetIterator.NO_MORE_DOCS)
                {
                    break;
                }

                if (twoPhase2 == null || twoPhase2.Matches())
                {
                    AssertTrue(twoPhase1 == null || twoPhase1.Matches());
                    float score = s2.Score();
                    AssertEquals(s1.Score(), score, 0);
                    if (doc2 > upTo)
                    {
                        upTo = s2.AdvanceShallow(doc2);
                        AssertTrue(upTo >= doc2);
                        maxScore = s2.GetMaxScore(upTo);
                    }

                    AssertTrue(score <= maxScore);
                    if (score >= minScore && random.NextInt(10) == 0)
                    {
                        // On some scorers, changing the min score changes the way that docs are iterated
                        minScore = score;
                        s2.SetMinCompetitiveScore(minScore);
                    }
                }
            }
        }
    }
}