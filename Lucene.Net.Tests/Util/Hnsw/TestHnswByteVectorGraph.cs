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
public class TestHnswByteVectorGraph : HnswGraphTestCase<byte[]>
{
    public virtual void Setup()
    {
        similarityFunction = RandomizedTest.RandomFrom(VectorSimilarityFunction.Values());
    }

    internal override VectorEncoding GetVectorEncoding()
    {
        return VectorEncoding.BYTE;
    }

    internal override Query KnnQuery(string field, byte[] vector, int k)
    {
        return new KnnByteVectorQuery(field, vector, k);
    }

    internal override byte[] RandomVector(int dim)
    {
        return RandomVector8(Random(), dim);
    }

    internal override MockByteVectorValues VectorValues(int size, int dimension)
    {
        return MockByteVectorValues.FromValues(CreateRandomByteVectors(size, dimension, Random()));
    }

    internal static bool FitsInByte(float v)
    {
        return v <= 127 && v >= -128 && v % 1 == 0;
    }

    internal override MockByteVectorValues VectorValues(float[][] values)
    {
        byte[][] bValues = new byte[values.Length][];
        // The case when all floats fit within a byte already.
        bool scaleSimple = FitsInByte(values[0][0]);
        for (int i = 0; i < values.Length; i++)
        {
            bValues[i] = new byte[values[i].Length];
            for (int j = 0; j < values[i].Length; j++)
            {
                float v;
                if (scaleSimple)
                {
                    if (!(FitsInByte(values[i][j])))
                        Debug.Fail("FitsInByte(values[i][j])");
                    v = values[i][j];
                }
                else
                {
                    v = values[i][j] * 127;
                }

                bValues[i][j] = (byte)(v);
            }
        }

        return MockByteVectorValues.FromValues(bValues);
    }

    internal override MockByteVectorValues VectorValues(int size, int dimension, KnnVectorValues pregeneratedVectorValues, int pregeneratedOffset)
    {
        MockByteVectorValues pvv = (MockByteVectorValues)(pregeneratedVectorValues);
        byte[][] vectors = new byte[size][];
        byte[][] randomVectors = CreateRandomByteVectors(size - pvv.values.length, dimension, Random());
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

        return MockByteVectorValues.FromValues(vectors);
    }

    internal override MockByteVectorValues VectorValues(LeafReader reader, string fieldName)
    {
        ByteVectorValues vectorValues = reader.GetByteVectorValues(fieldName);
        byte[][] vectors = new byte[reader.MaxDoc()][];
        for (int i = 0; i < vectorValues.Count(); i++)
        {
            vectors[vectorValues.OrdToDoc(i)] = ArrayUtil.CopyOfSubArray(vectorValues.VectorValue(i), 0, vectorValues.Dimension());
        }

        return MockByteVectorValues.FromValues(vectors);
    }

    internal override Org.Apache.Lucene.Document.Field KnnVectorField(string name, byte[] vector, VectorSimilarityFunction similarityFunction)
    {
        return new KnnByteVectorField(name, vector, similarityFunction);
    }

    internal override CircularByteVectorValues CircularVectorValues(int nDoc)
    {
        return new CircularByteVectorValues(nDoc);
    }

    internal override byte[] GetTargetVector()
    {
        return new byte[]
        {
            1,
            0
        };
    }
}
