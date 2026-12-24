namespace Lucene.Support;

public class JavaPriorityQueue<T>
{
    private PriorityQueue<T, T> holder;
    private int n;
    private IComparer<T> anonymousIComparer;

    public JavaPriorityQueue()
    {
        holder = new PriorityQueue<T, T>();
    }

    public JavaPriorityQueue(IComparer<T> anonymousIComparer)
    {
        holder = new PriorityQueue<T, T>(anonymousIComparer);
    }

    public JavaPriorityQueue(int n, IComparer<T> anonymousIComparer)
    {
        holder = new PriorityQueue<T, T>(n, anonymousIComparer);
    }

    public int Count()
    {
        return holder.Count;
    }

    public void Offer(T cell)
    {
        holder.Enqueue(cell, cell);
    }

    public T Peek()
    {
        return holder.Peek();
    }

    public T Poll()
    {
        return holder.Dequeue();
    }

    public Stream<T> Stream()
    {
        throw new NotImplementedException();
    }

    public void Add(T item)
    {
        throw new NotImplementedException();
    }

    public bool IsEmpty()
    {
        return holder.Count == 0;
    }

    public T[] ToArray()
    {
        return holder.UnorderedItems.Select(v => v.Element).ToArray();
    }
}
