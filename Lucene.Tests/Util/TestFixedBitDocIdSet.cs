using Lucene.Tests.Util;

namespace Lucene.Util;

public class TestFixedBitDocIdSet : BaseDocIdSetTestCase<BitDocIdSet>
{
    public override BitDocIdSet CopyOf(System.BitSet bs, int length)
    {
        FixedBitSet set = new FixedBitSet(length);
        for (int doc = bs.NextSetBit(0); doc != -1; doc = bs.NextSetBit(doc + 1))
        {
            set.Set(doc);
        }

        return new BitDocIdSet(set);
    }
}
