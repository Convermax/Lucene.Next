using static Org.Apache.Lucene.Util.Packed.MonotonicBlockPackedReader;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Util.Packed;
public sealed class MonotonicBlockPackedWriter : AbstractBlockPackedWriter
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    /// <param name = "blockSize">the number of values of a single block, must be a power of 2</param>
    public MonotonicBlockPackedWriter(Org.Apache.Lucene.Store.DataOutput @out, int blockSize) : base(@out, blockSize)
    {
    }

    public override void Add(long l)
    {
        if (!(l >= 0))
            throw new InvalidOperationException();
        base.Add(l);
    }

    protected override void Flush()
    {
        if (!(off > 0))
            throw new InvalidOperationException();
        float avg = off == 1 ? 0F : (float)((values[off - 1] - values[0])) / (off - 1);
        long min = values[0];
        // adjust min so that all deltas will be positive
        for (int i = 1; i < off; ++i)
        {
            long actual = values[i];
            long expected = Expected(min, avg, i);
            if (expected > actual)
            {
                min -= (expected - actual);
            }
        }

        long maxDelta = 0;
        for (int i = 0; i < off; ++i)
        {
            values[i] = values[i] - Expected(min, avg, i);
            maxDelta = Math.Max(maxDelta, values[i]);
        }

        @out.WriteZLong(min);
        @out.WriteInt(Float.FloatToIntBits(avg));
        if (maxDelta == 0)
        {
            @out.WriteVInt(0);
        }
        else
        {
            int bitsRequired = PackedInts.BitsRequired(maxDelta);
            @out.WriteVInt(bitsRequired);
            WriteValues(bitsRequired);
        }

        off = 0;
    }
}