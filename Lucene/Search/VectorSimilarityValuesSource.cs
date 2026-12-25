using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// An abstract class that provides the vector similarity scores between the query vector and the
/// <c>Lucene.Documents.KnnFloatVectorField</c> or <c>Lucene.Documents.KnnByteVectorField</c> for documents.
/// </summary>
internal abstract class VectorSimilarityValuesSource : DoubleValuesSource
{
    protected readonly string fieldName;
    public VectorSimilarityValuesSource(string fieldName)
    {
        this.fieldName = fieldName;
    }

    public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
    {
        IVectorScorer scorer = GetScorer(ctx);
        if (scorer == null)
        {
            return DoubleValues.EMPTY;
        }

        DocIdSetIterator iterator = scorer.GetEnumerator();
        return new AnonymousDoubleValues(scorer, iterator);
    }

    private sealed class AnonymousDoubleValues : DoubleValues
    {
        public override double DoubleValue()
        {
            return scorer.Score();
        }

        public override bool AdvanceExact(int doc)
        {
            return doc >= iterator.DocID() && (iterator.DocID() == doc || iterator.Advance(doc) == doc);
        }

        private readonly IVectorScorer scorer;
        private readonly DocIdSetIterator iterator;
        public AnonymousDoubleValues(IVectorScorer scorer, DocIdSetIterator iterator)
        {
            this.scorer = scorer;
            this.iterator = iterator;
        }
    }

    protected abstract IVectorScorer GetScorer(LeafReaderContext ctx);
    public override bool NeedsScores()
    {
        return false;
    }

    public override DoubleValuesSource Rewrite(IndexSearcher reader)
    {
        return this;
    }

    public override bool IsCacheable(LeafReaderContext ctx)
    {
        return true;
    }
}
