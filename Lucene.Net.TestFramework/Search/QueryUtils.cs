using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Tests.Search;
public class QueryUtils
{
    /// <summary>
    /// Check the types of things query objects should be able to do.
    /// </summary>
    public static void Check(Query q)
    {
        CheckHashEquals(q);
    }

    /// <summary>
    /// check very basic hashCode and equals
    /// </summary>
    public static void CheckHashEquals(Query q)
    {
        CheckEqual(q, q);
        // test that a class check is done so that no exception is thrown
        // in the implementation of equals()
        Query whacky = new AnonymousQuery();
        CheckUnequal(q, whacky);
        // null test
        AssertFalse(q.Equals(null));
    }

    private sealed class AnonymousQuery : Query
    {
        public override string ToString(string field)
        {
            return "My Whacky Query";
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override bool Equals(object o)
        {
            return o == this;
        }

        public override int GetHashCode()
        {
            return System.IdentityHashCode(this);
        }
    }

    public static void CheckEqual(Query q1, Query q2)
    {
        AssertEquals(q1, q2);
        AssertEquals(q1.GetHashCode(), q2.GetHashCode());
    }

    public static void CheckUnequal(Query q1, Query q2)
    {
        AssertFalse(q1 + " equal to " + q2, q1.Equals(q2));
        AssertFalse(q2 + " equal to " + q1, q2.Equals(q1));
    }

    /// <summary>
    /// deep check that explanations of a query 'score' correctly
    /// </summary>
    public static void CheckExplanations(Query q, IndexSearcher s)
    {
        CheckHits.CheckExplanations(q, null, s, true);
    }

    /// <summary>
    /// Various query sanity checks on a searcher, some checks are only done for instanceof
    /// IndexSearcher.
    /// </summary>
    /// <remarks>
    /// @see#check(Query)
    /// @see#checkFirstSkipTo
    /// @see#checkSkipTo
    /// @see#checkExplanations
    /// @see#checkEqual
    /// @seeCheckHits#checkMatches(Query, IndexSearcher)
    /// </remarks>
    public static void Check(Random random, Query q1, IndexSearcher s)
    {
        Check(random, q1, s, true);
    }

    public static void Check(Random random, Query q1, IndexSearcher s, bool wrap)
    {
        try
        {
            Check(q1);
            if (s != null)
            {
                CheckFirstSkipTo(q1, s);
                CheckSkipTo(q1, s);
                CheckBulkScorerSkipTo(random, q1, s);
                CheckCount(q1, s);
                if (wrap)
                {
                    Check(random, q1, WrapUnderlyingReader(random, s, -1), false);
                    Check(random, q1, WrapUnderlyingReader(random, s, 0), false);
                    Check(random, q1, WrapUnderlyingReader(random, s, +1), false);
                }

                CheckExplanations(q1, s);
                CheckHits.CheckMatches(q1, s);
            }
        }
        catch (System.IO.IOException e)
        {
            throw new Exception(e);
        }
    }

    /// <summary>
    /// Given an IndexSearcher, returns a new IndexSearcher whose IndexReader is a MultiReader
    /// containing the Reader of the original IndexSearcher, as well as several "empty" IndexReaders --
    /// some of which will have deleted documents in them. This new IndexSearcher should behave exactly
    /// the same as the original IndexSearcher.
    /// </summary>
    /// <param name = "s">the searcher to wrap</param>
    /// <param name = "edge">if negative, s will be the first sub; if 0, s will be in the middle, if positive s
    ///     will be the last sub</param>
    public static IndexSearcher WrapUnderlyingReader(Random random, IndexSearcher s, int edge)
    {
        IndexReader r = s.GetIndexReader();
        // we can't put deleted docs before the nested reader, because
        // it will throw off the docIds
        IndexReader[] readers = new IndexReader[]
        {
            edge < 0 ? r : new MultiReader(),
            new MultiReader(),
            new MultiReader(edge < 0 ? EmptyReader(4) : new MultiReader(), new MultiReader(), 0 == edge ? r : new MultiReader()),
            0 < edge ? new MultiReader() : EmptyReader(7),
            new MultiReader(),
            new MultiReader(0 < edge ? new MultiReader() : EmptyReader(5), new MultiReader(), 0 < edge ? r : new MultiReader())
        };
        IndexSearcher @out = LuceneTestCase.NewSearcher(new MultiReader(readers));
        @out.SetSimilarity(s.GetSimilarity());
        return @out;
    }

