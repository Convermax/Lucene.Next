using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Join;

internal class TermsIncludingScoreQuery : Query, IAccountable
{
    protected static readonly long BaseRamBytes = RamUsageEstimator.ShallowSizeOfInstance(typeof(TermsIncludingScoreQuery));

    private readonly ScoreMode scoreMode;
    private readonly string toField;
    private readonly bool multipleValuesPerDocument;
    private readonly BytesRefHash terms;
    private readonly float[] scores;
    private readonly int[] ords;

    // These fields are used for equals() and hashcode() only
    private readonly Query fromQuery;
    private readonly string fromField;
    // id of the context rather than the context itself in order not to hold references to index
    // readers
    private readonly object topReaderContextId;

    private readonly long ramBytesUsed; // cache

    internal TermsIncludingScoreQuery(ScoreMode scoreMode, string toField, bool multipleValuesPerDocument, BytesRefHash terms, float[] scores, string fromField, Query fromQuery, object indexReaderContextId)
    {
        this.scoreMode = scoreMode;
        this.toField = toField;
        this.multipleValuesPerDocument = multipleValuesPerDocument;
        this.terms = terms;
        this.scores = scores;
        this.ords = terms.Sort();

        this.fromField = fromField;
        this.fromQuery = fromQuery;
        this.topReaderContextId = indexReaderContextId;

        this.ramBytesUsed = BaseRamBytes + RamUsageEstimator.SizeOfObject(fromField) + RamUsageEstimator.SizeOfObject(fromQuery, RamUsageEstimator.QueryDefaultRamBytesUsed) + RamUsageEstimator.SizeOfObject(ords) + RamUsageEstimator.SizeOfObject(scores) + RamUsageEstimator.SizeOfObject(terms) + RamUsageEstimator.SizeOfObject(toField);
    }

    public override string ToString(string @string)
    {
        return string.Format(Locale.Root, "TermsIncludingScoreQuery{{field={0};fromQuery={1}}}", toField, fromQuery);
    }

    public override void Visit(QueryVisitor visitor)
    {
        if (visitor.AcceptField(toField))
        {
            visitor.VisitLeaf(this);
        }
    }

    public override bool Equals(Query other)
    {
        return SameClassAs(other) && EqualsTo((TermsIncludingScoreQuery)other);
    }

    private bool EqualsTo(TermsIncludingScoreQuery other)
    {
        return Objects.Equals(scoreMode, other.scoreMode) && Objects.Equals(toField, other.toField) && Objects.Equals(fromField, other.fromField) && Objects.Equals(fromQuery, other.fromQuery) && Objects.Equals(topReaderContextId, other.topReaderContextId);
    }

    public override int GetHashCode()
    {
        return ClassHash + Objects.Hash(scoreMode, toField, fromField, fromQuery, topReaderContextId);
    }

    public long RamBytesUsed => ramBytesUsed;

    public override Weight CreateWeight(IndexSearcher searcher, Lucene.Search.ScoreMode scoreMode, float boost)
    {
        if (scoreMode.NeedsScores == false)
        {
            // We don't need scores then quickly change the query:
            TermsQuery termsQuery = new TermsQuery(toField, terms, fromField, fromQuery, topReaderContextId);
            return searcher.Rewrite(termsQuery).CreateWeight(searcher, Lucene.Search.ScoreMode.CompleteNoScores, boost);
        }

        return new AnonymousWeight(this, boost);
    }

    private sealed class AnonymousWeight(TermsIncludingScoreQuery pclass, float boost) : Weight(pclass)
    {
        public override Explanation Explain(LeafReaderContext context, int doc)
        {
            Terms terms = context.Reader.GetTerms(pclass.toField);
            if (terms != null)
            {
                TermsEnum segmentTermsEnum = terms.GetIterator();
                BytesRef spare = new BytesRef();
                PostingsEnum postingsEnum = null;
                for (int i = 0; i < pclass.terms.Count; i++)
                {
                    if (segmentTermsEnum.SeekExact(pclass.terms.Get(pclass.ords[i], spare)))
                    {
                        postingsEnum = segmentTermsEnum.GetPostings(postingsEnum, PostingsEnum.None);
                        if (postingsEnum.Advance(doc) == doc)
                        {
                            float score = pclass.scores[pclass.ords[i]];
                            if (boost == 1.0F)
                            {
                                return Explanation.Match(score, "Score based on join value " + segmentTermsEnum.Term.Utf8ToString());
                            }
                            else
                            {
                                return Explanation.Match(score * boost, "Score based on join value " + segmentTermsEnum.Term.Utf8ToString() + "^" + JavaText.Format(boost));
                            }
                        }
                    }
                }
            }

            return Explanation.NoMatch("Not a match");
        }

