namespace Lucene.Search;

/// <summary>
/// <see cref="DisiPriorityQueue"/> of two entries or less.
/// </summary>
internal sealed class DisiPriorityQueue2 : DisiPriorityQueue
{
    private DisiWrapper top, top2;
    public override IEnumerator<DisiWrapper> GetEnumerator()
    {
        if (top2 != null)
        {
            return Arrays.AsList(top, top2).GetEnumerator();
        }
        else if (top != null)
        {
            return Collections.Singleton(top).GetEnumerator();
        }
        else
        {
            return Collections.EmptyIterator<DisiWrapper>();
        }
    }

    public override int Count => top2 == null ? (top == null ? 0 : 1) : 2;

    public override DisiWrapper Top => top;

    public override DisiWrapper Top2 => top2;

    internal override int Top2Doc => top2 == null ? DocIdSetIterator.NoMoreDocs : top2.Doc;

    public override DisiWrapper GetTopList()
    {
        DisiWrapper topList = null;
        if (top != null)
        {
            top.Next = null;
            topList = top;
            if (top2 != null && top.Doc == top2.Doc)
            {
                top2.Next = topList;
                topList = top2;
            }
        }

        return topList;
    }

    public override DisiWrapper Add(DisiWrapper entry)
    {
        if (top == null)
        {
            return top = entry;
        }
        else if (top2 == null)
        {
            top2 = entry;
            return UpdateTop();
        }
        else
        {
            throw new InvalidOperationException("Trying to add a 3rd element to a DisiPriorityQueue configured with a max size of 2");
        }
    }

    public override DisiWrapper Pop()
    {
        DisiWrapper ret = top;
        top = top2;
        top2 = null;
        return ret;
    }

    public override DisiWrapper UpdateTop()
    {
        if (top2 != null && top2.Doc < top.Doc)
        {
            DisiWrapper tmp = top;
            top = top2;
            top2 = tmp;
        }

        return top;
    }

    internal override DisiWrapper UpdateTop(DisiWrapper topReplacement)
    {
        top = topReplacement;
        return UpdateTop();
    }

    public override void Clear()
    {
        top = null;
        top2 = null;
    }
}
