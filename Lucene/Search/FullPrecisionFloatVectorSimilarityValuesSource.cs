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
public class FullPrecisionFloatVectorSimilarityValuesSource : DoubleValuesSource
{
    private readonly float[] queryVector;
    private readonly string fieldName;
    private VectorSimilarityFunction? vectorSimilarityFunction;
    /// <summary>
    /// Creates a {@link DoubleValuesSource} that returns vector similarity score between provided
    /// query vector and field for documents.
    /// </summary>
    /// <param name = "vector">the query vector</param>
    /// <param name = "fieldName">the field name of the {@link Lucene.document.KnnFloatVectorField}</param>
    /// <param name = "vectorSimilarityFunction">the vector similarity function to use</param>
    public FullPrecisionFloatVectorSimilarityValuesSource(float[] vector, string fieldName, VectorSimilarityFunction? vectorSimilarityFunction)
    {
        this.queryVector = vector;
        this.fieldName = fieldName;
        this.vectorSimilarityFunction = vectorSimilarityFunction;
    }

    /// <summary>
    /// Creates a {@link DoubleValuesSource} that returns vector similarity score between provided
    /// query vector and field for documents. Uses the configured vector similarity function for the
    /// field.
    /// </summary>
    /// <param name = "vector">the query vector</param>
    /// <param name = "fieldName">the field name of the {@link Lucene.document.KnnFloatVectorField}</param>
    public FullPrecisionFloatVectorSimilarityValuesSource(float[] vector, string fieldName) : this(vector, fieldName, null)
    {
    }

    /// <summary>
    /// Sugar to fetch full precision similarity score values
    /// </summary>
    public virtual DoubleValues GetSimilarityScores(LeafReaderContext ctx)
    {
        return GetValues(ctx, null);
    }

    public override DoubleValues GetValues(LeafReaderContext ctx, DoubleValues scores)
    {
        FloatVectorValues vectorValues = ctx.Reader().GetFloatVectorValues(fieldName);
        if (vectorValues == null)
        {
            FloatVectorValues.CheckField(ctx.Reader(), fieldName);
            return DoubleValues.EMPTY;
        }

        FieldInfo fi = ctx.Reader().GetFieldInfos().FieldInfo(fieldName);
        if (fi.GetVectorDimension() != queryVector.Length)
        {
            throw new ArgumentException("Query vector dimension does not match field dimension: " + queryVector.Length + " != " + fi.GetVectorDimension());
        }

        if (vectorSimilarityFunction == null)
        {
            VectorScorer scorer = vectorValues.Rescorer(queryVector);
            if (scorer == null)
            {
                return DoubleValues.EMPTY;
            }

            DocIdSetIterator vectiterator = scorer.GetEnumerator();
            return new AnonymousDoubleValues(scorer, vectiterator);
        }

        KnnVectorValues.DocIndexIterator iterator = vectorValues.GetEnumerator();
        return new AnonymousDoubleValues1(this, vectorValues, iterator);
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

        private readonly VectorScorer scorer;
        private readonly DocIdSetIterator iterator;
        public AnonymousDoubleValues(VectorScorer scorer, DocIdSetIterator iterator)
        {
            this.scorer = scorer;
            this.iterator = iterator;
        }
    }

    private sealed class AnonymousDoubleValues1 : DoubleValues
    {
        public override double DoubleValue()
        {
            return this.pclass.vectorSimilarityFunction.Value.Compare(this.pclass.queryVector, vectorValues.VectorValue(iterator.Index()));
        }

        public override bool AdvanceExact(int doc)
        {
            return doc >= iterator.DocID() && (iterator.DocID() == doc || iterator.Advance(doc) == doc);
        }

        private readonly FullPrecisionFloatVectorSimilarityValuesSource pclass;
        private readonly FloatVectorValues vectorValues;
        private readonly KnnVectorValues.DocIndexIterator iterator;
        public AnonymousDoubleValues1(FullPrecisionFloatVectorSimilarityValuesSource pclass, FloatVectorValues vectorValues, KnnVectorValues.DocIndexIterator iterator)
        {
            this.pclass = pclass;
            this.vectorValues = vectorValues;
            this.iterator = iterator;
        }
    }

    public override bool NeedsScores()
    {
        return false;
    }

    public override DoubleValuesSource Rewrite(IndexSearcher reader)
    {
        return this;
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
        FullPrecisionFloatVectorSimilarityValuesSource other = (FullPrecisionFloatVectorSimilarityValuesSource)(obj);
        return Objects.Equals(fieldName, other.fieldName) && Objects.Equals(vectorSimilarityFunction, other.vectorSimilarityFunction) && DummyArrays.Equals(queryVector, other.queryVector);
    }

    public override string ToString()
    {
        return "FullPrecisionFloatVectorSimilarityValuesSource(fieldName=" + fieldName + " vectorSimilarityFunction=" + vectorSimilarityFunction.Value.Name() + " queryVector=" + DummyArrays.ToString(queryVector) + ")";
    }

    public override bool IsCacheable(LeafReaderContext ctx)
    {
        return true;
    }
}