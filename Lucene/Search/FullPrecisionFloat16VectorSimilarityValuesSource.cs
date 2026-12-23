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
/// A {@link DoubleValuesSource} that computes vector similarity between a query vector and the raw
/// half-precision (FLOAT16) vectors indexed in the provided {@link
/// org.apache.lucene.document.KnnFloat16VectorField} in documents.
/// </summary>
public class FullPrecisionFloat16VectorSimilarityValuesSource : AbstractFullPrecisionVectorSimilarityValuesSource
{
    private readonly short[] queryVector;

    /// <summary>
    /// Creates a {@link DoubleValuesSource} that returns the vector similarity score between the
    /// provided query vector and the field for documents.
    /// </summary>
    /// <param name = "vector">the query vector</param>
    /// <param name = "fieldName">the field name of the {@link org.apache.lucene.document.KnnFloat16VectorField}</param>
    /// <param name = "vectorSimilarityFunction">the vector similarity function to use</param>
    public FullPrecisionFloat16VectorSimilarityValuesSource(short[] vector, string fieldName, VectorSimilarityFunction? vectorSimilarityFunction) : base(fieldName, vectorSimilarityFunction)
    {
        this.queryVector = vector;
    }

    /// <summary>
    /// Creates a {@link DoubleValuesSource} that returns the vector similarity score between the
    /// provided query vector and the field for documents, using the similarity function configured for
    /// the field.
    /// </summary>
    /// <param name = "vector">the query vector</param>
    /// <param name = "fieldName">the field name of the {@link org.apache.lucene.document.KnnFloat16VectorField}</param>
    public FullPrecisionFloat16VectorSimilarityValuesSource(short[] vector, string fieldName) : this(vector, fieldName, null)
    {
    }

    protected override KnnVectorValues GetVectorValues(LeafReaderContext ctx)
    {
        return ctx.Reader().GetFloat16VectorValues(fieldName);
    }

    protected override void CheckField(LeafReaderContext ctx)
    {
        Float16VectorValues.CheckField(ctx.Reader(), fieldName);
    }

    protected override int QueryDimension()
    {
        return queryVector.Length;
    }

    protected override VectorScorer FullPrecisionRescorer(KnnVectorValues vectorValues)
    {
        return ((Float16VectorValues)vectorValues).Rescorer(queryVector);
    }

    protected override double CompareToQuery(KnnVectorValues vectorValues, int ord)
    {
        return vectorSimilarityFunction.Value.Compare(queryVector, ((Float16VectorValues)vectorValues).VectorValue(ord));
    }

    public override int GetHashCode()
    {
        return Objects.Hash(fieldName, DummyArrays.GetHashCode(queryVector), vectorSimilarityFunction);
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null || GetType() != obj.GetType())
            return false;
        FullPrecisionFloat16VectorSimilarityValuesSource other = (FullPrecisionFloat16VectorSimilarityValuesSource)obj;
        return Objects.Equals(fieldName, other.fieldName) && Objects.Equals(vectorSimilarityFunction, other.vectorSimilarityFunction) && DummyArrays.Equals(queryVector, other.queryVector);
    }

    public override string ToString()
    {
        return "FullPrecisionFloat16VectorSimilarityValuesSource(fieldName=" + fieldName + " vectorSimilarityFunction=" + (vectorSimilarityFunction?.ToString() ?? "null") + " queryVector=" + DummyArrays.ToString(queryVector) + ")";
    }
}
