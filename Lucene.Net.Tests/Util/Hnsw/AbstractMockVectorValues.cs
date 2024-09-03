using static Org.Apache.Lucene.Search.DocIdSetIterator;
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
internal abstract class AbstractMockVectorValues<T> : RandomAccessVectorValues
{
    protected readonly int dimension;
    protected readonly T[] denseValues;
    protected readonly T[] values;
    protected readonly int numVectors;
    protected readonly BytesRef binaryValue;
    protected int pos = -1;
    internal AbstractMockVectorValues(T[] values, int dimension, T[] denseValues, int numVectors)
    {
        this.dimension = dimension;
        this.values = values;
        this.denseValues = denseValues;
        // used by tests that build a graph from bytes rather than floats
        binaryValue = new BytesRef(dimension);
        binaryValue.length = dimension;
        this.numVectors = numVectors;
    }

    public virtual int Size()
    {
        return numVectors;
    }

    public virtual int Dimension()
    {
        return dimension;
    }

    public virtual T VectorValue(int targetOrd)
    {
        return denseValues[targetOrd];
    }

    public abstract AbstractMockVectorValues<T> Copy();
    public abstract T VectorValue();
    private bool Seek(int target)
    {
        if (target >= 0 && target < values.Length && values[target] != null)
        {
            pos = target;
            return true;
        }
        else
        {
            return false;
        }
    }

    public virtual int DocID()
    {
        return pos;
    }

    public virtual int NextDoc()
    {
        return Advance(pos + 1);
    }

    public virtual int Advance(int target)
    {
        while (++pos < values.Length)
        {
            if (Seek(pos))
            {
                return pos;
            }
        }

        return NO_MORE_DOCS;
    }

    public abstract int GetVectorByteLength();
    Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues Org.Apache.Lucene.Util.Hnsw.RandomAccessVectorValues.Copy()
    {
        return Copy();
    }
}