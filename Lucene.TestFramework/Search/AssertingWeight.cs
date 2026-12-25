using Lucene.Tests.Util;
using Lucene.Index;
using Lucene.Search;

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
        if (count < -1 || count > context.Reader.NumDocs)
        {
            throw new InvalidOperationException("count=" + count + ", numDocs=" + context.Reader.NumDocs);
        }

        return count;
    }

    public override IMatches GetMatches(LeafReaderContext context, int doc)
    {
        IMatches matches = @in.GetMatches(context, doc);
        if (matches == null)
            return null;
        return new AssertingMatches(matches);
    }

    public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
    {
        ScorerSupplier inScorerSupplier = @in.GetScorerSupplier(context);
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
            bool canSetMinCompetitiveScore = this.pclass.scoreMode == ScoreMode.TopScores && topLevelScoringClause;
            return AssertingScorer.Wrap(inScorerSupplier[leadCost], canScore, canSetMinCompetitiveScore);
        }

        public override BulkScorer GetBulkScorer()
        {
            if (Asserts.Enabled && !(getCalled == false))
                throw new InvalidOperationException("getCalled==false");
            BulkScorer inScorer;
            // We explicitly test both the delegate's bulk scorer, and also the normal scorer.
            // This ensures that normal scorers are sometimes tested with an asserting wrapper.
            if (LuceneTestCase.Usually(this.pclass.random))
            {
                getCalled = true;
                inScorer = inScorerSupplier.GetBulkScorer();
            }
            else
            {
                // Don't set getCalled = true, since this calls #get under the hood
                inScorer = base.GetBulkScorer();
                if (Asserts.Enabled && !getCalled)
                    throw new InvalidOperationException("getCalled");
            }

            return AssertingBulkScorer.Wrap(new Random((int)this.pclass.random.NextLong()), inScorer, context.Reader.MaxDoc);
        }

        public override long Cost
        {
            get
            {
                long cost = inScorerSupplier.Cost;
                if (Asserts.Enabled && !(cost >= 0))
                    throw new InvalidOperationException("cost>=0");
                return cost;
            }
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
