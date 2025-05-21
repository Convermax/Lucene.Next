using Org.Apache.Lucene.Util.Fst.FSTCompiler;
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
public sealed class OnHeapFSTStore : FSTReader
{
    private static readonly long BASE_RAM_BYTES_USED = RamUsageEstimator.ShallowSizeOfInstance(typeof(OnHeapFSTStore));
    /// <summary>
    /// A {@link ReadWriteDataOutput}, used during reading when the FST is very large (more than 1 GB).
    /// If the FST is less than 1 GB then bytesArray is set instead.
    /// </summary>
    private ReadWriteDataOutput dataOutput;
    /// <summary>
    /// Used at read time when the FST fits into a single byte[].
    /// </summary>
    private readonly byte[] bytesArray;
    public OnHeapFSTStore(int maxBlockBits, Org.Apache.Lucene.Store.DataInput @in, long numBytes)
    {
        if (maxBlockBits < 1 || maxBlockBits > 30)
        {
            throw new ArgumentException("maxBlockBits should be 1 .. 30; got " + maxBlockBits);
        }

        if (numBytes > 1 << maxBlockBits)
        {
            // FST is big: we need multiple pages
            dataOutput = (ReadWriteDataOutput)(GetOnHeapReaderWriter(maxBlockBits));
            dataOutput.CopyBytes(@in, numBytes);
            dataOutput.Freeze();
            bytesArray = null;
        }
        else
        {
            // FST fits into a single block: use ByteArrayBytesStoreReader for less overhead
            bytesArray = new byte[(int)(numBytes)];
            @in.ReadBytes(bytesArray, 0, bytesArray.Length);
        }
    }

    public long RamBytesUsed()
    {
        long size = BASE_RAM_BYTES_USED;
        if (bytesArray != null)
        {
            size += bytesArray.Length;
        }
        else
        {
            size += dataOutput.RamBytesUsed();
        }

        return size;
    }

    public FST.BytesReader GetReverseBytesReader()
    {
        if (bytesArray != null)
        {
            return new ReverseBytesReader(bytesArray);
        }
        else
        {
            return dataOutput.GetReverseBytesReader();
        }
    }

    public void WriteTo(Org.Apache.Lucene.Store.DataOutput @out)
    {
        if (dataOutput != null)
        {
            dataOutput.WriteTo(@out);
        }
        else
        {
            if (!(bytesArray != null))
                Debug.Fail("bytesArray!=null");
            @out.WriteBytes(bytesArray, 0, bytesArray.Length);
        }
    }
}