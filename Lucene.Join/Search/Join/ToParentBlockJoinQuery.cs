using Lucene.Index;
using Lucene.Util;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Search.Join;

/// <summary>
/// <para>
/// This query requires that you index children and parent docs as a single block, using the <see cref="IndexWriter.AddDocuments">IndexWriter.addDocuments()</see> or <c>IndexWriter.UpdateDocuments()</c> API. In each block, the child documents must appear first, ending
/// with the parent document. At search time you provide a Filter identifying the parents, however
/// this Filter must provide an <see cref="BitSet"/> per sub-reader.
/// </para>
/// <para>
/// Once the block index is built, use this query to wrap any sub-query matching only child docs
/// and join matches in that child document space up to the parent document space. You can then use
/// this Query as a clause with other queries in the parent document space.
/// </para>
/// <para>
/// See <see cref="ToChildBlockJoinQuery"/> if you need to join in the reverse order.
/// </para>
/// <para>
/// The child documents must be orthogonal to the parent documents: the wrapped child query must
/// never return a parent document.
/// </para>
/// <para>
/// See <see cref="Lucene.Search.Join"/> for an overview.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class ToParentBlockJoinQuery : Query
{
    private readonly IBitSetProducer parentsFilter;
    private readonly Query childQuery;
    private readonly ScoreMode scoreMode;

    /// <summary>
    /// Create a ToParentBlockJoinQuery.
    /// </summary>
    /// <param name="childQuery">Query matching child documents.</param>
    /// <param name="parentsFilter">Filter identifying the parent documents.</param>
    /// <param name="scoreMode">How to aggregate multiple child scores into a single parent score.</param>
    public ToParentBlockJoinQuery(Query childQuery, IBitSetProducer parentsFilter, ScoreMode scoreMode)
    {
        this.childQuery = childQuery;
        this.parentsFilter = parentsFilter;
        this.scoreMode = scoreMode;
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }

    public override Weight CreateWeight(IndexSearcher searcher, Lucene.Search.ScoreMode weightScoreMode, float boost)
    {
        ScoreMode childScoreMode = weightScoreMode.NeedsScores ? scoreMode : ScoreMode.None;
        Weight childWeight;
        if (childScoreMode == ScoreMode.None)
        {
            // we don't need to compute a score for the child query so we wrap
            // it under a constant score query that can early terminate if the
            // minimum score is greater than 0 and the total hits that match the
            // query is not requested.
            childWeight = searcher.Rewrite(new ConstantScoreQuery(childQuery)).CreateWeight(searcher, weightScoreMode, 0F);
        }
        else
        {
            // if the score is needed and the score mode is not max, we force the collection mode to
            // COMPLETE because the child query cannot skip non-competitive documents.
            // weightScoreMode.needsScores() will always be true here, but keep the check to make the
            // logic clearer.
            childWeight = childQuery.CreateWeight(searcher, weightScoreMode.NeedsScores && childScoreMode != ScoreMode.Max ? Lucene.Search.ScoreMode.Complete : weightScoreMode, boost);
        }

        return new BlockJoinWeight(this, childWeight, parentsFilter, childScoreMode);
    }

    /// <summary>
    /// Return our child query.
    /// </summary>
    public virtual Query ChildQuery => childQuery;

    private class BlockJoinWeight : FilterWeight
    {
        private readonly IBitSetProducer parentsFilter;
        private readonly ScoreMode scoreMode;

        public BlockJoinWeight(Query joinQuery, Weight childWeight, IBitSetProducer parentsFilter, ScoreMode scoreMode) : base(joinQuery, childWeight)
        {
            this.parentsFilter = parentsFilter;
            this.scoreMode = scoreMode;
        }

        // NOTE: acceptDocs applies (and is checked) only in the
        // parent document space
        public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
        {
            ScorerSupplier childScorerSupplier = @in.GetScorerSupplier(context);
            if (childScorerSupplier == null)
            {
                return null;
            }

            // NOTE: this does not take accept docs into account, the responsibility
            // to not match deleted docs is on the scorer
            BitSet parents = parentsFilter.GetBitSet(context);
            if (parents == null)
            {
                // No matches
                return null;
            }

            return new AnonymousScorerSupplier(this, childScorerSupplier, parents);
        }

        private sealed class AnonymousScorerSupplier(BlockJoinWeight pclass, ScorerSupplier childScorerSupplier, BitSet parents) : ScorerSupplier
        {
            public override Scorer Get(long leadCost)
            {
                return new BlockJoinScorer(childScorerSupplier.Get(leadCost), parents, pclass.scoreMode);
            }

            public override BulkScorer GetBulkScorer()
            {
                if (pclass.scoreMode == ScoreMode.None)
                {
                    // BlockJoinBulkScorer evaluates all child hits exhaustively, but when scoreMode is None
                    // we only need to evaluate a single child doc per parent. In this case, use the default
                    // bulk scorer instead, which uses BlockJoinScorer to iterate over child hits.
                    // BlockJoinScorer is optimized to skip child hit evaluation when scoreMode is None.
                    return base.GetBulkScorer();
                }

                return new BlockJoinBulkScorer(childScorerSupplier.GetBulkScorer(), parents, pclass.scoreMode);
            }

            public override long Cost => childScorerSupplier.Cost;

            public override void SetTopLevelScoringClause()
            {
                if (pclass.scoreMode == ScoreMode.Max)
                {
                    childScorerSupplier.SetTopLevelScoringClause();
                }
            }
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            BlockJoinScorer scorer = (BlockJoinScorer)GetScorer(context);
            if (scorer != null && scorer.GetIterator().Advance(doc) == doc)
            {
                return scorer.Explain(context, @in, scoreMode);
            }

            return Explanation.NoMatch("Not a match");
        }

        public override IMatches GetMatches(LeafReaderContext context, int doc)
        {
            // The default implementation would delegate to the joinQuery's Weight, which
            // matches on children.  We need to match on the parent instead
            Scorer scorer = GetScorer(context);
            if (scorer == null)
            {
                return null;
            }

            TwoPhaseIterator twoPhase = scorer.GetTwoPhaseIterator();
            if (twoPhase == null)
            {
                if (scorer.GetIterator().Advance(doc) != doc)
                {
                    return null;
                }
            }
            else
            {
                if (twoPhase.Approximation.Advance(doc) != doc || twoPhase.Matches() == false)
                {
                    return null;
                }
            }

            return MatchesUtils.MatchWithNoTerms;
        }

        public override int Count(LeafReaderContext context)
        {
            return -1;
        }
    }

    private class ParentApproximation : DocIdSetIterator
    {
        private readonly DocIdSetIterator childApproximation;
        private readonly BitSet parentBits;
        private int doc = -1;

        internal ParentApproximation(DocIdSetIterator childApproximation, BitSet parentBits)
        {
            this.childApproximation = childApproximation;
            this.parentBits = parentBits;
        }

        public override int DocID => doc;

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            if (target >= parentBits.Length)
            {
                return doc = NoMoreDocs;
            }

            int firstChildTarget = target == 0 ? 0 : parentBits.PrevSetBit(target - 1) + 1;
            int childDoc = childApproximation.DocID;
            if (childDoc < firstChildTarget)
            {
                childDoc = childApproximation.Advance(firstChildTarget);
            }

            if (childDoc >= parentBits.Length - 1)
            {
                return doc = NoMoreDocs;
            }

            return doc = parentBits.NextSetBit(childDoc + 1);
        }

        public override long Cost => childApproximation.Cost;
    }

    private class ParentTwoPhase : TwoPhaseIterator
    {
        private readonly ParentApproximation parentApproximation;
        private readonly DocIdSetIterator childApproximation;
        private readonly TwoPhaseIterator childTwoPhase;

        internal ParentTwoPhase(ParentApproximation parentApproximation, TwoPhaseIterator childTwoPhase) : base(parentApproximation)
        {
            this.parentApproximation = parentApproximation;
            this.childApproximation = childTwoPhase.Approximation;
            this.childTwoPhase = childTwoPhase;
        }

        public override bool Matches()
        {
            if (Asserts.Enabled && !(childApproximation.DocID < parentApproximation.DocID))
                throw new InvalidOperationException("childApproximation.DocID<parentApproximation.DocID()");
            do
            {
                if (childTwoPhase.Matches())
                {
                    return true;
                }
            }
            while (childApproximation.NextDoc() < parentApproximation.DocID);
            return false;
        }

        public override float MatchCost => childTwoPhase.MatchCost + 10;
    }

    private class ScoreAccumulator : Scorable
    {
        private readonly ScoreMode scoreMode;
        private double score;
        private int freq;

        public ScoreAccumulator(ScoreMode scoreMode)
        {
            this.scoreMode = scoreMode;
            this.score = 0;
            this.freq = 0;
        }

        public virtual void Reset(Scorable firstChildScorer)
        {
            score = scoreMode == ScoreMode.None ? 0 : firstChildScorer.Score();
            freq = 1;
        }

        public virtual void AddChildScore(Scorable childScorer)
        {
            float childScore = scoreMode == ScoreMode.None ? 0 : childScorer.Score();
            freq++;
            switch (scoreMode)
            {
                case ScoreMode.Total:
                case ScoreMode.Avg:
                    score += childScore;
                    break;
                case ScoreMode.Min:
                    score = Math.Min(score, childScore);
                    break;
                case ScoreMode.Max:
                    score = Math.Max(score, childScore);
                    break;
                case ScoreMode.None:
                    break;
                default:
                    throw new InvalidOperationException();
            }
        }

        public override float Score()
        {
            if (Asserts.Enabled && !(freq > 0))
                throw new InvalidOperationException("freq>0");
            double score = this.score;
            if (scoreMode == ScoreMode.Avg)
            {
                score /= freq;
            }

            return (float)score;
        }
    }

    internal class BlockJoinScorer : Scorer
    {
        private readonly Scorer childScorer;
        private readonly BitSet parentBits;
        private readonly ScoreMode scoreMode;
        private readonly DocIdSetIterator childApproximation;
        private readonly TwoPhaseIterator childTwoPhase;
        private readonly ParentApproximation parentApproximation;
        private readonly ParentTwoPhase parentTwoPhase;
        private readonly ScoreAccumulator parentScore;

        public BlockJoinScorer(Scorer childScorer, BitSet parentBits, ScoreMode scoreMode)
        {
            // System.out.println("Q.init firstChildDoc=" + firstChildDoc);
            this.parentBits = parentBits;
            this.childScorer = childScorer;
            this.scoreMode = scoreMode;
            this.parentScore = new ScoreAccumulator(scoreMode);
            childTwoPhase = childScorer.GetTwoPhaseIterator();
            if (childTwoPhase == null)
            {
                childApproximation = childScorer.GetIterator();
                parentApproximation = new ParentApproximation(childApproximation, parentBits);
                parentTwoPhase = null;
            }
            else
            {
                childApproximation = childTwoPhase.Approximation;
                parentApproximation = new ParentApproximation(childTwoPhase.Approximation, parentBits);
                parentTwoPhase = new ParentTwoPhase(parentApproximation, childTwoPhase);
            }
        }

        public override ICollection<ChildScorable> GetChildren()
        {
            return Collections.Singleton(new ChildScorable(childScorer, "BLOCK_JOIN"));
        }

        public override DocIdSetIterator GetIterator()
        {
            if (parentTwoPhase == null)
            {
                // the approximation is exact
                return parentApproximation;
            }
            else
            {
                return TwoPhaseIterator.AsDocIdSetIterator(parentTwoPhase);
            }
        }

        public override TwoPhaseIterator GetTwoPhaseIterator()
        {
            return parentTwoPhase;
        }

        public override int DocID => parentApproximation.DocID;

        public override float Score()
        {
            return ScoreChildDocs();
        }

        public override float GetMaxScore(int upTo)
        {
            if (scoreMode == ScoreMode.None)
            {
                return childScorer.GetMaxScore(upTo);
            }

            return float.PositiveInfinity;
        }

        public override void SetMinCompetitiveScore(float minScore)
        {
            if (scoreMode == ScoreMode.None || scoreMode == ScoreMode.Max)
            {
                childScorer.SetMinCompetitiveScore(minScore);
            }
        }

        private float ScoreChildDocs()
        {
            if (childApproximation.DocID >= parentApproximation.DocID)
            {
                return parentScore.Score();
            }

            float score = 0;
            if (scoreMode != ScoreMode.None)
            {
                parentScore.Reset(childScorer);
                while (childApproximation.NextDoc() < parentApproximation.DocID)
                {
                    if (childTwoPhase == null || childTwoPhase.Matches())
                    {
                        parentScore.AddChildScore(childScorer);
                    }
                }

                score = parentScore.Score();
            }

            // TODO: When score mode is None, this check is broken because the child approximation is not
            // advanced and will therefore never match the parent approximation at this point in
            // execution. Fix this error check when score mode is None.
            if (childApproximation.DocID == parentApproximation.DocID && (childTwoPhase == null || childTwoPhase.Matches()))
            {
                throw new InvalidOperationException("Child query must not match same docs with parent filter. " + "Combine them as must clauses (+) to find a problem doc. " + "docId=" + parentApproximation.DocID + ", " + childScorer.GetType());
            }

            return score;
        }

        /*
        * This instance of Explanation requires three parameters, context, childWeight, and scoreMode.
        * The scoreMode parameter considers Avg, Total, Min, Max, and None.
        * */
        public virtual Explanation Explain(LeafReaderContext context, Weight childWeight, ScoreMode scoreMode)
        {
            int prevParentDoc = parentBits.PrevSetBit(parentApproximation.DocID - 1);
            int start = context.DocBase + prevParentDoc + 1; // +1 b/c prevParentDoc is previous parent doc
            int end = context.DocBase + parentApproximation.DocID - 1; // -1 b/c parentDoc is parent doc

            Explanation bestChild = null;
            Explanation worstChild = null;

            int matches = 0;
            for (int childDoc = start; childDoc <= end; childDoc++)
            {
                Explanation child = childWeight.Explain(context, childDoc - context.DocBase);
                if (child.IsMatch)
                {
                    matches++;
                    if (bestChild == null || child.Value.DoubleValue > bestChild.Value.DoubleValue)
                    {
                        bestChild = child;
                    }

                    if (worstChild == null || child.Value.DoubleValue < worstChild.Value.DoubleValue)
                    {
                        worstChild = child;
                    }
                }
            }

            if (Asserts.Enabled && !(matches > 0))
                throw new InvalidOperationException("No matches should be handled before.");
            Explanation subExplain = scoreMode == ScoreMode.Min ? worstChild : bestChild;
            return Explanation.Match(this.Score(), FormatScoreExplanation(matches, start, end, scoreMode), subExplain == null ? Collections.EmptyList<Explanation>() : Collections.Singleton(subExplain));
        }

        private string FormatScoreExplanation(int matches, int start, int end, ScoreMode scoreMode)
        {
            return string.Format(Locale.Root, "Score based on {0} child docs in range from {1} to {2}, using score mode {3}", matches, start, end, scoreMode);
        }
    }

    private abstract class BatchAwareLeafCollector : FilterLeafCollector
    {
        public BatchAwareLeafCollector(ILeafCollector @in) : base(@in)
        {
        }

        public virtual void EndBatch()
        {
        }
    }

    private class BlockJoinBulkScorer : BulkScorer
    {
        private readonly BulkScorer childBulkScorer;
        private readonly ScoreMode scoreMode;
        private readonly BitSet parents;
        private readonly int parentsLength;

        public BlockJoinBulkScorer(BulkScorer childBulkScorer, BitSet parents, ScoreMode scoreMode)
        {
            this.childBulkScorer = childBulkScorer;
            this.scoreMode = scoreMode;
            this.parents = parents;
            this.parentsLength = parents.Length;
        }

        public override int Score(ILeafCollector collector, IBits acceptDocs, int min, int max)
        {
            if (min == max)
            {
                return ScoringCompleteCheck(max, max);
            }

            // Subtract one because max is exclusive w.r.t. score but inclusive w.r.t prevSetBit
            int lastParent = parents.PrevSetBit(Math.Min(parentsLength, max) - 1);
            int prevParent = min == 0 ? -1 : parents.PrevSetBit(min - 1);
            if (lastParent == prevParent)
            {
                // No parent docs in this range.
                return ScoringCompleteCheck(max, max);
            }

            BatchAwareLeafCollector wrappedCollector = WrapCollector(collector);
            childBulkScorer.Score(wrappedCollector, acceptDocs, prevParent + 1, lastParent + 1);
            wrappedCollector.EndBatch();

            return ScoringCompleteCheck(lastParent + 1, max);
        }

        private int ScoringCompleteCheck(int innerMax, int returnedMax)
        {
            // If we've scored the last parent in the bit set, return NO_MORE_DOCS to indicate we are done
            // scoring
            return innerMax >= parentsLength ? NoMoreDocs : returnedMax;
        }

        public override long Cost => childBulkScorer.Cost;

        private BatchAwareLeafCollector WrapCollector(ILeafCollector collector)
        {
            return new AnonymousBatchAwareLeafCollector(this, collector);
        }

        private sealed class AnonymousBatchAwareLeafCollector(BlockJoinBulkScorer pclass, ILeafCollector collector) : BatchAwareLeafCollector(collector)
        {
            private readonly ScoreAccumulator currentParentScore = new ScoreAccumulator(pclass.scoreMode);
            private int currentParent = -1;
            private Scorable scorer = null;

            public override void SetScorer(Scorable scorer)
            {
                if (Asserts.Enabled && !(scorer != null))
                    throw new InvalidOperationException("scorer!=null");
                this.scorer = scorer;

                base.SetScorer(new AnonymousScorable(this, pclass, scorer));
            }

            private sealed class AnonymousScorable(AnonymousBatchAwareLeafCollector aclass, BlockJoinBulkScorer pclass, Scorable scorer) : Scorable
            {
                public override float Score()
                {
                    return aclass.currentParentScore.Score();
                }

                public override void SetMinCompetitiveScore(float minScore)
                {
                    if (pclass.scoreMode == ScoreMode.None || pclass.scoreMode == ScoreMode.Max)
                    {
                        scorer.SetMinCompetitiveScore(minScore);
                    }
                }
            }

            public override void Collect(int doc)
            {
                if (doc > currentParent)
                {
                    // Emit the current parent and setup scoring for the next parent
                    if (currentParent >= 0)
                    {
                        @in.Collect(currentParent);
                    }

                    currentParent = pclass.parents.NextSetBit(doc);
                    currentParentScore.Reset(scorer);
                }
                else if (doc == currentParent)
                {
                    throw new InvalidOperationException("Child query must not match same docs with parent filter. " + "Combine them as must clauses (+) to find a problem doc. " + "docId=" + doc + ", " + pclass.childBulkScorer.GetType());
                }
                else
                {
                    currentParentScore.AddChildScore(scorer);
                }
            }

            public override void EndBatch()
            {
                if (currentParent >= 0)
                {
                    @in.Collect(currentParent);
                }
            }
        }
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Query childRewrite = childQuery.Rewrite(indexSearcher);
        if (childRewrite != childQuery)
        {
            return new ToParentBlockJoinQuery(childRewrite, parentsFilter, scoreMode);
        }
        else
        {
            return base.Rewrite(indexSearcher);
        }
    }

    public override string ToString(string field)
    {
        return "ToParentBlockJoinQuery (" + childQuery.ToString() + ")";
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((ToParentBlockJoinQuery)other);
    }

    private bool EqualsTo(ToParentBlockJoinQuery other)
    {
        return childQuery.Equals(other.childQuery) && parentsFilter.Equals(other.parentsFilter) && scoreMode == other.scoreMode;
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int hash = ClassHash;
        hash = prime * hash + childQuery.GetHashCode();
        hash = prime * hash + scoreMode.GetHashCode();
        hash = prime * hash + parentsFilter.GetHashCode();
        return hash;
    }
}
