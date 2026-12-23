using Lucene.Internal.Vectorization;
using Lucene.Store;
using Lucene.Util;
using Lucene.Index;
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

namespace Lucene.Codecs.Lucene104;
/// <summary>
/// A view of {@link FloatVectorValues} that returns every vector normalized to unit length.
/// </summary>
internal sealed class NormalizedFloatVectorValues : FloatVectorValues
{
    private readonly FloatVectorValues values;
    private readonly float[] normalizedVector;

    internal NormalizedFloatVectorValues(FloatVectorValues values)
    {
        this.values = values;
        this.normalizedVector = new float[values.Dimension()];
    }

    public override int Dimension()
    {
        return values.Dimension();
    }

    public override int Size()
    {
        return values.Size();
    }

    public override int OrdToDoc(int ord)
    {
        return values.OrdToDoc(ord);
    }

    public override float[] VectorValue(int ord)
    {
        Array.Copy(values.VectorValue(ord), 0, normalizedVector, 0, normalizedVector.Length);
        VectorUtil.L2normalize(normalizedVector);
        return normalizedVector;
    }

    public override bool Prefetch(int ord, int count)
    {
        return values.Prefetch(ord, count);
    }

    public override DocIndexIterator GetEnumerator()
    {
        return values.GetEnumerator();
    }

    public override NormalizedFloatVectorValues Copy()
    {
        return new NormalizedFloatVectorValues(values.Copy());
    }
}
