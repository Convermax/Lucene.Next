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
internal abstract class StableStringSorter : StringSorter
{
    internal StableStringSorter(IComparer<BytesRef> cmp) : base(cmp)
    {
    }

    /// <summary>
    /// Save the i-th value into the j-th position in temporary storage.
    /// </summary>
    protected abstract void Save(int i, int j);
    /// <summary>
    /// Restore values between i-th and j-th(excluding) in temporary storage into original storage.
    /// </summary>
    protected abstract void Restore(int i, int j);
    protected override Org.Apache.Lucene.Index.Sorter RadixSorter(BytesRefComparator cmp)
    {
        return new AnonymousStableMSBRadixSorter(cmp.comparedBytesCount, this);
    }

    private sealed class AnonymousStableMSBRadixSorter : StableMSBRadixSorter
    {
        protected override void Save(int i, int j)
        {
            this.Save(i, j);
        }

        protected override void Restore(int i, int j)
        {
            this.Restore(i, j);
        }

        protected void Swap(int i, int j)
        {
            this.Swap(i, j);
        }

        protected override int ByteAt(int i, int k)
        {
            this.pclass.Get(this.pclass.scratch1, this.pclass.scratchBytes1, i);
            return this.pclass.cmp.ByteAt(this.pclass.scratchBytes1, k);
        }

        protected override Org.Apache.Lucene.Index.Sorter GetFallbackSorter(int k)
        {
            return FallbackSorter(((o1, o2) => cmp.Compare(o1, o2, k)));
        }

        private readonly int maxLength;
        private readonly StableStringSorter pclass;
        public AnonymousStableMSBRadixSorter(int maxLength, StableStringSorter pclass) : base(maxLength)
        {
            this.pclass = pclass;
        }
    }

    protected override Org.Apache.Lucene.Index.Sorter FallbackSorter(IComparer<BytesRef> cmp)
    {
        // TODO: Maybe tim sort is better?
        return new AnonymousMergeSorter(this);
    }

    private sealed class AnonymousMergeSorter : StableMSBRadixSorter.MergeSorter
    {
        protected void Save(int i, int j)
        {
            this.Save(i, j);
        }

        protected void Restore(int i, int j)
        {
            this.Restore(i, j);
        }

        protected int Compare(int i, int j)
        {
            this.pclass.Get(this.pclass.scratch1, this.pclass.scratchBytes1, i);
            this.pclass.Get(this.pclass.scratch2, this.pclass.scratchBytes2, j);
            return this.pclass.cmp.Compare(this.pclass.scratchBytes1, this.pclass.scratchBytes2);
        }

        protected void Swap(int i, int j)
        {
            this.Swap(i, j);
        }

        private readonly StableStringSorter pclass;
        public AnonymousMergeSorter(StableStringSorter pclass)
        {
            this.pclass = pclass;
        }
    }
}