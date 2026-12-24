namespace Lucene.Support;

public class JavaPriorityQueue<T>
{
    private PriorityQueue<T, T> holder;

    public JavaPriorityQueue()
    {
        holder = new PriorityQueue<T, T>(Comparator.Natural<T>());
    }

    public JavaPriorityQueue(IComparer<T> anonymousIComparer)
    {
        holder = new PriorityQueue<T, T>(anonymousIComparer);
    }

    public int Count()
    {
        return holder.Count;
    }

    public void Offer(T cell)
    {
        if (cell is null)
            throw new NullReferenceException();
        holder.Enqueue(cell, cell);
    }

    public T Peek()
    {
        return holder.TryPeek(out T? element, out _) ? element : default!;
    }

    public T Poll()
    {
        return holder.TryDequeue(out T? element, out _) ? element : default!;
    }

    public bool IsEmpty()
    {
        return holder.Count == 0;
    }

    public T[] ToArray()
    {
        return holder.UnorderedItems.Select(v => v.Element).ToArray();
    }

    public override string ToString() => JavaText.FormatCollection(holder.UnorderedItems.Select(v => v.Element));
}