        public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
        {
            Scorer scorer;
            Terms terms = context.Reader.GetTerms(pclass.toField);
            if (terms == null)
            {
                return null;
            }

            // what is the runtime...seems ok?
            long cost = context.Reader.MaxDoc * terms.Count;

            TermsEnum segmentTermsEnum = terms.GetIterator();
            if (pclass.multipleValuesPerDocument)
            {
                scorer = new MVInOrderScorer(pclass, segmentTermsEnum, context.Reader.MaxDoc, cost, boost);
            }
            else
            {
                scorer = new SVInOrderScorer(pclass, segmentTermsEnum, context.Reader.MaxDoc, cost, boost);
            }

            return new DefaultScorerSupplier(scorer);
        }

        public override bool IsCacheable(LeafReaderContext ctx)
        {
            return true;
        }
    }

    internal class SVInOrderScorer : Scorer
    {
        internal readonly TermsIncludingScoreQuery outer;
        internal readonly DocIdSetIterator matchingDocsIterator;
        internal readonly float[] scores;
        internal readonly long cost;
        internal readonly float boost;

        internal SVInOrderScorer(TermsIncludingScoreQuery outer, TermsEnum termsEnum, int maxDoc, long cost, float boost)
        {
            this.outer = outer;
            FixedBitSet matchingDocs = new FixedBitSet(maxDoc);
            this.scores = new float[maxDoc];
            FillDocsAndScores(matchingDocs, termsEnum);
            this.matchingDocsIterator = new BitSetIterator(matchingDocs, cost);
            this.cost = cost;
            this.boost = boost;
        }

        protected virtual void FillDocsAndScores(FixedBitSet matchingDocs, TermsEnum termsEnum)
        {
            BytesRef spare = new BytesRef();
            PostingsEnum postingsEnum = null;
            for (int i = 0; i < outer.terms.Count; i++)
            {
                if (termsEnum.SeekExact(outer.terms.Get(outer.ords[i], spare)))
                {
                    postingsEnum = termsEnum.GetPostings(postingsEnum, PostingsEnum.None);
                    float score = outer.scores[outer.ords[i]];
                    for (int doc = postingsEnum.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = postingsEnum.NextDoc())
                    {
                        matchingDocs.Set(doc);
                        // In the case the same doc is also related to a another doc, a score might be
                        // overwritten. I think this
                        // can only happen in a many-to-many relation
                        scores[doc] = score;
                    }
                }
            }
        }

        public override float Score()
        {
            return scores[DocID] * boost;
        }

        public override float GetMaxScore(int upTo)
        {
            return float.PositiveInfinity;
        }

        public override int DocID => matchingDocsIterator.DocID;

        public override DocIdSetIterator GetIterator()
        {
            return matchingDocsIterator;
        }
    }

    // This scorer deals with the fact that a document can have more than one score from multiple
    // related documents.
    internal class MVInOrderScorer : SVInOrderScorer
    {
        internal MVInOrderScorer(TermsIncludingScoreQuery outer, TermsEnum termsEnum, int maxDoc, long cost, float boost) : base(outer, termsEnum, maxDoc, cost, boost)
        {
        }

        protected override void FillDocsAndScores(FixedBitSet matchingDocs, TermsEnum termsEnum)
        {
            BytesRef spare = new BytesRef();
            PostingsEnum postingsEnum = null;
            for (int i = 0; i < outer.terms.Count; i++)
            {
                if (termsEnum.SeekExact(outer.terms.Get(outer.ords[i], spare)))
                {
                    postingsEnum = termsEnum.GetPostings(postingsEnum, PostingsEnum.None);
                    float score = outer.scores[outer.ords[i]];
                    for (int doc = postingsEnum.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = postingsEnum.NextDoc())
                    {
                        // I prefer this:
                        /*if (scores[doc] < score) {
                        scores[doc] = score;
                        matchingDocs.set(doc);
                        }*/
                        // But this behaves the same as MVInnerScorer and only then the tests will pass:
                        if (!matchingDocs.GetAndSet(doc))
                        {
                            scores[doc] = score;
                        }
                    }
                }
            }
        }
    }
}
