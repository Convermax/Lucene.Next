using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Special;

public class PriorityQueue<T>
{
    private int n;
    private IComparer<T> anonymousIComparer;

    public PriorityQueue()
    {
    }

    public PriorityQueue(int n, IComparer<T> anonymousIComparer)
    {
        this.n = n;
        this.anonymousIComparer = anonymousIComparer;
    }

    public int Count()
    {
        throw new NotImplementedException();
    }

    public void Offer(T cell)
    {
        throw new NotImplementedException();
    }

    public T Peek()
    {
        throw new NotImplementedException();
    }

    public T Poll()
    {
        throw new NotImplementedException();
    }

    public T[] ToArray()
    {
        throw new NotImplementedException();
    }
}
