using Org.Apache.Lucene.Index;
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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util.Hnsw;
internal class MockByteVectorValues : ByteVectorValues
{
    private readonly int dimension;
    private readonly byte[][] denseValues;
    protected readonly byte[][] values;
    private readonly int numVectors;
    private readonly BytesRef binaryValue;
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

    internal MockByteVectorValues(byte[][] values, int dimension, byte[][] denseValues, int numVectors)
    {
        this.dimension = dimension;
        this.values = values;
        this.denseValues = denseValues;
        this.numVectors = numVectors;
        // used by tests that build a graph from bytes rather than floats
        binaryValue = new BytesRef(dimension);
        binaryValue.length = dimension;
        scratch = new byte[dimension];
    }

    public override int Size()
    {
        return values.Length;
    }

    public override int Dimension()
    {
        return dimension;
    }

    public override MockByteVectorValues Copy()
    {
        return new MockByteVectorValues(ArrayUtil.CopyArray(values), dimension, ArrayUtil.CopyArray(denseValues), numVectors);
    }

    public override byte[] VectorValue(int ord)
    {
        if (LuceneTestCase.Random().NextBoolean())
        {
            return values[ord];
        }
        else
        {
            // Sometimes use the same scratch array repeatedly, mimicing what the codec will do.
            // This should help us catch cases of aliasing where the same ByteVectorValues source is used
            // twice in a
            // single computation.
            Array.Copy(values[ord], 0, scratch, 0, dimension);
            return scratch;
        }
    }

    public override DocIndexIterator GetEnumerator()
    {
        return CreateDenseIterator();
    }
}