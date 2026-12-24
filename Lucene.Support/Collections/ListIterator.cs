namespace Lucene.Support;

public class ListIterator
{
    private System.Collections.IList list;
    private int index;

    public ListIterator(System.Collections.IList list, int index)
    {
        this.list = list;
        this.index = index;
    }

    public object? Previous()
    {
        return list[(index--) - 1];
    }

    public int PreviousIndex()
    {
        return index - 1;
    }

    public void Remove()
    {
        list.RemoveAt(index);
    }
}
