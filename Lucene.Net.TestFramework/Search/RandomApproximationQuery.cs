using Lucene.Index;
using Lucene.Search;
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
public class RandomApproximationQuery : Query
{
    private readonly Query query;
    private readonly Random random;
    public RandomApproximationQuery(Query query, Random random)
    {
        this.query = query;
        this.random = random;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Query rewritten = query.Rewrite(indexSearcher);
        if (rewritten != query)
        {
            return new RandomApproximationQuery(rewritten, random);
        }

        return base.Rewrite(indexSearcher);
    }

    public override void Visit(QueryVisitor visitor)
    {
        query.Visit(visitor);
    }

    public override bool Equals(object other)
    {
        return SameClassAs(other) && query.Equals(((RandomApproximationQuery)(other)).query);
    }

    public override int GetHashCode()
    {
        return 31 * ClassHash() + query.GetHashCode();
    }

    public override string ToString(string field)
    {
        return query.ToString(field);
    }

    public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
    {
        Weight weight = query.CreateWeight(searcher, scoreMode, boost);
        return new RandomApproximationWeight(weight, new Random(random.NextLong()));
    }

    private class RandomApproximationWeight : FilterWeight
    {
        private readonly Random random;
        internal RandomApproximationWeight(Weight weight, Random random) : base(weight)
        {
            this.random = random;
        }

        public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
        {
            Scorer scorer;
            var scorerSupplier = @in.ScorerSupplier(context);
            if (scorerSupplier == null)
            {
                return null;
            }
            else
            {
                var subScorer = scorerSupplier[long.MaxValue];
                scorer = new RandomApproximationScorer(subScorer, new Random(random.NextLong()));
            }

            return new DefaultScorerSupplier(scorer);
        }

        public override int Count(LeafReaderContext context)
        {
            return -1;
        }
    }

    private class RandomApproximationScorer : Scorer
    {
        private readonly Scorer scorer;
        private readonly RandomTwoPhaseView twoPhaseView;
        internal RandomApproximationScorer(Scorer scorer, Random random)
        {
            this.scorer = scorer;
            this.twoPhaseView = new RandomTwoPhaseView(random, scorer.GetEnumerator());
        }

        public override TwoPhaseIterator TwoPhaseIterator()
        {
            return twoPhaseView;
        }

        public override float Score()
        {
            return scorer.Score();
        }

        public override int AdvanceShallow(int target)
        {
            if (scorer.DocID() > target && twoPhaseView.Approximation().DocID() != scorer.DocID())
            {
                // The random approximation can return doc ids that are not present in the underlying
                // scorer. These additional doc ids are always *before* the next matching doc so we
                // cannot use them to shallow advance the main scorer which is already ahead.
                target = scorer.DocID();
            }

            return scorer.AdvanceShallow(target);
        }

        public override float GetMaxScore(int upTo)
        {
            return scorer.GetMaxScore(upTo);
        }

        public override int DocID()
        {
            return twoPhaseView.Approximation().DocID();
        }

        public override DocIdSetIterator GetEnumerator()
        {
            return Lucene.Search.TwoPhaseIterator.AsDocIdSetIterator(twoPhaseView);
        }
    }

    /// <summary>
    /// A wrapper around a {@link DocIdSetIterator} that matches the same documents, but introduces
    /// false positives that need to be verified via {@link TwoPhaseIterator#matches()}.
    /// </summary>
    public class RandomTwoPhaseView : TwoPhaseIterator
    {
        private readonly DocIdSetIterator disi;
        private int lastDoc = -1;
        private readonly float randomMatchCost;
        /// <summary>
        /// Constructor.
        /// </summary>
        public RandomTwoPhaseView(Random random, DocIdSetIterator disi) : base(new RandomApproximation(random, disi))
        {
            this.disi = disi;
            // between 0 and 200
            this.randomMatchCost = random.NextFloat() * 200;
        }

        public override bool Matches()
        {
            if (approximation.DocID() == -1 || approximation.DocID() == DocIdSetIterator.NO_MORE_DOCS)
            {
                throw new InvalidOperationException("matches() should not be called on doc ID " + approximation.DocID());
            }

            if (lastDoc == approximation.DocID())
            {
                throw new InvalidOperationException("matches() has been called twice on doc ID " + approximation.DocID());
            }

            lastDoc = approximation.DocID();
            return approximation.DocID() == disi.DocID();
        }

        public override float MatchCost()
        {
            return randomMatchCost;
        }

        public override int DocIDRunEnd()
        {
            if (approximation.DocID() == disi.DocID())
            {
                return disi.DocIDRunEnd();
            }

            return base.DocIDRunEnd();
        }
    }

    private class RandomApproximation : AbstractDocIdSetIterator
    {
        private readonly Random random;
        private readonly DocIdSetIterator disi;
        public RandomApproximation(Random random, DocIdSetIterator disi)
        {
            this.random = random;
            this.disi = disi;
        }

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            if (disi.DocID() < target)
            {
                disi.Advance(target);
            }

            if (disi.DocID() == NO_MORE_DOCS)
            {
                return doc = NO_MORE_DOCS;
            }

            return doc = RandomNumbers.RandomIntBetween(random, target, disi.DocID());
        }

        public override long Cost()
        {
            return disi.Cost();
        }
    }
}