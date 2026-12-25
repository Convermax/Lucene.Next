using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Exposes <see cref="PostingsEnum"/>, merged from <see cref="PostingsEnum"/> API of sub-segments.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class MultiPostingsEnum : PostingsEnum
{
    private readonly MultiTermsEnum parent;
    internal readonly PostingsEnum[] subPostingsEnums;
    private readonly EnumWithSlice[] subs;
    internal int numSubs;
    internal int upto;
    internal PostingsEnum current;
    internal int currentBase;
    internal int doc = -1;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    /// <param name="parent">The <see cref="MultiTermsEnum"/> that created us.</param>
    /// <param name="subReaderCount">How many sub-readers are being merged.</param>
    public MultiPostingsEnum(MultiTermsEnum parent, int subReaderCount)
    {
        this.parent = parent;
        subPostingsEnums = new PostingsEnum[subReaderCount];
        this.subs = new EnumWithSlice[subReaderCount];
        for (int i = 0; i < subs.Length; i++)
        {
            subs[i] = new EnumWithSlice();
        }
    }

    /// <summary>
    /// Returns <c>true</c> if this instance can be reused by the provided <see cref="MultiTermsEnum"/>.
    /// </summary>
    public bool CanReuse(MultiTermsEnum parent)
    {
        return this.parent == parent;
    }

    /// <summary>
    /// Re-use and reset this instance on the provided slices.
    /// </summary>
    public MultiPostingsEnum Reset(EnumWithSlice[] subs, int numSubs)
    {
        this.numSubs = numSubs;
        for (int i = 0; i < numSubs; i++)
        {
            this.subs[i].PostingsEnum = subs[i].PostingsEnum;
            this.subs[i].Slice = subs[i].Slice;
        }

        upto = -1;
        doc = -1;
        current = null;
        return this;
    }

    /// <summary>
    /// How many sub-readers we are merging.
    /// </summary>
    /// <seealso cref="Subs"/>
    public int NumSubs => numSubs;

    /// <summary>
    /// Returns sub-readers we are merging.
    /// </summary>
    public EnumWithSlice[] Subs => subs;

    public override int Freq
    {
        get
        {
            if (Asserts.Enabled && !(current != null))
                throw new InvalidOperationException("current!=null");
            return current.Freq;
        }
    }

    public override int DocID => doc;

    public override int Advance(int target)
    {
        if (Asserts.Enabled && !(target > doc))
            throw new InvalidOperationException("target>doc");
        while (true)
        {
            if (current != null)
            {
                int doc;
                if (target < currentBase)
                {
                    // target was in the previous slice but there was no matching doc after it
                    doc = current.NextDoc();
                }
                else
                {
                    doc = current.Advance(target - currentBase);
                }

                if (doc == NoMoreDocs)
                {
                    current = null;
                }
                else
                {
                    return this.doc = doc + currentBase;
                }
            }
            else if (upto == numSubs - 1)
            {
                return this.doc = NoMoreDocs;
            }
            else
            {
                upto++;
                current = subs[upto].PostingsEnum;
                currentBase = subs[upto].Slice.Start;
            }
        }
    }

    public override int NextDoc()
    {
        while (true)
        {
            if (current == null)
            {
                if (upto == numSubs - 1)
                {
                    return this.doc = NoMoreDocs;
                }
                else
                {
                    upto++;
                    current = subs[upto].PostingsEnum;
                    currentBase = subs[upto].Slice.Start;
                }
            }

            int doc = current.NextDoc();
            if (doc != NoMoreDocs)
            {
                return this.doc = currentBase + doc;
            }
            else
            {
                current = null;
            }
        }
    }

    public override int NextPosition()
    {
        return current.NextPosition();
    }

    public override int StartOffset => current.StartOffset;

    public override int EndOffset => current.EndOffset;

    public override BytesRef GetPayload()
    {
        return current.GetPayload();
    }

    // TODO: implement bulk read more efficiently than super
    /// <summary>
    /// Holds a <see cref="PostingsEnum"/> along with the corresponding <see cref="ReaderSlice"/>.
    /// </summary>
    public sealed class EnumWithSlice
    {
        /// <summary>
        /// <see cref="PostingsEnum"/> for this sub-reader.
        /// </summary>
        public PostingsEnum PostingsEnum;
        /// <summary>
        /// <see cref="ReaderSlice"/> describing how this sub-reader fits into the composite reader.
        /// </summary>
        public ReaderSlice Slice;
        internal EnumWithSlice()
        {
        }

        public override string ToString()
        {
            return Slice.ToString() + ":" + PostingsEnum;
        }
    }

    public override long Cost
    {
        get
        {
            long cost = 0;
            for (int i = 0; i < numSubs; i++)
            {
                cost += subs[i].PostingsEnum.Cost;
            }

            return cost;
        }
    }

    public override string ToString()
    {
        return "MultiDocsAndPositionsEnum(" + Arrays.ToString(Subs) + ")";
    }
}