    private static IndexReader EmptyReader(int maxDoc)
    {
        return new AnonymousLeafReader(maxDoc);
    }

    private sealed class AnonymousStoredFields : StoredFields
    {
        public override void Document(int docID, StoredFieldVisitor visitor)
        {
        }
    }

    private sealed class AnonymousLeafReader : LeafReader
    {
        public override Terms Terms(string field)
        {
            return null;
        }

        public override NumericDocValues GetNumericDocValues(string field)
        {
            return null;
        }

        public override BinaryDocValues GetBinaryDocValues(string field)
        {
            return null;
        }

        public override SortedDocValues GetSortedDocValues(string field)
        {
            return null;
        }

        public override SortedNumericDocValues GetSortedNumericDocValues(string field)
        {
            return null;
        }

        public override SortedSetDocValues GetSortedSetDocValues(string field)
        {
            return null;
        }

        public override NumericDocValues GetNormValues(string field)
        {
            return null;
        }

        public override DocValuesSkipper GetDocValuesSkipper(string field)
        {
            return null;
        }

        public override FloatVectorValues GetFloatVectorValues(string field)
        {
            return null;
        }

        public override ByteVectorValues GetByteVectorValues(string field)
        {
            return null;
        }

        public override void SearchNearestVectors(string field, float[] target, KnnCollector knnCollector, Bits acceptDocs)
        {
        }

        public override void SearchNearestVectors(string field, byte[] target, KnnCollector knnCollector, Bits acceptDocs)
        {
        }

        public override FieldInfos GetFieldInfos()
        {
            return FieldInfos.EMPTY;
        }

        internal readonly Bits liveDocs = new Bits.MatchNoBits(maxDoc);
        public override Bits GetLiveDocs()
        {
            return liveDocs;
        }

        public override PointValues GetPointValues(string fieldName)
        {
            return null;
        }

        public override void CheckIntegrity()
        {
        }

        public override TermVectors TermVectors()
        {
            return TermVectors.EMPTY;
        }

        public override int NumDocs()
        {
            return 0;
        }

        public override int MaxDoc()
        {
            return maxDoc;
        }

        public override StoredFields StoredFields()
        {
            return new AnonymousStoredFields();
        }

        protected override void DoClose()
        {
        }

        public override LeafMetaData GetMetaData()
        {
            return new LeafMetaData(Version.LATEST.major, Version.LATEST, null, false);
        }

        public override CacheHelper GetCoreCacheHelper()
        {
            return null;
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return null;
        }

        private readonly int maxDoc;
        public AnonymousLeafReader(int maxDoc)
        {
            this.maxDoc = maxDoc;
        }
    }

