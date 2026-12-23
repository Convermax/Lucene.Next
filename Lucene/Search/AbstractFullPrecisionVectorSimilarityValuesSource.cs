using Lucene.Index;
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

namespace Lucene.Search;
/// <summary>
/// Base class for {@link DoubleValuesSource} implementations that compute vector similarity between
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

        if (vectorSimilarityFunction == null)
        {
            VectorScorer scorer = FullPrecisionRescorer(vectorValues);
            if (scorer == null)
            {
                return DoubleValues.EMPTY;
            }

            DocIdSetIterator iterator1 = scorer.GetEnumerator();
            return new AnonymousDoubleValues(scorer, iterator1);
        }

        KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
        return new AnonymousDoubleValues1(this, vectorValues, iterator);
    }

    private sealed class AnonymousDoubleValues(VectorScorer scorer, DocIdSetIterator iterator) : DoubleValues
    {
        public override double DoubleValue()
        {
            return scorer.Score();
        }

        public override bool AdvanceExact(int doc)
        {
            return doc >= iterator.DocID() && (iterator.DocID() == doc || iterator.Advance(doc) == doc);
        }
    }

    private sealed class AnonymousDoubleValues1(AbstractFullPrecisionVectorSimilarityValuesSource pclass, KnnVectorValues vectorValues, KnnVectorValues.DocIndexIterator iterator) : DoubleValues
    {
        public override double DoubleValue()
        {
            return pclass.CompareToQuery(vectorValues, iterator.Index());
        }

        public override bool AdvanceExact(int doc)
        {
            return doc >= iterator.DocID() && (iterator.DocID() == doc || iterator.Advance(doc) == doc);
        }
    }

    /// <summary>
    /// Returns the full precision vector values for the field, or {@code null} if the field is absent.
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
    /// Returns a {@link VectorScorer} that scores the query vector against the full precision vectors,
    /// or {@code null} if no scorer is available.
    /// </summary>
    protected abstract VectorScorer FullPrecisionRescorer(KnnVectorValues vectorValues);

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
