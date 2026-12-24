namespace Lucene.Util;

public class TestIntroSorter : BaseSortTestCase
{
    public TestIntroSorter() : base(false)
    {
    }

    public override Sorter NewSorter(Entry[] arr)
    {
        return new ArrayIntroSorter<Entry>(arr, Comparator.NaturalOrder<Entry>());
    }
}
