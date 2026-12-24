using J2N;
using Lucene.Tests.Store;
using Lucene.Util;

namespace Lucene.Store;

public class TestMultiByteBuffersDirectory : BaseChunkedDirectoryTestCase
{
    protected override Lucene.Store.Directory GetDirectory(System.IO.FileSystemInfo path, int maxChunkSize)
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
