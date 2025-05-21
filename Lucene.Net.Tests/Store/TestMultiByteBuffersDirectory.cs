using Org.Apache.Lucene.Tests.Store;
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

namespace Org.Apache.Lucene.Store;
public class TestMultiByteBuffersDirectory : BaseChunkedDirectoryTestCase
{
    protected override Org.Apache.Lucene.Store.Directory GetDirectory(System.IO.DirectoryInfo path, int maxChunkSize)
    {
        // round down huge values (above 20) to keep RAM usage low in tests (especially in nightly)
        int bitsPerBlock = Math.Min(20, Math.Max(ByteBuffersDataOutput.LIMIT_MIN_BITS_PER_BLOCK, Integer.NumberOfTrailingZeros(BitUtil.NextHighestPowerOfTwo(maxChunkSize))));
        Func<ByteBuffersDataOutput> outputSupplier = (() =>
        {
            return new ByteBuffersDataOutput(bitsPerBlock, bitsPerBlock, ByteBuffersDataOutput.ALLOCATE_BB_ON_HEAP, ByteBuffersDataOutput.NO_REUSE);
        });
        return new ByteBuffersDirectory(new SingleInstanceLockFactory(), outputSupplier, ByteBuffersDirectory.OUTPUT_AS_MANY_BUFFERS);
    }
}