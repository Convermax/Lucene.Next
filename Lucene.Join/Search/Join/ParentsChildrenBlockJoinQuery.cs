using Lucene.Index;
using Lucene.Util;
using static Lucene.Search.Join.ToChildBlockJoinQuery;

namespace Lucene.Search.Join;

/// <summary>
/// A query that returns the matching child documents for matching parent documents indexed together
/// in the same block. The provided parentQuery determines the parent documents of the returned
/// children documents. The provided childQuery determines which matching children documents are
/// being returned. childLimitPerParent is the maximum number of child documents to match per parent
/// document.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class ParentsChildrenBlockJoinQuery : Query
{
    private readonly IBitSetProducer parentFilter;
    private readonly Query parentQuery;
    private readonly Query childQuery;
    private readonly int childLimitPerParent;
    private readonly Func<float, float, float> scoreCombiner;

    /// <summary>
    /// The default maximum number of child documents to match per parent document.
    /// </summary>
    public static readonly int DefaultChildLimitPerParent = int.MaxValue;

    /// <summary>
    /// Create a ParentsChildrenBlockJoinQuery.
    /// </summary>
    /// <param name="parentFilter">Filter identifying the parent documents.</param>
    /// <param name="parentQuery">Query that matches parent documents.</param>
    /// <param name="childQuery">Query that matches child documents.</param>
    /// <param name="childLimitPerParent">The maximum number of child documents to match per parent.</param>
    public ParentsChildrenBlockJoinQuery(IBitSetProducer parentFilter, Query parentQuery, Query childQuery, int childLimitPerParent) : this(parentFilter, parentQuery, childQuery, childLimitPerParent, (a, b) => a + b)
    {
    }

    /// <summary>
    /// Create a ParentsChildrenBlockJoinQuery with a custom score combiner.
    /// </summary>
    /// <param name="parentFilter">Filter identifying the parent documents.</param>
    /// <param name="parentQuery">Query that matches parent documents.</param>
    /// <param name="childQuery">Query that matches child documents.</param>
    /// <param name="childLimitPerParent">The maximum number of child documents to match per parent.</param>
    /// <param name="scoreCombiner">Function to combine parent and child scores.</param>
    public ParentsChildrenBlockJoinQuery(IBitSetProducer parentFilter, Query parentQuery, Query childQuery, int childLimitPerParent, Func<float, float, float> scoreCombiner)
    {
        if (childLimitPerParent <= 0)
        {
            throw new ArgumentException("childLimitPerParent must be > 0, got " + childLimitPerParent);
        }

        this.parentFilter = parentFilter;
        this.parentQuery = parentQuery;
        this.childQuery = childQuery;
        this.childLimitPerParent = childLimitPerParent;
        this.scoreCombiner = scoreCombiner;
    }

    /// <summary>
    /// Create a ParentsChildrenBlockJoinQuery with DEFAULT_CHILD_LIMIT_PER_PARENT.
    /// </summary>
    /// <param name="parentFilter">Filter identifying the parent documents.</param>
    /// <param name="parentQuery">Query that matches parent documents.</param>
    /// <param name="childQuery">Query that matches child documents.</param>
    public ParentsChildrenBlockJoinQuery(IBitSetProducer parentFilter, Query parentQuery, Query childQuery) : this(parentFilter, parentQuery, childQuery, DefaultChildLimitPerParent)
    {
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }

    public override Weight CreateWeight(IndexSearcher searcher, Lucene.Search.ScoreMode scoreMode, float boost)
    {
        return new ParentsChildrenBlockJoinWeight(this, parentFilter, parentQuery.CreateWeight(searcher, scoreMode, boost), childQuery.CreateWeight(searcher, scoreMode, boost), childLimitPerParent, scoreMode.NeedsScores, scoreCombiner);
    }

    /// <summary>
    /// Return the parent query.
    /// </summary>
    public virtual Query ParentQuery => parentQuery;

    /// <summary>
    /// Return the child query.
    /// </summary>
    public virtual Query ChildQuery => childQuery;

    internal class ParentsChildrenBlockJoinWeight : Weight
    {
        private readonly IBitSetProducer parentFilter;
        private readonly Weight parentWeight;
        private readonly Weight childWeight;
        private readonly int childLimitPerParent;
        private readonly bool doScores;
        private readonly Func<float, float, float> scoreCombiner;
        private readonly HashSet<LeafReaderContext> seenContexts = new HashSet<LeafReaderContext>();

        public ParentsChildrenBlockJoinWeight(Query query, IBitSetProducer parentFilter, Weight parentWeight, Weight childWeight, int childLimitPerParent, bool doScores, Func<float, float, float> scoreCombiner) : base(query)
        {
            this.parentFilter = parentFilter;
            this.parentWeight = parentWeight;
            this.childWeight = childWeight;
            this.childLimitPerParent = childLimitPerParent;
            this.doScores = doScores;
            this.scoreCombiner = scoreCombiner;
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            ParentsChildrenBlockJoinScorer scorer = (ParentsChildrenBlockJoinScorer)GetScorer(context);
            if (scorer != null && scorer.GetIterator().Advance(doc) == doc)
            {
                int parentDoc = scorer.ParentDoc;
                int childDoc = scorer.DocID;

                return Explanation.Match(scorer.Score(), string.Format(Locale.Root, "Score based on parent document {0} and child document {1} ", parentDoc + context.DocBase, childDoc + context.DocBase), parentWeight.Explain(context, parentDoc), childWeight.Explain(context, childDoc));
            }

            return Explanation.NoMatch("Not a match");
        }

        public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
        {
            if (!seenContexts.Add(context))
            {
                throw new InvalidOperationException("ParentsChildrenBlockJoinQuery does not support intraSegment concurrency. Context " + context + " was already seen.");
            }

            BitSet parentBits = parentFilter.GetBitSet(context);
            if (parentBits == null)
            {
                return null;
            }

            ScorerSupplier parentScorerSupplier = parentWeight.GetScorerSupplier(context);
            ScorerSupplier childScorerSupplier = childWeight.GetScorerSupplier(context);

            if (parentScorerSupplier == null || childScorerSupplier == null)
            {
                return null;
            }

            return new AnonymousScorerSupplier(this, parentScorerSupplier, childScorerSupplier, parentBits);
        }

        private sealed class AnonymousScorerSupplier(ParentsChildrenBlockJoinWeight pclass, ScorerSupplier parentScorerSupplier, ScorerSupplier childScorerSupplier, BitSet parentBits) : ScorerSupplier
        {
            private long cost = -1;

            public override Scorer Get(long leadCost)
            {
                Scorer parentScorer = parentScorerSupplier.Get(leadCost);
                Scorer childScorer = childScorerSupplier.Get(leadCost);
                return new ParentsChildrenBlockJoinScorer(parentBits, parentScorer, childScorer, pclass.childLimitPerParent, pclass.doScores, pclass.scoreCombiner);
            }

            public override long Cost
            {
                get
                {
                    if (cost == -1)
                    { // Calculate cost based on parent and child costs // The cost should reflect the number of documents that will be visited
                        long parentCost = parentScorerSupplier.Cost;
                        long childCost = childScorerSupplier.Cost; // The actual cost depends on how many children per parent we'll visit
                        cost = Math.Min(parentCost * pclass.childLimitPerParent, childCost);
                    }

                    return cost;
                }
            }

            public override void SetTopLevelScoringClause()
            {
                // Propagate to both parent and child scorers
                parentScorerSupplier.SetTopLevelScoringClause();
                childScorerSupplier.SetTopLevelScoringClause();
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return parentWeight.IsCacheable(ctx) && childWeight.IsCacheable(ctx);
        }

        public override IMatches GetMatches(LeafReaderContext context, int doc)
        {
            IMatches parentMatch = parentWeight.GetMatches(context, doc);
            IMatches childMatch = childWeight.GetMatches(context, doc);

            if (parentMatch == null && childMatch == null)
            {
                // Neither matches
                return null;
            }
            // Combine non-null matches
            IList<IMatches> subMatches = new List<IMatches>();
            if (parentMatch != null)
                subMatches.Add(parentMatch);
            if (childMatch != null)
                subMatches.Add(childMatch);
            return MatchesUtils.FromSubMatches(subMatches);
        }
    }

    internal class ParentsChildrenBlockJoinScorer : Scorer
    {
        private readonly BitSet parentBits;
        private readonly Scorer parentScorer;
        private readonly DocIdSetIterator parentIt;
        private readonly Scorer childScorer;
        private readonly DocIdSetIterator childIt;
        private readonly int childLimitPerParent;
        private readonly bool doScores;
        private readonly Func<float, float, float> scoreCombiner;
        private float parentScore;
        private float childScore;

        private int parentDoc = 0;
        private int childDoc = -1;
        private int childDocCount = 0;

        public ParentsChildrenBlockJoinScorer(BitSet parentBits, Scorer parentScorer, Scorer childScorer, int childLimitPerParent, bool doScores, Func<float, float, float> scoreCombiner)
        {
            this.parentBits = parentBits;
            this.parentScorer = parentScorer;
            this.parentIt = parentScorer.GetIterator();
            this.childScorer = childScorer;
            this.childIt = childScorer.GetIterator();
            this.childLimitPerParent = childLimitPerParent;
            this.doScores = doScores;
            this.scoreCombiner = scoreCombiner;
        }

        public override ICollection<ChildScorable> GetChildren()
        {
            return Arrays.AsList(new ChildScorable(parentScorer, "BLOCK_JOIN"), new ChildScorable(childScorer, "BLOCK_JOIN"));
        }

        public override DocIdSetIterator GetIterator()
        {
            return new AnonymousDocIdSetIterator(this);
        }

        private sealed class AnonymousDocIdSetIterator(ParentsChildrenBlockJoinScorer pclass) : DocIdSetIterator
        {
            public override int DocID => pclass.childDoc;

            public override int NextDoc()
            {
                if (pclass.childDocCount < pclass.childLimitPerParent)
                {
                    pclass.childDoc = pclass.childIt.NextDoc();
                }

                // Need to move to the next parent if we have exhausted the current parent or child is out
                // of
                // the current parent block
                if (pclass.childDocCount >= pclass.childLimitPerParent || pclass.childDoc >= pclass.parentDoc)
                {
                    pclass.childDocCount = 0;
                    pclass.parentDoc = pclass.parentIt.NextDoc();
                    if (pclass.parentDoc == 0)
                    {
                        // first parent doc has no children
                        pclass.parentDoc = pclass.parentIt.NextDoc();
                    }

                    pclass.ValidateParentDoc();
                }

                // Adjust the parentIt and childIt so that they are in the same block
                AlignParentAndChildIterator();

                if (Exhausted())
                {
                    pclass.childDoc = pclass.parentDoc = NoMoreDocs;
                    return pclass.childDoc;
                }

                if (pclass.doScores)
                {
                    pclass.childScore = pclass.childScorer.Score();
                    pclass.parentScore = pclass.parentScorer.Score();
                }

                pclass.childDocCount++;
                return pclass.childDoc;
            }

            public override int Advance(int target)
            {
                if (target <= pclass.childDoc)
                {
                    return pclass.childDoc;
                }

                pclass.childDoc = pclass.childIt.Advance(target);
                if (pclass.childDocCount >= pclass.childLimitPerParent || pclass.childDoc >= pclass.parentDoc)
                {
                    // need to move to the next parent block
                    pclass.childDocCount = 0;
                    if (pclass.childDoc <= pclass.parentDoc)
                    {
                        pclass.parentDoc = pclass.parentIt.NextDoc();
                    }
                    else
                    {
                        pclass.parentDoc = pclass.parentIt.Advance(pclass.childDoc);
                    }

                    pclass.ValidateParentDoc();

                    // Adjust the parentIt and childIt so that they are in the same block
                    AlignParentAndChildIterator();
                }

                if (Exhausted())
                {
                    pclass.childDoc = pclass.parentDoc = NoMoreDocs;
                    return pclass.childDoc;
                }

                if (pclass.doScores)
                {
                    pclass.childScore = pclass.childScorer.Score();
                    pclass.parentScore = pclass.parentScorer.Score();
                }

                pclass.childDocCount++;
                return pclass.childDoc;
            }

            private void AlignParentAndChildIterator()
            {
                while (!Exhausted())
                {
                    int firstChild = pclass.parentBits.PrevSetBit(pclass.parentDoc - 1) + 1;
                    if (pclass.childDoc >= firstChild && pclass.childDoc < pclass.parentDoc)
                    {
                        // order is correct , childDoc is within a valid parent block
                        break;
                    }
                    else if (pclass.childDoc < firstChild)
                    {
                        // childDoc is before the current parent block, advance the child iterator
                        pclass.childDoc = pclass.childIt.Advance(firstChild);
                    }
                    else
                    {
                        // childDoc is after the current parent block, advance the parent iterator
                        // when childDoc equals to parentDoc we skip to the next parent as well
                        if (pclass.childDoc == pclass.parentDoc)
                        {
                            pclass.parentDoc = pclass.parentIt.NextDoc();
                        }
                        else
                        {
                            pclass.parentDoc = pclass.parentIt.Advance(pclass.childDoc);
                        }

                        pclass.ValidateParentDoc();
                    }
                }
            }

            public override long Cost
            {
                get
                {
                    if (pclass.childLimitPerParent == DefaultChildLimitPerParent)
                    { // When there's no limit, we'll visit all child documents for each parent
                        return pclass.childIt.Cost;
                    }
                    else
                    { // When there's a limit, we'll visit at most childLimitPerParent child documents // for each parent that matches the parent query
                        return Math.Min(pclass.childIt.Cost, pclass.parentIt.Cost * pclass.childLimitPerParent);
                    }
                }
            }

            private bool Exhausted()
            {
                return pclass.childIt.DocID == NoMoreDocs || pclass.parentIt.DocID == NoMoreDocs;
            }
        }

        /// <summary>
        /// Detect mis-use, where provided parent query in fact sometimes returns child documents.
        /// </summary>
        private void ValidateParentDoc()
        {
            if (parentDoc != DocIdSetIterator.NoMoreDocs && !parentBits.Get(parentDoc))
            {
                throw new InvalidOperationException(InvalidQueryMessage + parentDoc);
            }
        }

        public override int DocID => childDoc;

        public override float Score()
        {
            if (doScores)
            {
                return scoreCombiner(parentScore, childScore);
            }

            return 1.0F;
        }

        public override float GetMaxScore(int upTo)
        {
            return float.PositiveInfinity;
        }

        internal virtual int ParentDoc => parentDoc;
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Query parentRewrite = parentQuery.Rewrite(indexSearcher);
        Query childRewrite = childQuery.Rewrite(indexSearcher);
        if (parentRewrite != parentQuery || childRewrite != childQuery)
        {
            return new ParentsChildrenBlockJoinQuery(parentFilter, parentRewrite, childRewrite, childLimitPerParent);
        }
        else
        {
            return base.Rewrite(indexSearcher);
        }
    }

    public override string ToString(string field)
    {
        return "ParentsChildrenBlockJoinQuery(parentQuery=" + parentQuery + ", childQuery=" + childQuery + ")";
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((ParentsChildrenBlockJoinQuery)other);
    }

    private bool EqualsTo(ParentsChildrenBlockJoinQuery other)
    {
        return parentFilter.Equals(other.parentFilter) && parentQuery.Equals(other.parentQuery) && childQuery.Equals(other.childQuery) && childLimitPerParent == other.childLimitPerParent && scoreCombiner.Equals(other.scoreCombiner);
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int hash = ClassHash;
        hash = prime * hash + parentFilter.GetHashCode();
        hash = prime * hash + parentQuery.GetHashCode();
        hash = prime * hash + childQuery.GetHashCode();
        hash = prime * hash + childLimitPerParent;
        hash = prime * hash + scoreCombiner.GetHashCode();
        return hash;
    }
}
