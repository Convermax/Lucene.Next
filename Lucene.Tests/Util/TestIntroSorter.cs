using J2N;

namespace Lucene.Util;

public class TestIntroSorter : BaseSortTestCase
{
    public TestIntroSorter() : base(false)
    {
    }

    public override Lucene.Util.Sorter NewSorter(Entry[] arr)
    {
        return new ArrayIntroSorter<Entry>(arr, Comparator.NaturalOrder<Entry>());
    }
}
