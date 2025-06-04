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

namespace Lucene.Internal.Vectorization;
internal sealed class DefaultDocValuesRangeSupport : DocValuesRangeSupport
{
    internal static readonly DefaultDocValuesRangeSupport INSTANCE = new DefaultDocValuesRangeSupport();
    private DefaultDocValuesRangeSupport()
    {
    }

    public void RangeIntoBitSet(Lucene.Util.LongValues values, int fromDoc, int toDoc, long minValue, long maxValue, FixedBitSet bitSet, int offset)
    {
        // Scalar fallback implementation
        for (int d = fromDoc; d < toDoc; d++)
        {
            long v = values[d];
            if (v >= minValue && v <= maxValue)
            {
                bitSet.Set(d - offset);
            }
        }
    }
}