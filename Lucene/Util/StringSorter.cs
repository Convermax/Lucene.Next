namespace Lucene.Util;

/// <summary>
/// A <see cref="BytesRef"/> sorter tries to use a efficient radix sorter if <c>StringSorter.Cmp</c> is a
/// <see cref="BytesRefComparator"/>, otherwise fallback to <see cref="StringSorter.FallbackSorter"/>
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public abstract class StringSorter : Sorter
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
    /// A radix sorter for <see cref="BytesRef"/>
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

        protected override Sorter GetFallbackSorter(int k)
        {
            return this.pclass.FallbackSorter(WrapperUtils.Create<BytesRef>((o1, o2) => cmp.Compare(o1, o2, k)));
        }

        private readonly StringSorter pclass;
    }

    protected virtual Sorter RadixSorter(BytesRefComparator cmp)
    {
        return new MSBStringRadixSorter(cmp, this);
    }

    protected virtual Sorter FallbackSorter(IComparer<BytesRef> cmp)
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
