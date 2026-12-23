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

namespace Lucene.Util;
public abstract class StringSorter : Lucene.Util.Sorter
{
    protected readonly IComparer<BytesRef> cmp;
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
    protected override int Compare(int i, int j)
    {
        Get(scratch1, scratchBytes1, i);
        Get(scratch2, scratchBytes2, j);
        return cmp.Compare(scratchBytes1, scratchBytes2);
    }

    public override void Sort(int from, int to)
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
    internal class MSBStringRadixSorter : MSBRadixSorter
    {
        private readonly BytesRefComparator cmp;
        internal MSBStringRadixSorter(BytesRefComparator cmp, StringSorter pclass) : base(cmp.comparedBytesCount)
        {
            this.cmp = cmp;
            this.pclass = pclass;
        }

        protected override void Swap(int i, int j)
        {
            this.pclass.Swap(i, j);
        }

        protected override int ByteAt(int i, int k)
        {
            this.pclass.Get(this.pclass.scratch1, this.pclass.scratchBytes1, i);
            return cmp.ByteAt(this.pclass.scratchBytes1, k);
        }

        protected override Lucene.Util.Sorter GetFallbackSorter(int k)
        {
            return this.pclass.FallbackSorter(WrapperUtils.Create<BytesRef>((o1, o2) => cmp.Compare(o1, o2, k)));
        }

        private readonly StringSorter pclass;
    }

    protected virtual Lucene.Util.Sorter RadixSorter(BytesRefComparator cmp)
    {
        return new MSBStringRadixSorter(cmp, this);
    }

    protected virtual Lucene.Util.Sorter FallbackSorter(IComparer<BytesRef> cmp)
    {
        return new AnonymousIntroSorter(this, cmp);
    }

    private sealed class AnonymousIntroSorter : IntroSorter
    {
        protected override void Swap(int i, int j)
        {
            this.pclass.Swap(i, j);
        }

        protected override int Compare(int i, int j)
        {
            this.pclass.Get(this.pclass.scratch1, this.pclass.scratchBytes1, i);
            this.pclass.Get(this.pclass.scratch2, this.pclass.scratchBytes2, j);
            return cmp.Compare(this.pclass.scratchBytes1, this.pclass.scratchBytes2);
        }

        protected override void SetPivot(int i)
        {
            this.pclass.Get(this.pclass.pivotBuilder, this.pclass.pivot, i);
        }

        protected override int ComparePivot(int j)
        {
            this.pclass.Get(this.pclass.scratch1, this.pclass.scratchBytes1, j);
            return cmp.Compare(this.pclass.pivot, this.pclass.scratchBytes1);
        }

        private readonly StringSorter pclass;
        private readonly IComparer<BytesRef> cmp;
        public AnonymousIntroSorter(StringSorter pclass, IComparer<BytesRef> cmp)
        {
            this.pclass = pclass;
            this.cmp = cmp;
        }
    }
}