    /// <summary>
    /// alternate scorer advance(),advance(),next(),next(),advance(),advance(), etc and ensure a
    /// hitcollector receives same docs and scores
    /// </summary>
    public static void CheckSkipTo(Query q, IndexSearcher s)
    {
        // System.out.println("Checking "+q);
        IList<LeafReaderContext> readerContextArray = s.GetTopReaderContext().Leaves();
        int skip_op = 0;
        int next_op = 1;
        int[][] orders = new[]
        {
            new[]
            {
                next_op
            },
            new[]
            {
                skip_op
            },
            new[]
            {
                skip_op,
                next_op
            },
            new[]
            {
                next_op,
                skip_op
            },
            new[]
            {
                skip_op,
                skip_op,
                next_op,
                next_op
            },
            new[]
            {
                next_op,
                next_op,
                skip_op,
                skip_op
            },
            new[]
            {
                skip_op,
                skip_op,
                skip_op,
                next_op,
                next_op
            }
        };
        for (int k = 0; k < orders.Length; k++)
        {
            int[] order = orders[k];
            // System.out.print("Order:");for (int i = 0; i < order.length; i++)
            // System.out.print(order[i]==skip_op ? " skip()":" next()");
            // System.out.println();
            int[] opidx = new[]
            {
                0
            };
            int[] lastDoc = new[]
            {
                -1
            };
            float maxDiff = 1E-05F;
            LeafReader[] lastReader = new[]
            {
                null
            };
            s.Search(q, new AnonymousSimpleCollector());
            if (lastReader[0] != null)
            {
                // confirm that skipping beyond the last doc, on the
                // previous reader, hits NO_MORE_DOCS
                LeafReader previousReader = lastReader[0];
                IndexSearcher indexSearcher = LuceneTestCase.NewSearcher(previousReader, false);
                indexSearcher.SetSimilarity(s.GetSimilarity());
                Query rewritten = indexSearcher.Rewrite(q);
                Weight w = indexSearcher.CreateWeight(rewritten, ScoreMode.COMPLETE, 1);
                LeafReaderContext ctx = previousReader.GetContext();
                Scorer scorer = w.Scorer(ctx);
                if (scorer != null)
                {
                    DocIdSetIterator iterator = scorer.GetEnumerator();
                    bool more = false;
                    Bits liveDocs = lastReader[0].GetLiveDocs();
                    for (int d = iterator.Advance(lastDoc[0] + 1); d != DocIdSetIterator.NO_MORE_DOCS; d = iterator.NextDoc())
                    {
                        if (liveDocs == null || liveDocs[d])
                        {
                            more = true;
                            break;
                        }
                    }

                    AssertFalse("query's last doc was " + lastDoc[0] + " but advance(" + (lastDoc[0] + 1) + ") got to " + scorer.DocID(), more);
                }
            }
        }
    }

    private sealed class AnonymousSimpleCollector : SimpleCollector
    {
        private Scorable sc;
        private Scorer scorer;
        private DocIdSetIterator iterator;
        private int leafPtr;
        public override void SetScorer(Scorable scorer)
        {
            this.sc = scorer;
        }

        public override void Collect(int doc)
        {
            float score = sc.Score();
            lastDoc[0] = doc;
            try
            {
                if (scorer == null)
                {
                    Query rewritten = s.Rewrite(q);
                    Weight w = s.CreateWeight(rewritten, ScoreMode.COMPLETE, 1);
                    LeafReaderContext context = readerContextArray[leafPtr];
                    scorer = w.Scorer(context);
                    iterator = scorer.GetEnumerator();
                }

                int op = order[(opidx[0]++) % order.length];
                // System.out.println(op==skip_op ?
                // "skip("+(sdoc[0]+1)+")":"next()");
                bool more = op == skip_op ? iterator.Advance(scorer.DocID() + 1) != DocIdSetIterator.NO_MORE_DOCS : iterator.NextDoc() != DocIdSetIterator.NO_MORE_DOCS;
                int scorerDoc = scorer.DocID();
                float scorerScore = scorer.Score();
                float scorerScore2 = scorer.Score();
                float scoreDiff = Math.Abs(score - scorerScore);
                float scorerDiff = Math.Abs(scorerScore2 - scorerScore);
                bool success = false;
                try
                {
                    AssertTrue(more);
                    AssertEquals("scorerDoc=" + scorerDoc + ",doc=" + doc, scorerDoc, doc);
                    AssertTrue("score=" + score + ", scorerScore=" + scorerScore, scoreDiff <= maxDiff);
                    AssertTrue("scorerScorer=" + scorerScore + ", scorerScore2=" + scorerScore2, scorerDiff <= maxDiff);
                    success = true;
                }
                finally
                {
                    if (!success)
                    {
                        if (LuceneTestCase.VERBOSE)
                        {
                            StringBuilder sbord = new StringBuilder();
                            for (int i = 0; i < order.length; i++)
                            {
                                sbord.Append(order[i] == skip_op ? " skip()" : " next()");
                            }

                            System.@out.Println("ERROR matching docs:" + "\n\t" + (doc != scorerDoc ? "--> " : "") + "doc=" + doc + ", scorerDoc=" + scorerDoc + "\n\t" + (!more ? "--> " : "") + "tscorer.more=" + more + "\n\t" + (scoreDiff > maxDiff ? "--> " : "") + "scorerScore=" + scorerScore + " scoreDiff=" + scoreDiff + " maxDiff=" + maxDiff + "\n\t" + (scorerDiff > maxDiff ? "--> " : "") + "scorerScore2=" + scorerScore2 + " scorerDiff=" + scorerDiff + "\n\thitCollector.doc=" + doc + " score=" + score + "\n\t Scorer=" + scorer + "\n\t Query=" + q + "  " + q.GetType().GetName() + "\n\t Searcher=" + s + "\n\t Order=" + sbord + "\n\t Op=" + (op == skip_op ? " skip()" : " next()"));
                        }
                    }
                }
            }
            catch (System.IO.IOException e)
            {
                throw new Exception(e);
            }
        }

