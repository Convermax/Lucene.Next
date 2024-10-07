using static Org.Apache.Lucene.Util.Packed.PackedInts;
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
public sealed class PagedGrowableWriter : AbstractPagedMutable<PagedGrowableWriter>
{
    internal readonly float acceptableOverheadRatio;
    /// <summary>
    /// Create a new {@link PagedGrowableWriter} instance.
    /// </summary>
    /// <param name = "size">the number of values to store.</param>
    /// <param name = "pageSize">the number of values per page</param>
    /// <param name = "startBitsPerValue">the initial number of bits per value</param>
    /// <param name = "acceptableOverheadRatio">an acceptable overhead ratio</param>
    public PagedGrowableWriter(long size, int pageSize, int startBitsPerValue, float acceptableOverheadRatio) : this(size, pageSize, startBitsPerValue, acceptableOverheadRatio, true)
    {
    }

    internal PagedGrowableWriter(long size, int pageSize, int startBitsPerValue, float acceptableOverheadRatio, bool fillPages) : base(startBitsPerValue, size, pageSize)
    {
        this.acceptableOverheadRatio = acceptableOverheadRatio;
        if (fillPages)
        {
            FillPages();
        }
    }

    protected override Org.Apache.Lucene.Util.Packed.PackedInts.Mutable NewMutable(int valueCount, int bitsPerValue)
    {
        return new GrowableWriter(bitsPerValue, valueCount, acceptableOverheadRatio);
    }

    protected override PagedGrowableWriter NewUnfilledCopy(long newSize)
    {
        return new PagedGrowableWriter(newSize, PageSize(), bitsPerValue, acceptableOverheadRatio, false);
    }

    protected override long BaseRamBytesUsed()
    {
        return base.BaseRamBytesUsed() + sizeof(float);
    }

    public override long LongValue()
    {
        throw new NotImplementedException();
    }

    public override bool AdvanceExact(int doc)
    {
        throw new NotImplementedException();
    }
}