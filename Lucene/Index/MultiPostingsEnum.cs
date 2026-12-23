using Lucene.Util;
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

namespace Lucene.Index;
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
    /// <param name = "parent">The {@link MultiTermsEnum} that created us.</param>
    /// <param name = "subReaderCount">How many sub-readers are being merged.</param>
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
    /// Returns {@code true} if this instance can be reused by the provided {@link MultiTermsEnum}.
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
            this.subs[i].postingsEnum = subs[i].postingsEnum;
            this.subs[i].slice = subs[i].slice;
        }

        upto = -1;
        doc = -1;
        current = null;
        return this;
    }

    /// <summary>
    /// How many sub-readers we are merging.
    /// </summary>
    /// <remarks>@see#getSubs</remarks>
    public int GetNumSubs()
    {
        return numSubs;
    }

    /// <summary>
    /// Returns sub-readers we are merging.
    /// </summary>
    public EnumWithSlice[] GetSubs()
    {
        return subs;
    }

    public override int Freq()
    {
        if (Asserts.Enabled && !(current != null))
            throw new InvalidOperationException("current!=null");
        return current.Freq();
    }

    public override int DocID()
    {
        return doc;
    }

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

                if (doc == NO_MORE_DOCS)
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
                return this.doc = NO_MORE_DOCS;
            }
            else
            {
                upto++;
                current = subs[upto].postingsEnum;
                currentBase = subs[upto].slice.start;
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
                    return this.doc = NO_MORE_DOCS;
                }
                else
                {
                    upto++;
                    current = subs[upto].postingsEnum;
                    currentBase = subs[upto].slice.start;
                }
            }

            int doc = current.NextDoc();
            if (doc != NO_MORE_DOCS)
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

    public override int StartOffset()
    {
        return current.StartOffset();
    }

    public override int EndOffset()
    {
        return current.EndOffset();
    }

    public override BytesRef GetPayload()
    {
        return current.GetPayload();
    }

    // TODO: implement bulk read more efficiently than super
    /// <summary>
    /// Holds a {@link PostingsEnum} along with the corresponding {@link ReaderSlice}.
    /// </summary>
    public sealed class EnumWithSlice
    {
        /// <summary>
        /// {@link PostingsEnum} for this sub-reader.
        /// </summary>
        public PostingsEnum postingsEnum;
        /// <summary>
        /// {@link ReaderSlice} describing how this sub-reader fits into the composite reader.
        /// </summary>
        public ReaderSlice slice;
        internal EnumWithSlice()
        {
        }

        public override string ToString()
        {
            return slice.ToString() + ":" + postingsEnum;
        }
    }

    public override long Cost()
    {
        long cost = 0;
        for (int i = 0; i < numSubs; i++)
        {
            cost += subs[i].postingsEnum.Cost();
        }

        return cost;
    }

    public override string ToString()
    {
        return "MultiDocsAndPositionsEnum(" + DummyArrays.ToString(GetSubs()) + ")";
    }
}