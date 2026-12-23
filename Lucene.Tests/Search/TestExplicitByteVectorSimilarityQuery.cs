using Lucene.Index;
using static Lucene.Tests.Index.AssertingLeafReader;
using Lucene.Tests.Util;
using Lucene.Document;
using Lucene.Util;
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
[Obsolete]
public class TestExplicitByteVectorSimilarityQuery : BaseExplicitVectorSimilarityQueryTestCase<byte[], KnnByteVectorField, ByteVectorSimilarityQuery>
{
    public override void SetUp()
    {
        base.SetUp();
        vectorField = GetType().GetSimpleName() + ":VectorField";
        idField = GetType().GetSimpleName() + ":IdField";
        function = VectorSimilarityFunction.EUCLIDEAN;
        numDocs = AtLeast(100);
        dim = AtLeast(5);
    }

    internal override byte[] GetRandomVector(int dim)
    {
        return TestVectorUtil.RandomVectorBytes(dim);
    }

    internal override float Compare(byte[] vector1, byte[] vector2)
    {
        return function.Compare(vector1, vector2);
    }

    internal override bool CheckEquals(byte[] vector1, byte[] vector2)
    {
        return DummyArrays.Equals(vector1, vector2);
    }

    internal override KnnByteVectorField GetVectorField(string name, byte[] vector, VectorSimilarityFunction function)
    {
        return new KnnByteVectorField(name, vector, function);
    }

    internal override ByteVectorSimilarityQuery GetVectorQuery(string field, byte[] vector, float traversalSimilarity, float resultSimilarity, Query filter)
    {
        return new ByteVectorSimilarityQuery.Explicit(field, vector, traversalSimilarity, resultSimilarity, filter);
    }

    internal override ByteVectorSimilarityQuery GetThrowingVectorQuery(string field, byte[] vector, float traversalSimilarity, float resultSimilarity, Query filter)
    {
        return new AnonymousByteVectorSimilarityQuery(field, vector, traversalSimilarity, resultSimilarity, filter);
    }

    private sealed class AnonymousByteVectorSimilarityQuery(string field, byte[] vector, float traversalSimilarity, float resultSimilarity, Query filter) : ByteVectorSimilarityQuery.Explicit(field, vector, traversalSimilarity, resultSimilarity, filter)
    {
        internal override VectorScorer CreateVectorScorer(LeafReaderContext context)
        {
            throw new NotSupportedException();
        }
    }
}
