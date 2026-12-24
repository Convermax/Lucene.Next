using J2N;
using Lucene.Tests.Search;
using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestRangeDocIdStream : BaseDocIdStreamTestCase
{
    protected override int[] RandomDocs()
    {
        int min = Random().NextInt(1000);
        int[] docs = new int[TestUtil.NextInt(Random(), 1, 300)];
        for (int i = 0; i < docs.Length; ++i)
        {
            docs[i] = min + i;
        }

        return docs;
    }

    protected override DocIdStream NewStream(int[] docs)
    {
        return new RangeDocIdStream(docs[0], docs[docs.Length - 1] + 1);
    }

    public virtual void TestIntoArrayFillsArray()
    {
        RangeDocIdStream stream = new RangeDocIdStream(42, 100);
        int[] array = new int[16];
        int o = array.Length;
        int count = array.Length;
        for (int i = 42; i < 100; ++i)
        {
            if (o == count)
            {
                count = stream.IntoArray(array);
                o = 0;
                // Unlike what the DocIdStream contract allows, ranges always fill the array
                if (100 - i >= array.Length)
                {
                    AssertEquals(array.Length, count);
                }
            }

            AssertEquals(i, array[o++]);
        }

        AssertEquals(count, o);
    }
}
