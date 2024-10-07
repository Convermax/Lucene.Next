
using J2N.IO;
using System.Collections;

namespace System;
public class ArrayDeque<T> : Deque<T>
{
    private int numFields;

    public ArrayDeque()
    {
    }

    public ArrayDeque(int numFields)
    {
        this.numFields = numFields;
    }

    public void AddAll(IEnumerable<T> buffer)
    {
        throw new NotImplementedException();
    }
    public void ForEach(Action<T> blockReuse)
    {
        throw new NotImplementedException();
    }


    public T PollFirst()
    {
        throw new NotImplementedException();
    }

    public void Push(int dest)
    {
        throw new NotImplementedException();
    }

    public void RemoveLast()
    {
        throw new NotImplementedException();
    }
}