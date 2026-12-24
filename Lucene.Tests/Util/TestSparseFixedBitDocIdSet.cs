using Lucene.Tests.Util;

namespace Lucene.Util;

public class TestSparseFixedBitDocIdSet : BaseDocIdSetTestCase<BitDocIdSet>
{
    public override BitDocIdSet CopyOf(System.BitSet bs, int length)
    {
        SparseFixedBitSet set = new SparseFixedBitSet(length);
        // SparseFixedBitSet can be sensitive to the order of insertion so
        // randomize insertion a bit
        IList<int> buffer = new List<int>();
        for (int doc = bs.NextSetBit(0); doc != -1; doc = bs.NextSetBit(doc + 1))
        {
            buffer.Add(doc);
            if (buffer.Count >= 100000)
            {
                Collections.Shuffle(buffer, Random());
                foreach (int i in buffer)
                {
                    set.Set(i);
                }

                buffer.Clear();
            }
        }

        Collections.Shuffle(buffer, Random());
        foreach (int i in buffer)
        {
            set.Set(i);
        }

        return new BitDocIdSet(set, set.ApproximateCardinality());
    }
}
