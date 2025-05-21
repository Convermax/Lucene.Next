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

namespace Org.Apache.Lucene.Util.Bkd;
public sealed class HeapPointReader : PointReader
{
    private int curRead;
    private readonly int end;
    private readonly IntFunction<PointValue> points;
    internal HeapPointReader(IntFunction<PointValue> points, int start, int end)
    {
        curRead = start - 1;
        this.end = end;
        this.points = points;
    }

    public bool Next()
    {
        curRead++;
        return curRead < end;
    }

    public PointValue PointValue()
    {
        return points.Apply(curRead);
    }

    public void Dispose()
    {
    }
}