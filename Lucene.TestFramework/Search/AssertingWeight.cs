using static Lucene.Tests.Util.LuceneTestCase;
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
internal class AssertingWeight : FilterWeight
{
    internal readonly Random random;
    internal readonly ScoreMode scoreMode;
    internal AssertingWeight(Random random, Weight @in, ScoreMode scoreMode) : base(@in)
    {
        this.random = random;
        this.scoreMode = scoreMode;
    }

    public override int Count(LeafReaderContext context)
    {
        int count = @in.Count(context);
        if (count < -1 || count > context.Reader().NumDocs())
        {
            throw new InvalidOperationException("count=" + count + ", numDocs=" + context.Reader().NumDocs());
        }

        return count;
    }

    public override Matches Matches(LeafReaderContext context, int doc)
    {
        Matches matches = @in.Matches(context, doc);
        if (matches == null)
            return null;
        return new AssertingMatches(matches);
    }

    public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
    {
        ScorerSupplier inScorerSupplier = @in.ScorerSupplier(context);
        if (inScorerSupplier == null)
        {
            return null;
        }

        return new AnonymousScorerSupplier(this, inScorerSupplier, context);
    }

    private sealed class AnonymousScorerSupplier : ScorerSupplier
    {
        private bool getCalled = false;
        private bool topLevelScoringClause = false;
        public override Scorer Get(long leadCost)
        {
            if (Asserts.Enabled && !(getCalled == false))
                throw new InvalidOperationException("getCalled==false");
            getCalled = true;
            if (Asserts.Enabled && !(leadCost >= 0))
                throw new InvalidOperationException(leadCost.ToString());
            bool canScore = this.pclass.scoreMode.NeedsScores();
            bool canSetMinCompetitiveScore = this.pclass.scoreMode == ScoreMode.TOP_SCORES && topLevelScoringClause;
            return AssertingScorer.Wrap(inScorerSupplier[leadCost], canScore, canSetMinCompetitiveScore);
        }

        public override BulkScorer BulkScorer()
        {
            if (Asserts.Enabled && !(getCalled == false))
                throw new InvalidOperationException("getCalled==false");
            BulkScorer inScorer;
            // We explicitly test both the delegate's bulk scorer, and also the normal scorer.
            // This ensures that normal scorers are sometimes tested with an asserting wrapper.
            if (Lucene.Tests.Util.LuceneTestCase.Usually(this.pclass.random))
            {
                getCalled = true;
                inScorer = inScorerSupplier.BulkScorer();
            }
            else
            {
                // Don't set getCalled = true, since this calls #get under the hood
                inScorer = base.BulkScorer();
                if (Asserts.Enabled && !(getCalled))
                    throw new InvalidOperationException("getCalled");
            }

            return AssertingBulkScorer.Wrap(new Random((int)this.pclass.random.NextLong()), inScorer, context.Reader().MaxDoc());
        }

        public override long Cost()
        {
            long cost = inScorerSupplier.Cost();
            if (Asserts.Enabled && !(cost >= 0))
                throw new InvalidOperationException("cost>=0");
            return cost;
        }

        public override void SetTopLevelScoringClause()
        {
            if (Asserts.Enabled && !(getCalled == false))
                throw new InvalidOperationException("getCalled==false");
            topLevelScoringClause = true;
            inScorerSupplier.SetTopLevelScoringClause();
        }

        private readonly AssertingWeight pclass;
        private readonly ScorerSupplier inScorerSupplier;
        private readonly LeafReaderContext context;
        public AnonymousScorerSupplier(AssertingWeight pclass, ScorerSupplier inScorerSupplier, LeafReaderContext context)
        {
            this.pclass = pclass;
            this.inScorerSupplier = inScorerSupplier;
            this.context = context;
        }
    }
}