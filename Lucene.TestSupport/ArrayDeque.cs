namespace Lucene.Support;

public class ArrayDeque<T> : LinkedList<T>
{
    public bool IsEmpty() => Count == 0;

    public T Remove() => RemoveFirst();

    public new T RemoveFirst()
    {
        if (First is null)
        {
            throw new InvalidOperationException("Deque is empty");
        }

        T value = First.Value;
        base.RemoveFirst();
        return value;
    }

    public new T RemoveLast()
    {
        if (Last is null)
        {
            throw new InvalidOperationException("Deque is empty");
        }

        T value = Last.Value;
        base.RemoveLast();
        return value;
    }

    public T? Poll()
    {
        if (First is null)
        {
            return default;
        }

        T value = First.Value;
        base.RemoveFirst();
        return value;
    }

    public T? Peek() => First is null ? default : First.Value;
}
