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
public sealed class DocAndFloatFeatureBuffer
{
    private static readonly float[] EMPTY_FLOATS = new float[0];
    /// <summary>
    /// Doc IDs
    /// </summary>
    public int[] docs = IntsRef.EMPTY_INTS;
    /// <summary>
    /// Float-valued features
    /// </summary>
    public float[] features = EMPTY_FLOATS;
    /// <summary>
    /// Number of valid entries in the doc ID and float-valued feature arrays.
    /// </summary>
    public int size;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public DocAndFloatFeatureBuffer()
    {
    }

    /// <summary>
    /// Grow both arrays to ensure that they can store at least the given number of entries.
    /// </summary>
    public void GrowNoCopy(int minSize)
    {
        if (docs.Length < minSize)
        {
            docs = ArrayUtil.GrowNoCopy(docs, minSize);
            features = new float[docs.Length];
        }
    }

    /// <summary>
    /// Remove entries from this buffer if their bit is unset in the given {@link Bits}.
    /// </summary>
    public void Apply(Bits liveDocs)
    {
        int newSize = 0;
        for (int i = 0; i < size; ++i)
        {
            if (liveDocs[docs[i]])
            {
                docs[newSize] = docs[i];
                features[newSize] = features[i];
                newSize++;
            }
        }

        this.size = newSize;
    }
}