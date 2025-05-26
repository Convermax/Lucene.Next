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
internal class MockVectorValues : FloatVectorValues
{
    private readonly int dimension;
    private readonly float[][] denseValues;
    protected readonly float[][] values;
    private readonly int numVectors;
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

    internal MockVectorValues(float[][] values, int dimension, float[][] denseValues, int numVectors)
    {
        this.dimension = dimension;
        this.values = values;
        this.denseValues = denseValues;
        this.numVectors = numVectors;
        this.scratch = new float[dimension];
    }

    public override int Size()
    {
        return values.Length;
    }

    public override int Dimension()
    {
        return dimension;
    }

    public override MockVectorValues Copy()
    {
        return new MockVectorValues(ArrayUtil.CopyArray(values), dimension, ArrayUtil.CopyArray(denseValues), numVectors);
    }

    public override float[] VectorValue(int ord)
    {
        if (LuceneTestCase.Random().NextBoolean())
        {
            return values[ord];
        }
        else
        {
            // Sometimes use the same scratch array repeatedly, mimicing what the codec will do.
            // This should help us catch cases of aliasing where the same vector values source is used
            // twice in a single computation.
            Array.Copy(values[ord], 0, scratch, 0, dimension);
            return scratch;
        }
    }

    public override DocIndexIterator GetEnumerator()
    {
        return CreateDenseIterator();
    }
}