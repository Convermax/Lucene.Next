

namespace System;
public class ListIterator<T1>
{
    private IList<T1> list;
    private int index;

    public ListIterator(IList<T1> list, int index)
    {
        this.list = list;
        this.index = index;
    }

    public T1 Previous()
    {
        return list[(index--) - 1];
    }

    public int PreviousIndex()
    {
        return index - 1;
    }

    public void Remove()
    {
        list.Remove(index);
    }
}