using Lucene.Tests.Util;

namespace Lucene.Util;

public class TestTimSorter : BaseSortTestCase
{
    public TestTimSorter() : base(true)
    {
    }

    public override Sorter NewSorter(Entry[] arr)
    {
        return new ArrayTimSorter<Entry>(arr, Comparator.NaturalOrder<Entry>(), TestUtil.NextInt(Random(), 0, arr.Length));
    }
}
