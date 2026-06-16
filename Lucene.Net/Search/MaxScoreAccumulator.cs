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
internal sealed class MaxScoreAccumulator
{
    // we use 2^10-1 to check the remainder with a bitwise operation
    private static readonly int DEFAULT_INTERVAL = 0x3ff;
    // scores are always positive
    internal readonly LongAccumulator acc = new LongAccumulator(Math.Max(), long.MinValue);
    // non-final and visible for tests
    internal long modInterval;
    internal MaxScoreAccumulator()
    {
        this.modInterval = DEFAULT_INTERVAL;
    }

    internal void Accumulate(long code)
    {
        acc.Accumulate(code);
    }

    internal long GetRaw()
    {
        return acc.Get();
    }
}