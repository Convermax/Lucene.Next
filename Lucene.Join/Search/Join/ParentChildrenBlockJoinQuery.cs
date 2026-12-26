using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Join;

/// <summary>
/// A query that returns all the matching child documents for a specific parent document indexed
/// together in the same block. The provided child query determines which matching child doc is being
/// returned.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class ParentChildrenBlockJoinQuery : Query
{
    private readonly IBitSetProducer parentFilter;
    private readonly Query childQuery;
    private readonly int parentDocId;

    /// <summary>
    /// Creates a <c>ParentChildrenBlockJoinQuery</c> instance
    /// </summary>
    /// <param name="parentFilter">A filter identifying parent documents.</param>
    /// <param name="childQuery">A child query that determines which child docs are matching</param>
    /// <param name="parentDocId">The top level doc id of that parent to return children documents for</param>
    public ParentChildrenBlockJoinQuery(IBitSetProducer parentFilter, Query childQuery, int parentDocId)
    {
        this.parentFilter = parentFilter;
        this.childQuery = childQuery;
        this.parentDocId = parentDocId;
    }

    public override bool Equals(Query obj)
    {
        if (SameClassAs(obj) == false)
        {
            return false;
        }

        ParentChildrenBlockJoinQuery other = (ParentChildrenBlockJoinQuery)obj;
        return parentFilter.Equals(other.parentFilter) && childQuery.Equals(other.childQuery) && parentDocId == other.parentDocId;
    }

    public override int GetHashCode()
    {
        int hash = ClassHash;
        hash = 31 * hash + parentFilter.GetHashCode();
        hash = 31 * hash + childQuery.GetHashCode();
        hash = 31 * hash + parentDocId;
        return hash;
    }

    public override string ToString(string field)
    {
        return "ParentChildrenBlockJoinQuery (" + childQuery + ")";
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }

    public override Query Rewrite(IndexSearcher indexSearcher)
    {
        Query childRewrite = childQuery.Rewrite(indexSearcher);
        if (childRewrite != childQuery)
        {
            return new ParentChildrenBlockJoinQuery(parentFilter, childRewrite, parentDocId);
        }
        else
        {
            return base.Rewrite(indexSearcher);
        }
    }

    public override Weight CreateWeight(IndexSearcher searcher, Lucene.Search.ScoreMode scoreMode, float boost)
    {
        Weight childWeight = childQuery.CreateWeight(searcher, scoreMode, boost);
        int readerIndex = ReaderUtil.GetSubIndex(parentDocId, searcher.IndexReader.Leaves);
        return new AnonymousWeight(this, readerIndex, childWeight);
    }

    private sealed class AnonymousWeight(ParentChildrenBlockJoinQuery pclass, int readerIndex, Weight childWeight) : Weight(pclass)
    {
        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            return Explanation.NoMatch("Not implemented, use ToParentBlockJoinQuery explain why a document matched");
        }

        public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
        {
            // Child docs only reside in a single segment, so no need to evaluate all segments
            if (context.Ord != readerIndex)
            {
                return null;
            }

            int localParentDocId = pclass.parentDocId - context.DocBase;
            // If parentDocId == 0 then a parent doc doesn't have child docs, because child docs are
            // stored
            // before the parent doc and because parent doc is 0 we can safely assume that there are no
            // child docs.
            if (localParentDocId == 0)
            {
                return null;
            }

            BitSet parents = pclass.parentFilter.GetBitSet(context);
            int firstChildDocId = parents.PrevSetBit(localParentDocId - 1) + 1;
            // A parent doc doesn't have child docs, so we can early exit here:
            if (firstChildDocId == localParentDocId)
            {
                return null;
            }

            Scorer childrenScorer = childWeight.GetScorer(context);
            if (childrenScorer == null)
            {
                return null;
            }

            DocIdSetIterator childrenIterator = childrenScorer.GetIterator();
            DocIdSetIterator it = new AnonymousDocIdSetIterator(firstChildDocId, localParentDocId, childrenIterator);
            var scorer = new AnonymousScorer(it, childrenScorer);
            return new DefaultScorerSupplier(scorer);
        }

        private sealed class AnonymousDocIdSetIterator(int firstChildDocId, int localParentDocId, DocIdSetIterator childrenIterator) : DocIdSetIterator
        {
            internal int doc = -1;

            public override int DocID => doc;

            public override int NextDoc()
            {
                return Advance(doc + 1);
            }

            public override int Advance(int target)
            {
                target = Math.Max(firstChildDocId, target);
                if (target >= localParentDocId)
                {
                    // We're outside the child nested scope, so it is done
                    return doc = NoMoreDocs;
                }
                else
                {
                    int advanced = childrenIterator.Advance(target);
                    if (advanced >= localParentDocId)
                    {
                        // We're outside the child nested scope, so it is done
                        return doc = NoMoreDocs;
                    }
                    else
                    {
                        return doc = advanced;
                    }
                }
            }

            public override long Cost => Math.Min(childrenIterator.Cost, localParentDocId - firstChildDocId);
        }

        private sealed class AnonymousScorer(DocIdSetIterator it, Scorer childrenScorer) : Scorer
        {
            public override int DocID => it.DocID;

            public override float Score()
            {
                return childrenScorer.Score();
            }

            public override float GetMaxScore(int upTo)
            {
                return float.PositiveInfinity;
            }

            public override DocIdSetIterator GetIterator()
            {
                return it;
            }
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return false; // TODO delegate to IBitSetProducer?
        }
    }
}
