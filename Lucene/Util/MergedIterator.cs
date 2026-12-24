namespace Lucene.Util;

/// <summary>
/// <para>
/// Provides a merged sorted view from several sorted iterators.
/// </para>
/// <para>
/// If built with <c>removeDuplicates</c> set to true and an element appears in multiple
/// iterators then it is deduplicated, that is this iterator returns the sorted union of elements.
/// </para>
/// <para>
/// If built with <c>removeDuplicates</c> set to false then all elements in all iterators
/// are returned.
/// </para>
/// <para>
/// Caveats:
/// </para>
/// <list type="bullet">
/// <item><description>The behavior is undefined if the iterators are not actually sorted.</description></item>
/// <item><description>Null elements are unsupported.</description></item>
/// <item><description>If removeDuplicates is set to true and if a single iterator contains duplicates then they
///       will not be deduplicated.</description></item>
/// <item><description>When elements are deduplicated it is not defined which one is returned.</description></item>
/// <item><description>If removeDuplicates is set to false then the order in which duplicates are returned isn't
///       defined.</description></item>
/// </list>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public sealed class MergedIterator<T> : JavaIteratorAdapter<T>, IPeekableEnumerator<T>
    where T : IComparable<T>
{
    private T current;
    private readonly PriorityQueue<SubIterator<T>> queue;
    private readonly SubIterator<T>[] top;
    private readonly bool removeDuplicates;
    private int numTop;

    public MergedIterator(params IPeekableEnumerator<T>[] iterators) : this(true, iterators)
    {
    }

    public MergedIterator(bool removeDuplicates, params IPeekableEnumerator<T>[] iterators)
    {
        this.removeDuplicates = removeDuplicates;
        queue = PriorityQueue<SubIterator<T>>.UsingComparator(iterators.Length, Comparator.Comparing((SubIterator<T> it) => it.current).ThenComparingInt((it) => it.index));
        top = new SubIterator<T>[iterators.Length];
        int index = 0;
        foreach (IPeekableEnumerator<T> iterator in iterators)
        {
            if (iterator.HasNext())
            {
                SubIterator<T> sub = new SubIterator<T>();
                sub.current = iterator.Next();
                sub.iterator = iterator;
                sub.index = index++;
                queue.Add(sub);
            }
        }
    }

    public override bool HasNext()
    {
        if (queue.Size() > 0)
        {
            return true;
        }

        for (int i = 0; i < numTop; i++)
        {
            if (top[i].iterator.HasNext())
            {
                return true;
            }
        }

        return false;
    }

    public override T Next()
    {
        // restore queue
        PushTop();
        // gather equal top elements
        if (queue.Size() > 0)
        {
            PullTop();
        }
        else
        {
            current = default(T);
        }

        if (current == null)
        {
            throw new NoSuchElementException();
        }

        return current;
    }

    public void Remove()
    {
        throw new NotSupportedException();
    }

    private void PullTop()
    {
        if (Asserts.Enabled && !(numTop == 0))
            throw new InvalidOperationException("numTop==0");
        top[numTop++] = queue.Pop();
        if (removeDuplicates)
        {
            // extract all subs from the queue that have the same top element
            while (queue.Size() != 0 && queue.Top().current.Equals(top[0].current))
            {
                top[numTop++] = queue.Pop();
            }
        }

        current = top[0].current;
    }

    private void PushTop()
    {
        // call next() on each top, and put back into queue
        for (int i = 0; i < numTop; i++)
        {
            if (top[i].iterator.HasNext())
            {
                top[i].current = top[i].iterator.Next();
                queue.Add(top[i]);
            }
            else
            {
                // no more elements
                top[i].current = default(T);
            }
        }

        numTop = 0;
    }

    private class SubIterator<I>
        where I : IComparable<I>
    {
        internal IPeekableEnumerator<I> iterator;
        internal I current;
        internal int index;
    }
}
