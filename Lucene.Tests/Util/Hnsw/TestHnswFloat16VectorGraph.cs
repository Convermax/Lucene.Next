using static Lucene.Index.VectorSimilarityFunction;
using Lucene.Codecs.Lucene95;
using Lucene.Codecs.Lucene99;
using Lucene.Index;
using Lucene.Internal.Vectorization;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Hnsw;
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
using static System.MatcherAssert;
using static System.MatcherAssert.Matchers;
using Lucene.Tests.Store;
using Lucene.Document;
using Lucene.Search;

namespace Lucene.Util.Hnsw;
/// <summary>
/// Tests HNSW KNN graphs
/// </summary>
public class TestHnswFloat16VectorGraph : HnswGraphTestCase<short[]>
{
    [Before]
    public virtual void Setup()
    {
        similarityFunction = RandomizedTest.RandomFrom(Enum.GetValues<VectorSimilarityFunction>());
    }

    internal override VectorEncoding GetVectorEncoding()
    {
        return VectorEncoding.FLOAT16;
    }

    internal override Query KnnQuery(string field, short[] vector, int k)
    {
        return new KnnFloat16VectorQuery(field, vector, k);
    }

    internal override short[] RandomVector(int dim)
    {
        return RandomFloat16Vector(Random(), dim);
    }

    internal override MockFloat16VectorValues VectorValues(int size, int dimension)
    {
        return MockFloat16VectorValues.FromValues(CreateRandomFloat16Vectors(size, dimension, Random()));
    }

    internal override MockFloat16VectorValues VectorValues(float[][] values)
    {
        short[][] float16Values = new short[values.Length][];
        for (int i = 0; i < values.Length; i++)
        {
            float16Values[i] = new short[values[i].Length];
            for (int j = 0; j < values[i].Length; j++)
            {
                float16Values[i][j] = FloatUtils.FloatToFloat16(values[i][j]);
            }
        }

        return MockFloat16VectorValues.FromValues(float16Values);
    }

    internal override MockFloat16VectorValues VectorValues(LeafReader reader, string fieldName)
    {
        Float16VectorValues vectorValues = reader.GetFloat16VectorValues(fieldName);
        short[][] vectors = new short[reader.MaxDoc()][];
        for (int i = 0; i < vectorValues.Size(); i++)
        {
            vectors[vectorValues.OrdToDoc(i)] = ArrayUtil.CopyOfSubArray(vectorValues.VectorValue(i), 0, vectorValues.Dimension());
        }

        return MockFloat16VectorValues.FromValues(vectors);
    }

    internal override MockFloat16VectorValues VectorValues(int size, int dimension, KnnVectorValues pregeneratedVectorValues, int pregeneratedOffset)
    {
        MockFloat16VectorValues pvv = (MockFloat16VectorValues)pregeneratedVectorValues;
        short[][] vectors = new short[size][];
        short[][] randomVectors = CreateRandomFloat16Vectors(size - pvv.values.Length, dimension, Random());

        for (int i = 0; i < pregeneratedOffset; i++)
        {
            vectors[i] = randomVectors[i];
        }

        for (int currentOrd = 0; currentOrd < pvv.Size(); currentOrd++)
        {
            vectors[pregeneratedOffset + currentOrd] = pvv.values[currentOrd];
        }

        for (int i = pregeneratedOffset + pvv.values.Length; i < vectors.Length; i++)
        {
            vectors[i] = randomVectors[i - pvv.values.Length];
        }

        return MockFloat16VectorValues.FromValues(vectors);
    }

    internal override Lucene.Document.Field KnnVectorField(string name, short[] vector, VectorSimilarityFunction similarityFunction)
    {
        return new KnnFloat16VectorField(name, vector, similarityFunction);
    }

    internal override CircularFloat16VectorValues CircularVectorValues(int nDoc)
    {
        return new CircularFloat16VectorValues(nDoc);
    }

    internal override short[] GetTargetVector()
    {
        return new short[] { FloatUtils.FloatToFloat16(1F), FloatUtils.FloatToFloat16(0F) };
    }

    public virtual void TestSearchWithSkewedAcceptOrds()
    {
        int nDoc = 1000;
        similarityFunction = VectorSimilarityFunction.EUCLIDEAN;
        Float16VectorValues vectors = CircularVectorValues(nDoc);
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(vectors);
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, 16, 100, Random().NextInt());
        OnHeapHnswGraph hnsw = builder.Build(vectors.Size());

        // Skip over half of the documents that are closest to the query vector
        FixedBitSet acceptOrds = new FixedBitSet(nDoc);
        for (int i = 500; i < nDoc; i++)
        {
            acceptOrds.Set(i);
        }

        KnnCollector nn = HnswGraphSearcher.Search(BuildScorer(vectors, GetTargetVector()), 10, hnsw, acceptOrds, int.MaxValue);

        TopDocs nodes = nn.TopDocs();
        AssertEquals("Number of found results is not equal to [10].", 10, nodes.scoreDocs.Length);
        int sum = 0;
        foreach (ScoreDoc node in nodes.scoreDocs)
        {
            AssertTrue("the results include a deleted document: " + node, acceptOrds.Get(node.doc));
            sum += node.doc;
        }
        // We still expect to get reasonable recall. The lowest non-skipped docIds
        // are closest to the query vector: sum(500,509) = 5045
        AssertTrue("sum(result docs)=" + sum, sum < 5100);
    }
}
