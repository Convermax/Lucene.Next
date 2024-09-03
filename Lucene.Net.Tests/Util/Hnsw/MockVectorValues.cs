using Org.Apache.Lucene.Tests.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util.Hnsw;
internal class MockVectorValues : AbstractMockVectorValues<float[]>, RandomAccessVectorValues.Floats
{
    private readonly float[] scratch;
    internal static MockVectorValues FromValues(float[][] values)
    {
        float[] firstNonNull = null;
        int j = 0;
        while (firstNonNull == null && j < values.Length)
        {
            firstNonNull = values[j++];
        }

        int dimension = firstNonNull.Length;
        int maxDoc = values.Length;
        float[][] denseValues = new float[maxDoc][];
        int count = 0;
        for (int i = 0; i < maxDoc; i++)
        {
            if (values[i] != null)
            {
                denseValues[count++] = values[i];
            }
        }

        return new MockVectorValues(values, dimension, denseValues, count);
    }

    internal MockVectorValues(float[][] values, int dimension, float[][] denseValues, int numVectors) : base(values, dimension, denseValues, numVectors)
    {
        this.scratch = new float[dimension];
    }

    public override MockVectorValues Copy()
    {
        return new MockVectorValues(ArrayUtil.CopyArray(values), dimension, ArrayUtil.CopyArray(denseValues), numVectors);
    }

    public override float[] VectorValue()
    {
        if (LuceneTestCase.Random().NextBoolean())
        {
            return values[pos];
        }
        else
        {
            // twice in a single computation.
            Array.Copy(values[pos], 0, scratch, 0, dimension);
            return scratch;
        }
    }

    public override float[] VectorValue(int targetOrd)
    {
        return denseValues[targetOrd];
    }

    public override int GetVectorByteLength()
    {
        throw new NotImplementedException();
    }

    Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues.Floats Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues.Floats.Copy()
    {
        return Copy();
    }

    Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues.Copy()
    {
        return Copy();
    }
}