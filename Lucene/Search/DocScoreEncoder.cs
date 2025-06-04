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
internal class DocScoreEncoder
{
    internal static readonly long LEAST_COMPETITIVE_CODE = Encode(int.MaxValue, Float.NEGATIVE_INFINITY);
    internal static long Encode(int docId, float score)
    {
        return (((long)(NumericUtils.FloatToSortableInt(score))) << 32) | (int.MaxValue - docId);
    }

    internal static float ToScore(long value)
    {
        return NumericUtils.SortableIntToFloat((int)((value >>> 32)));
    }

    internal static int DocId(long value)
    {
        return int.MaxValue - ((int)(value));
    }
}