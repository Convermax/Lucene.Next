using Org.Apache.Lucene.Util;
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
public sealed class PagedMutable : AbstractPagedMutable<PagedMutable>
{
    internal readonly PackedInts.Format format;
    /// <summary>
    /// Create a new {@link PagedMutable} instance.
    /// </summary>
    /// <param name = "size">the number of values to store.</param>
    /// <param name = "pageSize">the number of values per page</param>
    /// <param name = "bitsPerValue">the number of bits per value</param>
    /// <param name = "acceptableOverheadRatio">an acceptable overhead ratio</param>
    public PagedMutable(long size, int pageSize, int bitsPerValue, float acceptableOverheadRatio) : this(size, pageSize, PackedInts.FastestFormatAndBits(pageSize, bitsPerValue, acceptableOverheadRatio))
    {
        FillPages();
    }

    internal PagedMutable(long size, int pageSize, PackedInts.FormatAndBits formatAndBits) : this(size, pageSize, formatAndBits.BitsPerValue(), formatAndBits.Format())
    {
    }

    internal PagedMutable(long size, int pageSize, int bitsPerValue, PackedInts.Format format) : base(bitsPerValue, size, pageSize)
    {
        this.format = format;
    }

    protected override Org.Apache.Lucene.Util.Packed.PackedInts.Mutable NewMutable(int valueCount, int bitsPerValue)
    {
        return PackedInts.GetMutable(valueCount, this.bitsPerValue, format);
    }

    protected override PagedMutable NewUnfilledCopy(long newSize)
    {
        return new PagedMutable(newSize, PageSize(), bitsPerValue, format);
    }

    protected override long BaseRamBytesUsed()
    {
        return base.BaseRamBytesUsed() + RamUsageEstimator.NUM_BYTES_OBJECT_REF;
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