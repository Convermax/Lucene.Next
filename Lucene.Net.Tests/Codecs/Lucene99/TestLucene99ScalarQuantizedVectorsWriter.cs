using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Quantization;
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

namespace Org.Apache.Lucene.Codecs.Lucene99;
public class TestLucene99ScalarQuantizedVectorsWriter : LuceneTestCase
{
    public virtual void TestBuildScalarQuantizerCosine()
    {
        AssertScalarQuantizer(new float[] { 0.3234983F, 0.6236096F }, 0.9F, (byte)(7), VectorSimilarityFunction.COSINE);
        AssertScalarQuantizer(new float[] { 0.28759837F, 0.62449116F }, 0F, (byte)(7), VectorSimilarityFunction.COSINE);
        AssertScalarQuantizer(new float[] { 0.3234983F, 0.6236096F }, 0.9F, (byte)(4), VectorSimilarityFunction.COSINE);
        AssertScalarQuantizer(new float[] { 0.37247902F, 0.58848244F }, 0F, (byte)(4), VectorSimilarityFunction.COSINE);
    }

    public virtual void TestBuildScalarQuantizerDotProduct()
    {
        AssertScalarQuantizer(new float[] { 0.3234983F, 0.6236096F }, 0.9F, (byte)(7), VectorSimilarityFunction.DOT_PRODUCT);
        AssertScalarQuantizer(new float[] { 0.28759837F, 0.62449116F }, 0F, (byte)(7), VectorSimilarityFunction.DOT_PRODUCT);
        AssertScalarQuantizer(new float[] { 0.3234983F, 0.6236096F }, 0.9F, (byte)(4), VectorSimilarityFunction.DOT_PRODUCT);
        AssertScalarQuantizer(new float[] { 0.37247902F, 0.58848244F }, 0F, (byte)(4), VectorSimilarityFunction.DOT_PRODUCT);
    }

    public virtual void TestBuildScalarQuantizerMIP()
    {
        AssertScalarQuantizer(new float[] { 2.0F, 20.0F }, 0.9F, (byte)(7), VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT);
        AssertScalarQuantizer(new float[] { 2.4375F, 19.0625F }, 0F, (byte)(7), VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT);
        AssertScalarQuantizer(new float[] { 2.0F, 20.0F }, 0.9F, (byte)(4), VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT);
        AssertScalarQuantizer(new float[] { 2.6875F, 19.0625F }, 0F, (byte)(4), VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT);
    }

    public virtual void TestBuildScalarQuantizerEuclidean()
    {
        AssertScalarQuantizer(new float[] { 2.0F, 20.0F }, 0.9F, (byte)(7), VectorSimilarityFunction.EUCLIDEAN);
        AssertScalarQuantizer(new float[] { 2.125F, 19.375F }, 0F, (byte)(7), VectorSimilarityFunction.EUCLIDEAN);
        AssertScalarQuantizer(new float[] { 2.0F, 20.0F }, 0.9F, (byte)(4), VectorSimilarityFunction.EUCLIDEAN);
        AssertScalarQuantizer(new float[] { 2.1875F, 19.0625F }, 0F, (byte)(4), VectorSimilarityFunction.EUCLIDEAN);
    }

    private void AssertScalarQuantizer(float[] expectedQuantiles, float confidenceInterval, byte bits, VectorSimilarityFunction vectorSimilarityFunction)
    {
        IList<float[]> vectors = new List(30);
        for (int i = 0; i < 30; i++)
        {
            float[] vector = new float[]
            {
                i,
                i + 1,
                i + 2,
                i + 3
            };
            vectors.Add(vector);
            if (vectorSimilarityFunction == VectorSimilarityFunction.DOT_PRODUCT)
            {
                VectorUtil.L2normalize(vector);
            }
        }

        FloatVectorValues vectorValues = new Lucene99ScalarQuantizedVectorsWriter.FloatVectorWrapper(vectors);
        ScalarQuantizer scalarQuantizer = Lucene99ScalarQuantizedVectorsWriter.BuildScalarQuantizer(vectorValues, 30, vectorSimilarityFunction, confidenceInterval, bits);
        AssertEquals(expectedQuantiles[0], scalarQuantizer.GetLowerQuantile(), 0.0001F);
        AssertEquals(expectedQuantiles[1], scalarQuantizer.GetUpperQuantile(), 0.0001F);
    }
}