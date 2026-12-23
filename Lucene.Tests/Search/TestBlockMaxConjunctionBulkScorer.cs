using Lucene.Index;
using static Lucene.Tests.Index.AssertingLeafReader;
using Lucene.Tests.Util;
using Lucene.Document;
using static Lucene.Document.Field;
using static Lucene.Search.BooleanClause;
using Lucene.Store;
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
public class TestBlockMaxConjunctionBulkScorer : LuceneTestCase
{
    /// <summary>
    /// When the windows at the end of a segment are not competitive, the lead is not advanced, and
    /// scoring must still stop at maxDoc rather than iterating windows up to the provided max
    /// (NO_MORE_DOCS for whole-segment partitions).
    /// </summary>
    public virtual void TestDoesNotIterateWindowsBeyondMaxDoc()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            int numDocs = 70_000;
            string longTail = " w w w w w w w w w w w w w w w w w w w w";
            // impacts-based max scores and doc order are needed to reproduce, so use the default codec
            // and merge policy rather than random ones
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig()))
            {
                for (int i = 0; i < numDocs; i++)
                {
                    // f1 is a short field: these docs fill the top-k with high scores
                    string f1 = i < 1000 ? "a b" : "x";
                    string f2;
                    if (i < 1000)
                    {
                        f2 = "z";
                    }
                    else if (i < 3000)
                    {
                        f2 = "b" + longTail; // makes the "b" clause costlier, so the "a" clause leads
                    }
                    else if (i == numDocs - 1)
                    {
                        f2 = "a b" + longTail; // last match, only through the low-scoring f2 field
                    }
                    else
                    {
                        f2 = (i % 2 == 0 ? "a" : "b") + longTail; // frequent in f2, never both
                    }

                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new TextField("f1", f1, Field.Store.NO));
                    doc.Add(new TextField("f2", f2, Field.Store.NO));
                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = new IndexSearcher(reader);
                Query query = new BooleanQuery.Builder().Add(FieldDisjunction("a"), BooleanClause.Occur.MUST).Add(FieldDisjunction("b"), BooleanClause.Occur.MUST).Build();
                BooleanWeight weight = (BooleanWeight)searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TOP_SCORES, 1F);
                LeafReaderContext ctx = reader.Leaves()[0];
                IList<CountingScorer> scorers = new List<CountingScorer>();
                foreach (BooleanWeight.WeightedBooleanClause clause in weight.weightedClauses)
                {
                    scorers.Add(new CountingScorer(clause.weight.ScorerSupplier(ctx).Get(long.MaxValue)));
                }

                BulkScorer bulkScorer = new BlockMaxConjunctionBulkScorer(ctx.Reader().MaxDoc(), new List<Scorer>(scorers));

                int next = bulkScorer.Score(new TopKLeafCollector(10), null, 0, DocIdSetIterator.NO_MORE_DOCS);

                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, next);
                long advanceShallowCalls = scorers.Stream().MapToLong(s => s.advanceShallowCalls).Sum();
                // Every window calls advanceShallow on each clause; there are at most a few windows per
                // postings block, nowhere near the ~32K windows needed to reach Integer.MAX_VALUE.
                AssertTrue("too many advanceShallow calls: " + advanceShallowCalls, advanceShallowCalls < 10_000);
            }
        }
    }

    private static Query FieldDisjunction(string term)
    {
        return new BooleanQuery.Builder().Add(new TermQuery(new Term("f1", term)), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term("f2", term)), BooleanClause.Occur.SHOULD).Build();
    }

    /// <summary>
    /// Keeps the top-k scores and sets the min competitive score like TopScoreDocCollector.
    /// </summary>
    private class TopKLeafCollector : LeafCollector
    {
        private readonly float[] topK;
        private int size;
        private Scorable scorer;

        internal TopKLeafCollector(int k)
        {
            topK = new float[k];
        }

        public virtual void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public virtual void Collect(int doc)
        {
            float score = scorer.Score();
            if (size < topK.Length)
            {
                topK[size++] = score;
            }
            else if (score > topK[0])
            {
                topK[0] = score;
            }
            else
            {
                return;
            }

            if (size == topK.Length)
            {
                DummyArrays.Sort(topK);
                scorer.SetMinCompetitiveScore(MathUtils.NextUp(topK[0]));
            }
        }
    }

    private class CountingScorer : Scorer
    {
        private readonly Scorer @in;
        internal long advanceShallowCalls;

        internal CountingScorer(Scorer @in)
        {
            this.@in = @in;
        }

        public override int DocID()
        {
            return @in.DocID();
        }

        public override DocIdSetIterator GetEnumerator()
        {
            return @in.GetEnumerator();
        }

        public override TwoPhaseIterator TwoPhaseIterator()
        {
            return @in.TwoPhaseIterator();
        }

        public override float Score()
        {
            return @in.Score();
        }

        public override int AdvanceShallow(int target)
        {
            advanceShallowCalls++;
            return @in.AdvanceShallow(target);
        }

        public override float GetMaxScore(int upTo)
        {
            return @in.GetMaxScore(upTo);
        }

        public override void SetMinCompetitiveScore(float minScore)
        {
            @in.SetMinCompetitiveScore(minScore);
        }
    }
}
