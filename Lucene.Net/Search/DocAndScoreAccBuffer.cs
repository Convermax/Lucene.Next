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
public sealed class DocAndScoreAccBuffer
{
    private static readonly double[] EMPTY_DOUBLES = new double[0];
    /// <summary>
    /// Doc IDs
    /// </summary>
    public int[] docs = IntsRef.EMPTY_INTS;
    /// <summary>
    /// Scores
    /// </summary>
    public double[] scores = EMPTY_DOUBLES;
    /// <summary>
    /// Number of valid entries in the doc ID and score arrays.
    /// </summary>
    public int size;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public DocAndScoreAccBuffer()
    {
    }

    /// <summary>
    /// Grow both arrays to ensure that they can store at least the given number of entries. Existing
    /// content may be discarded.
    /// </summary>
    public void GrowNoCopy(int minSize)
    {
        if (docs.Length < minSize)
        {
            docs = ArrayUtil.GrowNoCopy(docs, minSize);
            scores = new double[docs.Length];
        }
    }

    /// <summary>
    /// Grow both arrays to ensure that they can store at least the given number of entries. Existing
    /// content is preserved.
    /// </summary>
    public void Grow(int minSize)
    {
        if (docs.Length < minSize)
        {
            docs = ArrayUtil.Grow(docs, minSize);
            scores = ArrayUtil.GrowExact(scores, docs.Length);
        }
    }

    /// <summary>
    /// Copy content from the given {@link DocAndFloatFeatureBuffer}, expanding float scores to
    /// doubles.
    /// </summary>
    public void CopyFrom(DocAndFloatFeatureBuffer buffer)
    {
        GrowNoCopy(buffer.size);
        Array.Copy(buffer.docs, 0, docs, 0, buffer.size);
        for (int i = 0; i < buffer.size; ++i)
        {
            scores[i] = buffer.features[i];
        }

        this.size = buffer.size;
    }
}