        public override ScoreMode ScoreMode()
        {
            return ScoreMode.COMPLETE;
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            // confirm that skipping beyond the last doc, on the
            // previous reader, hits NO_MORE_DOCS
            if (lastReader[0] != null)
            {
                LeafReader previousReader = lastReader[0];
                IndexSearcher indexSearcher = LuceneTestCase.NewSearcher(previousReader, false);
                indexSearcher.SetSimilarity(s.GetSimilarity());
                Query rewritten = indexSearcher.Rewrite(q);
                Weight w = indexSearcher.CreateWeight(rewritten, ScoreMode.COMPLETE, 1);
                LeafReaderContext ctx = (LeafReaderContext)(indexSearcher.GetTopReaderContext());
                Scorer scorer = w.Scorer(ctx);
                if (scorer != null)
                {
                    DocIdSetIterator iterator = scorer.GetEnumerator();
                    bool more = false;
                    Bits liveDocs = context.Reader().GetLiveDocs();
                    for (int d = iterator.Advance(lastDoc[0] + 1); d != DocIdSetIterator.NO_MORE_DOCS; d = iterator.NextDoc())
                    {
                        if (liveDocs == null || liveDocs[d])
                        {
                            more = true;
                            break;
                        }
                    }

                    DummyAssert.AssertFalse("query's last doc was " + lastDoc[0] + " but advance(" + (lastDoc[0] + 1) + ") got to " + scorer.DocID(), more);
                }

                leafPtr++;
            }

            lastReader[0] = context.Reader();
            if (!(readerContextArray[leafPtr].Reader() == context.Reader()))
                Debug.Fail("readerContextArray[leafPtr].Reader()==context.Reader()");
            this.scorer = null;
            lastDoc[0] = -1;
        }
    }

    /// <summary>
    /// check that first skip on just created scorers always goes to the right doc
    /// </summary>
    public static void CheckFirstSkipTo(Query q, IndexSearcher s)
    {
        // System.out.println("checkFirstSkipTo: "+q);
        float maxDiff = 0.001F;
        int[] lastDoc = new[]
        {
            -1
        };
        LeafReader[] lastReader = new[]
        {
            null
        };
        IList<LeafReaderContext> context = s.GetTopReaderContext().Leaves();
        Query rewritten = s.Rewrite(q);
        s.Search(q, new AnonymousSimpleCollector1());
        if (lastReader[0] != null)
        {
            // confirm that skipping beyond the last doc, on the
            // previous reader, hits NO_MORE_DOCS
            LeafReader previousReader = lastReader[0];
            IndexSearcher indexSearcher = LuceneTestCase.NewSearcher(previousReader, false);
            indexSearcher.SetSimilarity(s.GetSimilarity());
            Weight w = indexSearcher.CreateWeight(rewritten, ScoreMode.COMPLETE, 1);
            Scorer scorer = w.Scorer((LeafReaderContext)(indexSearcher.GetTopReaderContext()));
            if (scorer != null)
            {
                DocIdSetIterator iterator = scorer.GetEnumerator();
                bool more = false;
                Bits liveDocs = lastReader[0].GetLiveDocs();
                for (int d = iterator.Advance(lastDoc[0] + 1); d != DocIdSetIterator.NO_MORE_DOCS; d = iterator.NextDoc())
                {
                    if (liveDocs == null || liveDocs[d])
                    {
                        more = true;
                        break;
                    }
                }

                AssertFalse("query's last doc was " + lastDoc[0] + " but advance(" + (lastDoc[0] + 1) + ") got to " + scorer.DocID(), more);
            }
        }
    }

