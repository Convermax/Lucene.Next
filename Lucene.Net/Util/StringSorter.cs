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

namespace Org.Apache.Lucene.Util;
public abstract class StringSorter : Org.Apache.Lucene.Index.Sorter
{
    private readonly IComparer<BytesRef> cmp;
    protected readonly BytesRefBuilder scratch1 = new BytesRefBuilder();
    protected readonly BytesRefBuilder scratch2 = new BytesRefBuilder();
    protected readonly BytesRefBuilder pivotBuilder = new BytesRefBuilder();
    protected readonly BytesRef scratchBytes1 = new BytesRef();
    protected readonly BytesRef scratchBytes2 = new BytesRef();
    protected readonly BytesRef pivot = new BytesRef();
    protected StringSorter(IComparer<BytesRef> cmp)
    {
        this.cmp = cmp;
    }

    protected abstract void Get(BytesRefBuilder builder, BytesRef result, int i);
    protected virtual int Compare(int i, int j)
    {
        Get(scratch1, scratchBytes1, i);
        Get(scratch2, scratchBytes2, j);
        return cmp.Compare(scratchBytes1, scratchBytes2);
    }

    public virtual void Sort(int from, int to)
    {
        if (cmp is BytesRefComparator bCmp)
        {
            RadixSorter(bCmp).Sort(from, to);
        }
        else
        {
            FallbackSorter(cmp).Sort(from, to);
        }
    }

    /// <summary>
    /// A radix sorter for {@link BytesRef}
    /// </summary>
    protected class MSBStringRadixSorter : MSBRadixSorter
    {
        private readonly BytesRefComparator cmp;
        protected MSBStringRadixSorter(BytesRefComparator cmp) : base(cmp.comparedBytesCount)
        {
            this.cmp = cmp;
        }

        protected virtual void Swap(int i, int j)
        {
            this.Swap(i, j);
        }

        protected override int ByteAt(int i, int k)
        {
            this.pclass.Get(this.pclass.scratch1, this.pclass.scratchBytes1, i);
            return cmp.ByteAt(this.pclass.scratchBytes1, k);
        }

        protected override Org.Apache.Lucene.Index.Sorter GetFallbackSorter(int k)
        {
            return FallbackSorter(((o1, o2) => cmp.Compare(o1, o2, k)));
        }

        private readonly StringSorter pclass;
    }

    protected virtual Org.Apache.Lucene.Index.Sorter RadixSorter(BytesRefComparator cmp)
    {
        return new MSBStringRadixSorter(cmp);
    }

    protected virtual Org.Apache.Lucene.Index.Sorter FallbackSorter(IComparer<BytesRef> cmp)
    {
        return new AnonymousIntroSorter(this);
    }

    private sealed class AnonymousIntroSorter : IntroSorter
    {
        protected void Swap(int i, int j)
        {
            this.Swap(i, j);
        }

        protected override int Compare(int i, int j)
        {
            this.pclass.Get(this.pclass.scratch1, this.pclass.scratchBytes1, i);
            this.pclass.Get(this.pclass.scratch2, this.pclass.scratchBytes2, j);
            return this.pclass.cmp.Compare(this.pclass.scratchBytes1, this.pclass.scratchBytes2);
        }

        protected override void SetPivot(int i)
        {
            this.pclass.Get(this.pclass.pivotBuilder, this.pclass.pivot, i);
        }

        protected override int ComparePivot(int j)
        {
            this.pclass.Get(this.pclass.scratch1, this.pclass.scratchBytes1, j);
            return this.pclass.cmp.Compare(this.pclass.pivot, this.pclass.scratchBytes1);
        }

        private readonly StringSorter pclass;
        public AnonymousIntroSorter(StringSorter pclass)
        {
            this.pclass = pclass;
        }
    }
}