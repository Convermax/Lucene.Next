using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Search;
internal sealed class DisiPriorityQueue2 : DisiPriorityQueue
{
    private DisiWrapper top, top2;
    public override IEnumerator<DisiWrapper> GetEnumerator()
    {
        if (top2 != null)
        {
            return DummyArrays.AsList(top, top2).GetEnumerator();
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

    public override int Size()
    {
        return top2 == null ? (top == null ? 0 : 1) : 2;
    }

    public override DisiWrapper Top()
    {
        return top;
    }

    public override DisiWrapper Top2()
    {
        return top2;
    }

    public override DisiWrapper TopList()
    {
        DisiWrapper topList = null;
        if (top != null)
        {
            top.next = null;
            topList = top;
            if (top2 != null && top.doc == top2.doc)
            {
                top2.next = topList;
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
        if (top2 != null && top2.doc < top.doc)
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