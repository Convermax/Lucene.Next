using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Special;

public class PriorityQueue<T>
{
    private System.Collections.Generic.PriorityQueue<T, T> holder;
    private int n;
    private IComparer<T> anonymousIComparer;

    public PriorityQueue()
    {
        holder = new PriorityQueue<T, T>();
    }
    public PriorityQueue(IComparer<T> anonymousIComparer)
    {
        holder = new PriorityQueue<T, T>(anonymousIComparer);
    }


    public PriorityQueue(int n, IComparer<T> anonymousIComparer)
    {
        holder = new PriorityQueue<T, T>(n, anonymousIComparer);
    }

    public int Count()
    {
        return holder.Count;
    }

    public void Offer(T cell)
    {
        holder.Enqueue(cell,cell);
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
        throw new NotImplementedException();
    }

    public T[] ToArray()
    {
        return holder.UnorderedItems.Select(v=>v.Element).ToArray();
    }
}
