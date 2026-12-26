using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Join;

/// <summary>
/// Just like <see cref="ToParentBlockJoinQuery"/>, except this query joins in reverse: you provide a Query
/// matching parent documents and it joins down to child documents.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class ToChildBlockJoinQuery : Query
{
    /// <summary>
    /// Message thrown from <see cref="ToChildBlockJoinScorer.ValidateParentDoc"/> on misuse, when the parent
    /// query incorrectly returns child docs.
    /// </summary>
    internal static readonly string InvalidQueryMessage = "Parent query must not match any docs besides parent filter. " + "Combine them as must (+) and must-not (-) clauses to find a problem doc. docID=";

    internal static readonly string IllegalAdvanceOnParent = "Expect to be advanced on child docs only. got docID=";

    private readonly IBitSetProducer parentsFilter;
    private readonly Query parentQuery;

    /// <summary>
    /// Create a ToChildBlockJoinQuery.
    /// </summary>
    /// <param name="parentQuery">Query that matches parent documents</param>
    /// <param name="parentsFilter">Filter identifying the parent documents.</param>
    public ToChildBlockJoinQuery(Query parentQuery, IBitSetProducer parentsFilter)
    {
        this.parentQuery = parentQuery;
        this.parentsFilter = parentsFilter;
    }

    public override void Visit(QueryVisitor visitor)
    {
        visitor.VisitLeaf(this);
    }

    public override Weight CreateWeight(IndexSearcher searcher, Lucene.Search.ScoreMode scoreMode, float boost)
    {
        return new ToChildBlockJoinWeight(this, parentQuery.CreateWeight(searcher, scoreMode, boost), parentsFilter, scoreMode.NeedsScores);
    }

    /// <summary>
    /// Return our parent query.
    /// </summary>
    public virtual Query ParentQuery => parentQuery;

    private class ToChildBlockJoinWeight : FilterWeight
    {
        private readonly IBitSetProducer parentsFilter;
        private readonly bool doScores;

        public ToChildBlockJoinWeight(Query joinQuery, Weight parentWeight, IBitSetProducer parentsFilter, bool doScores) : base(joinQuery, parentWeight)
        {
            this.parentsFilter = parentsFilter;
            this.doScores = doScores;
        }

        // NOTE: acceptDocs applies (and is checked) only in the
        // child document space
        public override ScorerSupplier GetScorerSupplier(LeafReaderContext readerContext)
        {
            Scorer parentScorer = @in.GetScorer(readerContext);

            if (parentScorer == null)
            {
                // No matches
                return null;
            }

            // NOTE: this doesn't take acceptDocs into account, the responsibility
            // to not match deleted docs is on the scorer
            BitSet parents = parentsFilter.GetBitSet(readerContext);
            if (parents == null)
            {
                // No parents
                return null;
            }

            var scorer = new ToChildBlockJoinScorer(parentScorer, parents, doScores);
            return new DefaultScorerSupplier(scorer);
        }

        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            ToChildBlockJoinScorer scorer = (ToChildBlockJoinScorer)GetScorer(context);
            if (scorer != null && scorer.GetIterator().Advance(doc) == doc)
            {
                int parentDoc = scorer.ParentDoc;
                return Explanation.Match(scorer.Score(), string.Format(Locale.Root, "Score based on parent document {0}", parentDoc + context.DocBase), @in.Explain(context, parentDoc));
            }

            return Explanation.NoMatch("Not a match");
        }

        public override int Count(LeafReaderContext context)
        {
            return -1;
        }
    }

    internal class ToChildBlockJoinScorer : Scorer
    {
        private readonly Scorer parentScorer;
        private readonly DocIdSetIterator parentIt;
        private readonly BitSet parentBits;
        private readonly bool doScores;

        private float parentScore;

        private int childDoc = -1;
        private int parentDoc = 0;

        public ToChildBlockJoinScorer(Scorer parentScorer, BitSet parentBits, bool doScores)
        {
            this.doScores = doScores;
            this.parentBits = parentBits;
            this.parentScorer = parentScorer;
            this.parentIt = parentScorer.GetIterator();
        }

        public override ICollection<ChildScorable> GetChildren()
        {
            return Collections.Singleton(new ChildScorable(parentScorer, "BLOCK_JOIN"));
        }

        public override DocIdSetIterator GetIterator()
        {
            return new AnonymousDocIdSetIterator(this);
        }

        private sealed class AnonymousDocIdSetIterator(ToChildBlockJoinScorer pclass) : DocIdSetIterator
        {
            public override int DocID => pclass.childDoc;

            public override int NextDoc()
            {
                // System.out.println("Q.nextDoc() parentDoc=" + parentDoc + " childDoc=" + childDoc);
                while (true)
                {
                    if (pclass.childDoc + 1 == pclass.parentDoc)
                    {
                        // OK, we are done iterating through all children
                        // matching this one parent doc, so we now nextDoc()
                        // the parent.  Use a while loop because we may have
                        // to skip over some number of parents w/ no
                        // children:
                        while (true)
                        {
                            pclass.parentDoc = pclass.parentIt.NextDoc();
                            pclass.ValidateParentDoc();

                            if (pclass.parentDoc == 0)
                            {
                                // Degenerate but allowed: first parent doc has no children
                                // TODO: would be nice to pull initial parent
                                // into ctor so we can skip this if... but it's
                                // tricky because scorer must return -1 for
                                // .doc() on init...
                                pclass.parentDoc = pclass.parentIt.NextDoc();
                                pclass.ValidateParentDoc();
                            }

                            if (pclass.parentDoc == NoMoreDocs)
                            {
                                pclass.childDoc = NoMoreDocs;
                                // System.out.println("  END");
                                return pclass.childDoc;
                            }

                            // Go to first child for this next parentDoc:
                            pclass.childDoc = 1 + pclass.parentBits.PrevSetBit(pclass.parentDoc - 1);

                            if (pclass.childDoc == pclass.parentDoc)
                            {
                                // This parent has no children; continue
                                // parent loop so we move to next parent
                                continue;
                            }

                            if (pclass.childDoc < pclass.parentDoc)
                            {
                                if (pclass.doScores)
                                {
                                    pclass.parentScore = pclass.parentScorer.Score();
                                }
                                // System.out.println("  " + childDoc);
                                return pclass.childDoc;
                            }
                            else
                            {
                                // Degenerate but allowed: parent has no children
                            }
                        }
                    }
                    else
                    {
                        if (Asserts.Enabled && !(pclass.childDoc < pclass.parentDoc))
                            throw new InvalidOperationException("childDoc=" + pclass.childDoc + " parentDoc=" + pclass.parentDoc);
                        pclass.childDoc++;
                        // System.out.println("  " + childDoc);
                        return pclass.childDoc;
                    }
                }
            }

            public override int Advance(int childTarget)
            {
                if (childTarget >= pclass.parentDoc)
                {
                    if (childTarget == NoMoreDocs)
                    {
                        return pclass.childDoc = pclass.parentDoc = NoMoreDocs;
                    }

                    pclass.parentDoc = pclass.parentIt.Advance(childTarget + 1);
                    pclass.ValidateParentDoc();

                    if (pclass.parentDoc == NoMoreDocs)
                    {
                        return pclass.childDoc = NoMoreDocs;
                    }

                    // scan to the first parent that has children
                    while (true)
                    {
                        int firstChild = pclass.parentBits.PrevSetBit(pclass.parentDoc - 1) + 1;
                        if (firstChild != pclass.parentDoc)
                        {
                            // this parent has children
                            childTarget = Math.Max(childTarget, firstChild);
                            break;
                        }
                        // parent with no children, move to the next one
                        pclass.parentDoc = pclass.parentIt.NextDoc();
                        pclass.ValidateParentDoc();
                        if (pclass.parentDoc == NoMoreDocs)
                        {
                            return pclass.childDoc = NoMoreDocs;
                        }
                    }

                    if (pclass.doScores)
                    {
                        pclass.parentScore = pclass.parentScorer.Score();
                    }
                }

                if (Asserts.Enabled && !(childTarget < pclass.parentDoc))
                    throw new InvalidOperationException("childTarget<pclass.parentDoc");
                if (Asserts.Enabled && !(!pclass.parentBits.Get(childTarget)))
                    throw new InvalidOperationException("!pclass.parentBits.Get(childTarget)");
                pclass.childDoc = childTarget;
                // System.out.println("  " + childDoc);
                return pclass.childDoc;
            }

            public override long Cost => pclass.parentIt.Cost;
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
            return parentScore;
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
        if (parentRewrite != parentQuery)
        {
            return new ToChildBlockJoinQuery(parentRewrite, parentsFilter);
        }
        else
        {
            return base.Rewrite(indexSearcher);
        }
    }

    public override string ToString(string field)
    {
        return "ToChildBlockJoinQuery (" + parentQuery.ToString() + ")";
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((ToChildBlockJoinQuery)other);
    }

    private bool EqualsTo(ToChildBlockJoinQuery other)
    {
        return parentQuery.Equals(other.parentQuery) && parentsFilter.Equals(other.parentsFilter);
    }

    public override int GetHashCode()
    {
        int prime = 31;
        int hash = ClassHash;
        hash = prime * hash + parentQuery.GetHashCode();
        hash = prime * hash + parentsFilter.GetHashCode();
        return hash;
    }
}
