namespace Lucene.Support;

public class ListIterator
{
    private System.Collections.IList list;
    private int index;
    private bool canRemove;

    public ListIterator(System.Collections.IList list, int index)
    {
        this.list = list;
        this.index = index;
    }

    public object? Previous()
    {
        if (index <= 0)
            throw new NoSuchElementException();
        canRemove = true;
        return list[--index];
    }

    public int PreviousIndex()
    {
        return index - 1;
    }

    public void Remove()
    {
        if (!canRemove)
            throw new InvalidOperationException();
        canRemove = false;
        list.RemoveAt(index);
    }
}
