using J2N;
using Lucene.Tests.Util;

namespace Lucene.Util.Fst;

public class TestFSTSuffixNodeCache : LuceneTestCase
{
    public virtual void TestCopyFallbackNodeBytes()
    {
        // we don't need the FSTCompiler in this test
        FSTSuffixNodeCache<object> suffixCache = new FSTSuffixNodeCache<object>(null, 1);
        FSTSuffixNodeCache<Object>.PagedGrowableHash primaryHashTable = new FSTSuffixNodeCache<Object>.PagedGrowableHash(suffixCache);
        FSTSuffixNodeCache<Object>.PagedGrowableHash fallbackHashTable = new FSTSuffixNodeCache<Object>.PagedGrowableHash(suffixCache);
        int nodeLength = AtLeast(500);
        long fallbackHashSlot = 1;
        byte[] fallbackBytes = RandomBytes.RandomBytesOfLength(Random(), nodeLength);
        fallbackHashTable.CopyNodeBytes(fallbackHashSlot, fallbackBytes, nodeLength);
        // check if the bytes we wrote are the same as the original bytes
        byte[] storedBytes = fallbackHashTable.GetBytes(fallbackHashSlot, nodeLength);
        for (int i = 0; i < nodeLength; i++)
        {
            AssertEquals("byte @ index=" + i, fallbackBytes[i], storedBytes[i]);
        }

        long primaryHashSlot = 2;
        primaryHashTable.CopyFallbackNodeBytes(primaryHashSlot, fallbackHashTable, fallbackHashSlot, nodeLength);
        // check if the bytes we copied are the same as the original bytes
        byte[] copiedBytes = primaryHashTable.GetBytes(primaryHashSlot, nodeLength);
        for (int i = 0; i < nodeLength; i++)
        {
            AssertEquals("byte @ index=" + i, fallbackBytes[i], copiedBytes[i]);
        }
    }
}
