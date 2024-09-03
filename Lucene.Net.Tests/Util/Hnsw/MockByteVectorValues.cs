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
internal class MockByteVectorValues : AbstractMockVectorValues<byte[]>, RandomAccessVectorValues.Bytes
{
    private readonly byte[] scratch;
    internal static MockByteVectorValues FromValues(byte[][] values)
    {
        byte[] firstNonNull = null;
        int j = 0;
        while (firstNonNull == null && j < values.Length)
        {
            firstNonNull = values[j++];
        }

        int dimension = firstNonNull.Length;
        int maxDoc = values.Length;
        byte[][] denseValues = new byte[maxDoc][];
        int count = 0;
        for (int i = 0; i < maxDoc; i++)
        {
            if (values[i] != null)
            {
                denseValues[count++] = values[i];
            }
        }

        return new MockByteVectorValues(values, dimension, denseValues, count);
    }

    internal MockByteVectorValues(byte[][] values, int dimension, byte[][] denseValues, int numVectors) : base(values, dimension, denseValues, numVectors)
    {
        scratch = new byte[dimension];
    }

    public override MockByteVectorValues Copy()
    {
        return new MockByteVectorValues(ArrayUtil.CopyArray(values), dimension, ArrayUtil.CopyArray(denseValues), numVectors);
    }

    public override byte[] VectorValue(int ord)
    {
        return values[ord];
    }

    public override byte[] VectorValue()
    {
        if (LuceneTestCase.Random().NextBoolean())
        {
            return values[pos];
        }
        else
        {
            // single computation.
            Array.Copy(values[pos], 0, scratch, 0, dimension);
            return scratch;
        }
    }

    public override int GetVectorByteLength()
    {
        throw new NotImplementedException();
    }

    Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues.Bytes Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues.Bytes.Copy()
    {
        return Copy();
    }

    Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues.Copy()
    {
        return Copy();
    }
}