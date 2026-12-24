using J2N;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search;

public class TestBitSetDocIdStream : BaseDocIdStreamTestCase
{
    protected override int[] RandomDocs()
    {
        int min = Random().NextInt(1000);
        int length = Random().NextInt(300);
        // From fully dense to ~10% dense
        int inverseDensity = TestUtil.NextInt(Random(), 1, 10);
        int[] docs = new int[length];
        int numDocs = 0;
        for (int i = 0; i < length; ++i)
        {
            if (Random().NextInt(inverseDensity) == 0)
            {
                docs[numDocs++] = min + i;
            }
        }

        return ArrayUtil.CopyOfSubArray(docs, 0, numDocs);
    }

    protected override DocIdStream NewStream(int[] docs)
    {
        // The bit set may start before the first doc and end after the last doc
        int first = docs.Length == 0 ? Random().NextInt(1000) : docs[0];
        int end = docs.Length == 0 ? first : docs[docs.Length - 1] + 1;
        int offset = first - Random().NextInt(Math.Min(first, 100) + 1);
        FixedBitSet bitSet = new FixedBitSet(end - offset + Random().NextInt(100));
        foreach (int doc in docs)
        {
            bitSet.Set(doc - offset);
        }

        return new BitSetDocIdStream(bitSet, offset);
    }
}