    private sealed class AnonymousSimpleCollector1 : SimpleCollector
    {
        private readonly Weight w = s.CreateWeight(rewritten, ScoreMode.COMPLETE, 1);
        private Scorable scorer;
        private int leafPtr;
        private long intervalTimes32 = 1 * 32;
        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public override void Collect(int doc)
        {
            float score = scorer.Score();
            try
            {
                // The intervalTimes32 trick helps contain the runtime of this check: first we check
                // every single doc in the interval, then after 32 docs we check every 2 docs, etc.
                for (int i = lastDoc[0] + 1; i <= doc; i += intervalTimes32++ / 1024)
                {
                    ScorerSupplier supplier = w.ScorerSupplier(context[leafPtr]);
                    // only checking one doc, so leadCost = 1
                    Scorer scorer = supplier[1];
                    AssertTrue("query collected " + doc + " but advance(" + i + ") says no more docs!", scorer.GetEnumerator().Advance(i) != DocIdSetIterator.NO_MORE_DOCS);
                    AssertEquals("query collected " + doc + " but advance(" + i + ") got to " + scorer.DocID(), doc, scorer.DocID());
                    float advanceScore = scorer.Score();
                    AssertEquals("unstable advance(" + i + ") score!", advanceScore, scorer.Score(), maxDiff);
                    AssertEquals("query assigned doc " + doc + " a score of <" + score + "> but advance(" + i + ") has <" + advanceScore + ">!", score, advanceScore, maxDiff);
                }

                lastDoc[0] = doc;
            }
            catch (System.IO.IOException e)
            {
                throw new Exception(e);
            }
        }

        public override ScoreMode ScoreMode()
        {
            return ScoreMode.COMPLETE;
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            // confirm that skipping beyond the last doc, on the
            // previous reader, hits NO_MORE_DOCS
            if (lastReader[0] != null)
            {
                LeafReader previousReader = lastReader[0];
                IndexSearcher indexSearcher = LuceneTestCase.NewSearcher(previousReader, false);
                indexSearcher.SetSimilarity(s.GetSimilarity());
                Weight w = indexSearcher.CreateWeight(rewritten, ScoreMode.COMPLETE, 1);
                Scorer scorer = w.Scorer((LeafReaderContext)(indexSearcher.GetTopReaderContext()));
                if (scorer != null)
                {
                    DocIdSetIterator iterator = scorer.GetEnumerator();
                    bool more = false;
                    Bits liveDocs = context.Reader().GetLiveDocs();
                    for (int d = iterator.Advance(lastDoc[0] + 1); d != DocIdSetIterator.NO_MORE_DOCS; d = iterator.NextDoc())
                    {
                        if (liveDocs == null || liveDocs[d])
                        {
                            more = true;
                            break;
                        }
                    }

                    AssertFalse("query's last doc was " + lastDoc[0] + " but advance(" + (lastDoc[0] + 1) + ") got to " + scorer.DocID(), more);
                }

                leafPtr++;
            }

            lastReader[0] = context.Reader();
            lastDoc[0] = -1;
        }
    }

