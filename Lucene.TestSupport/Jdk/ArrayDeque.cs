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

    public override string ToString() => "[" + string.Join(", ", this.Select(item => ReferenceEquals(item, this) ? "(this Collection)" : JavaText.Format(item))) + "]";
}
