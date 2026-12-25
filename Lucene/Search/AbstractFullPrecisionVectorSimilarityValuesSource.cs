using Lucene.Index;

namespace Lucene.Search;

/// <summary>
/// Base class for <see cref="DoubleValuesSource"/> implementations that compute vector similarity between
/// a query vector and the raw full precision vectors of a KNN vector field. Subclasses supply the
/// vector-type-specific access to the field values, leaving the common scoring flow here.
/// </summary>
public abstract class AbstractFullPrecisionVectorSimilarityValuesSource : DoubleValuesSource
{
    protected readonly string fieldName;
    protected readonly VectorSimilarityFunction? vectorSimilarityFunction;

    protected AbstractFullPrecisionVectorSimilarityValuesSource(string fieldName, VectorSimilarityFunction? vectorSimilarityFunction)
    {
        this.fieldName = fieldName;
        this.vectorSimilarityFunction = vectorSimilarityFunction;
    }

    /// <summary>
    /// Returns the full precision similarity scores for documents in the given leaf.
    /// </summary>
    public virtual DoubleValues GetSimilarityScores(LeafReaderContext ctx)
    {
        return GetValues(ctx, null);
    }

    public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
    {
        KnnVectorValues vectorValues = GetVectorValues(ctx);
        if (vectorValues == null)
        {
            CheckField(ctx);
            return DoubleValues.EMPTY;
        }

        FieldInfo fi = ctx.Reader().GetFieldInfos().FieldInfo(fieldName);
        if (fi.GetVectorDimension() != QueryDimension())
        {
            throw new ArgumentException("Query vector dimension does not match field dimension: " + QueryDimension() + " != " + fi.GetVectorDimension());
        }

        // A separate view is used for prefetching so that running ahead of the scoring position does
        // not disturb the iterator that advanceExact()/doubleValue() rely on.
        KnnVectorValues prefetchValues = vectorValues.Copy();
        KnnVectorValues.DocIndexIterator prefetchIterator = prefetchValues.GetEnumerator();

        if (vectorSimilarityFunction == null)
        {
            IVectorScorer scorer = FullPrecisionRescorer(vectorValues);
            if (scorer == null)
            {
                return DoubleValues.EMPTY;
            }

            DocIdSetIterator iterator1 = scorer.GetEnumerator();
            return new AnonymousDoubleValues(scorer, iterator1, prefetchIterator, prefetchValues);
        }

        KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
        return new AnonymousDoubleValues1(this, vectorValues, iterator, prefetchIterator, prefetchValues);
    }

    private sealed class AnonymousDoubleValues(IVectorScorer scorer, DocIdSetIterator iterator, KnnVectorValues.DocIndexIterator prefetchIterator, KnnVectorValues prefetchValues) : DoubleValues
    {
        public override double DoubleValue()
        {
            return scorer.Score();
        }

        public override bool AdvanceExact(int doc)
        {
            return doc >= iterator.DocID() && (iterator.DocID() == doc || iterator.Advance(doc) == doc);
        }

        public override void Prefetch(int doc)
        {
            if (doc >= prefetchIterator.DocID() && (prefetchIterator.DocID() == doc || prefetchIterator.Advance(doc) == doc))
            {
                prefetchValues.Prefetch(prefetchIterator.Index(), 1);
            }
        }
    }

    private sealed class AnonymousDoubleValues1(AbstractFullPrecisionVectorSimilarityValuesSource pclass, KnnVectorValues vectorValues, KnnVectorValues.DocIndexIterator iterator, KnnVectorValues.DocIndexIterator prefetchIterator, KnnVectorValues prefetchValues) : DoubleValues
    {
        public override double DoubleValue()
        {
            return pclass.CompareToQuery(vectorValues, iterator.Index());
        }

        public override bool AdvanceExact(int doc)
        {
            return doc >= iterator.DocID() && (iterator.DocID() == doc || iterator.Advance(doc) == doc);
        }

        public override void Prefetch(int doc)
        {
            if (doc >= prefetchIterator.DocID() && (prefetchIterator.DocID() == doc || prefetchIterator.Advance(doc) == doc))
            {
                prefetchValues.Prefetch(prefetchIterator.Index(), 1);
            }
        }
    }

    /// <summary>
    /// Returns the full precision vector values for the field, or <c>null</c> if the field is absent.
    /// </summary>
    protected abstract KnnVectorValues GetVectorValues(LeafReaderContext ctx);

    /// <summary>
    /// Raises the appropriate error when the field has no vector values of the expected type.
    /// </summary>
    protected abstract void CheckField(LeafReaderContext ctx);

    /// <summary>
    /// Returns the dimension of the query vector.
    /// </summary>
    protected abstract int QueryDimension();

    /// <summary>
    /// Returns a <see cref="IVectorScorer"/> that scores the query vector against the full precision vectors,
    /// or <c>null</c> if no scorer is available.
    /// </summary>
    protected abstract IVectorScorer FullPrecisionRescorer(KnnVectorValues vectorValues);

    /// <summary>
    /// Compares the query vector against the field vector at the given ordinal.
    /// </summary>
    protected abstract double CompareToQuery(KnnVectorValues vectorValues, int ord);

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