    /// <summary>
    /// Check that the scorer and bulk scorer advance consistently.
    /// </summary>
    public static void CheckBulkScorerSkipTo(Random r, Query query, IndexSearcher searcher)
    {
        query = searcher.Rewrite(query);
        Weight weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1);
        foreach (LeafReaderContext context in searcher.GetIndexReader().Leaves())
        {
            Scorer scorer;
            ScorerSupplier scorerSupplier = weight.ScorerSupplier(context);
            if (scorerSupplier == null)
            {
                scorer = null;
            }
            else
            {
                // For IndexOrDocValuesQuey, the bulk scorer will use the indexed structure query
                // and the scorer with a lead cost of 0 will use the doc values query.
                scorer = scorerSupplier[0];
            }

            BulkScorer bulkScorer = weight.BulkScorer(context);
            if (scorer == null && bulkScorer == null)
            {
                continue;
            }
            else if (bulkScorer == null)
            {
                // ensure scorer is exhausted (it just didnt return null)
                if (!(scorer.GetEnumerator().NextDoc() == DocIdSetIterator.NO_MORE_DOCS))
                    Debug.Fail("scorer.GetEnumerator().NextDoc()==DocIdSetIterator.NO_MORE_DOCS");
                continue;
            }

            DocIdSetIterator iterator = scorer.GetEnumerator();
            int upTo = 0;
            while (true)
            {
                int min = upTo + r.NextInt(5);
                int max = min + 1 + r.NextInt(r.NextBoolean() ? 10 : 5000);
                if (scorer.DocID() < min)
                {
                    iterator.Advance(min);
                }

                int next = bulkScorer.Score(new AnonymousLeafCollector(), null, min, max);
                if (!(max <= next))
                    Debug.Fail("max<=next");
                if (!(next <= scorer.DocID()))
                    Debug.Fail("next<=scorer.DocID()");
                upTo = max;
                if (scorer.DocID() == DocIdSetIterator.NO_MORE_DOCS)
                {
                    bulkScorer.Score(new AnonymousLeafCollector1(), null, upTo, DocIdSetIterator.NO_MORE_DOCS);
                    break;
                }
            }
        }
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        internal Scorable scorer2;
        public void SetScorer(Scorable scorer)
        {
            this.scorer2 = scorer;
        }

        public void Collect(int doc)
        {
            if (!(doc >= min))
                Debug.Fail("doc>=min");
            if (!(doc < max))
                Debug.Fail("doc<max");
            AssertEquals(scorer.DocID(), doc);
            AssertEquals(scorer.Score(), scorer2.Score(), 0.01F);
            iterator.NextDoc();
        }
    }

    private sealed class AnonymousLeafCollector1 : LeafCollector
    {
        public void SetScorer(Scorable scorer)
        {
        }

        public void Collect(int doc)
        {
            // no more matches
            if (!(false))
                Debug.Fail("false");
        }
    }

    /// <summary>
    /// Check that counting hits through {@link DocIdStream#count()} yield the same result as counting
    /// naively.
    /// </summary>
    public static void CheckCount(Query query, IndexSearcher searcher)
    {
        query = searcher.Rewrite(query);
        Weight weight = searcher.CreateWeight(query, ScoreMode.COMPLETE_NO_SCORES, 1);
        foreach (LeafReaderContext context in searcher.GetIndexReader().Leaves())
        {
            BulkScorer scorer = weight.BulkScorer(context);
            if (scorer == null)
            {
                continue;
            }

            int[] expectedCount = new[]
            {
                0
            };
            bool[] docIdStream = new[]
            {
                false
            };
            scorer.Score(new AnonymousLeafCollector2(), context.Reader().GetLiveDocs(), 0, DocIdSetIterator.NO_MORE_DOCS);
            if (docIdStream[0] == false)
            {
                // Don't spend cycles running the query one more time, it doesn't use the DocIdStream
                // optimization.
                continue;
            }

            scorer = weight.BulkScorer(context);
            if (scorer == null)
            {
                AssertEquals(0, expectedCount[0]);
                continue;
            }

            int[] actualCount = new[]
            {
                0
            };
            scorer.Score(new AnonymousLeafCollector3(), context.Reader().GetLiveDocs(), 0, DocIdSetIterator.NO_MORE_DOCS);
            AssertEquals(expectedCount[0], actualCount[0]);
        }
    }

    private sealed class AnonymousLeafCollector2 : LeafCollector
    {
        public void Collect(DocIdStream stream)
        {
            // Don't use DocIdStream#count, we want to count the slow way here.
            docIdStream[0] = true;
            base.Collect(stream);
        }

        public void Collect(int doc)
        {
            expectedCount[0]++;
        }

        public void SetScorer(Scorable scorer)
        {
        }
    }

    private sealed class AnonymousLeafCollector3 : LeafCollector
    {
        public void Collect(DocIdStream stream)
        {
            actualCount[0] += stream.Count();
        }

        public void Collect(int doc)
        {
            actualCount[0]++;
        }

        public void SetScorer(Scorable scorer)
        {
        }
    }
}