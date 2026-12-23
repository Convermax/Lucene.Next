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
internal class ByteVectorSimilarityValuesSource : VectorSimilarityValuesSource
{
    private readonly byte[] queryVector;
    public ByteVectorSimilarityValuesSource(byte[] vector, string fieldName) : base(fieldName)
    {
        this.queryVector = vector;
    }

    protected override VectorScorer GetScorer(LeafReaderContext ctx)
    {
        ByteVectorValues vectorValues = ctx.Reader().GetByteVectorValues(fieldName);
        if (vectorValues == null)
        {
            ByteVectorValues.CheckField(ctx.Reader(), fieldName);
            return null;
        }

        return vectorValues.Scorer(queryVector);
    }

    public override int GetHashCode()
    {
        return Objects.Hash(fieldName?.GetHashCode() ?? 0, DummyArrays.GetHashCode(queryVector));
    }

    public override bool Equals(object obj)
    {
        if (this == obj)
            return true;
        if (obj == null || GetType() != obj.GetType())
            return false;
        ByteVectorSimilarityValuesSource other = (ByteVectorSimilarityValuesSource)(obj);
        return Objects.Equals(fieldName, other.fieldName) && DummyArrays.Equals(queryVector, other.queryVector);
    }

    public override string ToString()
    {
        return "ByteVectorSimilarityValuesSource(fieldName=" + fieldName + " queryVector=" + DummyArrays.ToString(queryVector) + ")";
    }
}