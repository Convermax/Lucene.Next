using Lucene.Search;
using Lucene.Tests.Util;

namespace Lucene.Util;

public class TestIntArrayDocIdSet : BaseDocIdSetTestCase<IntArrayDocIdSet>
{
    public override IntArrayDocIdSet CopyOf(System.BitSet bs, int length)
    {
        int[] docs = new int[0];
        int l = 0;
        for (int i = bs.NextSetBit(0); i != -1; i = bs.NextSetBit(i + 1))
        {
            docs = ArrayUtil.Grow(docs, length + 1);
            docs[l++] = i;
        }

        docs = ArrayUtil.Grow(docs, length + 1);
        docs[l] = DocIdSetIterator.NO_MORE_DOCS;
        return new IntArrayDocIdSet(docs, l);
    }
}
