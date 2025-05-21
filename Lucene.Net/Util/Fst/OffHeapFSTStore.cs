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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Util.Fst;
public sealed class OffHeapFSTStore : FSTReader
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(OffHeapFSTStore));
    private readonly IndexInput @in;
    private readonly long offset;
    private readonly long numBytes;
    public OffHeapFSTStore(IndexInput @in, long offset, FST.FSTMetadata<object> metadata)
    {
        this.@in = @in;
        this.offset = offset;
        this.numBytes = metadata.numBytes;
    }

    public long RamBytesUsed()
    {
        return BASE_RAM_BYTES_USED;
    }

    public long Size()
    {
        return numBytes;
    }

    public FST.BytesReader GetReverseBytesReader()
    {
        try
        {
            return new ReverseRandomAccessReader(@in.RandomAccessSlice(offset, numBytes));
        }
        catch (System.IO.IOException e)
        {
            throw new Exception(e);
        }
    }

    public void WriteTo(Org.Apache.Lucene.Store.DataOutput @out)
    {
        throw new NotSupportedException("writeToOutput operation is not supported for OffHeapFSTStore");
    }
}