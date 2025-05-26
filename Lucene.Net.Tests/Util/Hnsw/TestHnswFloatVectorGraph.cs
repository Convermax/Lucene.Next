using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Util.Hnsw;
public class TestHnswFloatVectorGraph : HnswGraphTestCase<float[]>
{
    public virtual void Setup()
    {
        similarityFunction = RandomizedTest.RandomFrom(VectorSimilarityFunction.Values());
    }

    internal override VectorEncoding GetVectorEncoding()
    {
        return VectorEncoding.FLOAT32;
    }

    internal override Query KnnQuery(string field, float[] vector, int k)
    {
        return new KnnFloatVectorQuery(field, vector, k);
    }

    internal override float[] RandomVector(int dim)
    {
        return RandomVector(Random(), dim);
    }

    internal override MockVectorValues VectorValues(int size, int dimension)
    {
        return MockVectorValues.FromValues(CreateRandomFloatVectors(size, dimension, Random()));
    }

    internal override MockVectorValues VectorValues(float[][] values)
    {
        return MockVectorValues.FromValues(values);
    }

    internal override MockVectorValues VectorValues(LeafReader reader, string fieldName)
    {
        FloatVectorValues vectorValues = reader.GetFloatVectorValues(fieldName);
        float[][] vectors = new float[reader.MaxDoc()][];
        for (int i = 0; i < vectorValues.Count(); i++)
        {
            vectors[vectorValues.OrdToDoc(i)] = ArrayUtil.CopyOfSubArray(vectorValues.VectorValue(i), 0, vectorValues.Dimension());
        }

        return MockVectorValues.FromValues(vectors);
    }

    internal override MockVectorValues VectorValues(int size, int dimension, KnnVectorValues pregeneratedVectorValues, int pregeneratedOffset)
    {
        MockVectorValues pvv = (MockVectorValues)(pregeneratedVectorValues);
        float[][] vectors = new float[size][];
        float[][] randomVectors = CreateRandomFloatVectors(size - pvv.values.length, dimension, Random());
        for (int i = 0; i < pregeneratedOffset; i++)
        {
            vectors[i] = randomVectors[i];
        }

        for (int currentOrd = 0; currentOrd < pvv.Count(); currentOrd++)
        {
            vectors[pregeneratedOffset + currentOrd] = pvv.values[currentOrd];
        }

        for (int i = pregeneratedOffset + pvv.values.length; i < vectors.Length; i++)
        {
            vectors[i] = randomVectors[i - pvv.values.length];
        }

        return MockVectorValues.FromValues(vectors);
    }

    internal override Org.Apache.Lucene.Document.Field KnnVectorField(string name, float[] vector, VectorSimilarityFunction similarityFunction)
    {
        return new KnnFloatVectorField(name, vector, similarityFunction);
    }

    internal override CircularFloatVectorValues CircularVectorValues(int nDoc)
    {
        return new CircularFloatVectorValues(nDoc);
    }

    internal override float[] GetTargetVector()
    {
        return new float[]
        {
            1F,
            0F
        };
    }

    public virtual void TestSearchWithSkewedAcceptOrds()
    {
        int nDoc = 1000;
        similarityFunction = VectorSimilarityFunction.EUCLIDEAN;
        FloatVectorValues vectors = CircularVectorValues(nDoc);
        RandomVectorScorerSupplier scorerSupplier = BuildScorerSupplier(vectors);
        HnswGraphBuilder builder = HnswGraphBuilder.Create(scorerSupplier, 16, 100, Random().NextInt());
        OnHeapHnswGraph hnsw = builder.Build(vectors.Count);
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
            AssertTrue("the results include a deleted document: " + node, acceptOrds[node.doc]);
            sum += node.doc;
        }

        // We still expect to get reasonable recall. The lowest non-skipped docIds
        // are closest to the query vector: sum(500,509) = 5045
        AssertTrue("sum(result docs)=" + sum, sum < 5100);
    }
}
