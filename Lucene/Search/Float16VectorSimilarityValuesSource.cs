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
/// A {@link DoubleValuesSource} which computes the vector similarity scores between the query vector
/// and the {@link org.apache.lucene.document.KnnFloat16VectorField} for documents.
/// </summary>
internal class Float16VectorSimilarityValuesSource : VectorSimilarityValuesSource
{
    private readonly short[] queryVector;

    public Float16VectorSimilarityValuesSource(short[] vector, string fieldName) : base(fieldName)
    {
        this.queryVector = vector;
    }

    protected override VectorScorer GetScorer(LeafReaderContext ctx)
    {
        Float16VectorValues vectorValues = ctx.Reader().GetFloat16VectorValues(fieldName);
        if (vectorValues == null)
        {
            Float16VectorValues.CheckField(ctx.Reader(), fieldName);
            return null;
        }

        return vectorValues.Scorer(queryVector);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(fieldName, DummyArrays.GetHashCode(queryVector));
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null || GetType() != obj.GetType())
            return false;
        Float16VectorSimilarityValuesSource other = (Float16VectorSimilarityValuesSource)obj;
        return Objects.Equals(fieldName, other.fieldName) && DummyArrays.Equals(queryVector, other.queryVector);
    }

    public override string ToString()
    {
        return "Float16VectorSimilarityValuesSource(fieldName=" + fieldName + " queryVector=" + DummyArrays.ToString(queryVector) + ")";
    }
}
