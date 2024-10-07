
using System.Collections;

namespace System;
public class Deque<T1>: Queue<T1>, ICollection<T1>, IEnumerable<T1>
{
    public bool IsReadOnly => false;

    public void Add(T1 token)
    {
        throw new NotImplementedException();
    }

    public bool IsEmpty()
    {
        throw new NotImplementedException();
    }


    public IEnumerator<T1> DescendingIterator()
    {
        throw new NotImplementedException();
    }
    public T1 GetLast()
    {
        throw new NotImplementedException();
    }

    public T1 RemoveFirst()
    {
        throw new NotImplementedException();
    }

    IEnumerator IEnumerable.GetEnumerator()
    {
        throw new NotImplementedException();
    }

    public T1 GetFirst()
    {
        throw new NotImplementedException();
    }

    public void AddFirst(T1 arg)
    {
        throw new NotImplementedException();
    }

    public void AddLast(T1 arg)
    {
        throw new NotImplementedException();
    }

    public T1 Pop()
    {
        throw new NotImplementedException();
    }

    public void Push(T1 pointTree)
    {
        throw new NotImplementedException();
    }

    public bool Remove(T1 item)
    {
        throw new NotImplementedException();
    }
}