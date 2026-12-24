namespace Lucene.Util;

//[RunWith(typeof(RandomizedRunner))]
public class TestInPlaceMergeSorter : BaseSortTestCase
{
    public TestInPlaceMergeSorter() : base(true)
    {
    }

    public override Lucene.Util.Sorter NewSorter(Entry[] arr)
    {
        return new AnonymousInPlaceMergeSorter(arr);
    }

    private sealed class AnonymousInPlaceMergeSorter(Entry[] arr) : InPlaceMergeSorter
    {
        protected override int Compare(int i, int j)
        {
            return arr[i].CompareTo(arr[j]);
        }

        protected override void Swap(int i, int j)
        {
            ArrayUtil.Swap(arr, i, j);
        }
    }
}
