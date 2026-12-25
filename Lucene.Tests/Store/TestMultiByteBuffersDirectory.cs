using Lucene.Tests.Store;
using Lucene.Util;

namespace Lucene.Store;

public class TestMultiByteBuffersDirectory : BaseChunkedDirectoryTestCase
{
    protected override Directory GetDirectory(FileSystemInfo path, int maxChunkSize)
    {
        // round down huge values (above 20) to keep RAM usage low in tests (especially in nightly)
        int bitsPerBlock = Math.Min(20, Math.Max(ByteBuffersDataOutput.LimitMinBitsPerBlock, Integer.NumberOfTrailingZeros(BitUtil.NextHighestPowerOfTwo(maxChunkSize))));
        Func<ByteBuffersDataOutput> outputSupplier = () =>
        {
            return new ByteBuffersDataOutput(bitsPerBlock, bitsPerBlock, ByteBuffersDataOutput.AllocateBbOnHeap, ByteBuffersDataOutput.NoReuse);
        };
        return new ByteBuffersDirectory(new SingleInstanceLockFactory(), outputSupplier, ByteBuffersDirectory.OutputAsManyBuffers);
    }
}
