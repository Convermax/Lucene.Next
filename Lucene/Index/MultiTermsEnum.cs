using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Exposes <see cref="TermsEnum"/> API, merged from <see cref="TermsEnum"/> API of sub-segments. This does a
/// merge sort, by term text, of the sub-readers.
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class MultiTermsEnum : BaseTermsEnum
{
    private readonly TermMergeQueue queue;
    // all of our subs (one per sub-reader)
    private readonly TermsEnumWithSlice[] subs;
    // current subs that have at least one term for this field
    private readonly TermsEnumWithSlice[] currentSubs;
    private readonly TermsEnumWithSlice[] top;
    private readonly MultiPostingsEnum.EnumWithSlice[] subDocs;
    private BytesRef lastSeek;
    private bool lastSeekExact;
    private readonly BytesRefBuilder lastSeekScratch = new BytesRefBuilder();
    private int numTop;
    private int numSubs;
    private BytesRef current;
    /// <summary>
    /// Returns how many sub-reader slices contain the current term. See <c>GetMatchArray</c>.
    /// </summary>
    public int MatchCount => numTop;

    /// <summary>
    /// Returns sub-reader slices positioned to the current term.
    /// </summary>
    internal TermsEnumWithSlice[] MatchArray => top;

    /// <summary>
    /// Sole constructor.
    /// </summary>
    /// <param name = "slices">Which sub-reader slices we should merge.</param>
    public MultiTermsEnum(ReaderSlice[] slices)
    {
        queue = new TermMergeQueue(slices.Length);
        top = new TermsEnumWithSlice[slices.Length];
        subs = new TermsEnumWithSlice[slices.Length];
        subDocs = new MultiPostingsEnum.EnumWithSlice[slices.Length];
        for (int i = 0; i < slices.Length; i++)
        {
            subs[i] = new TermsEnumWithSlice(i, slices[i]);
            subDocs[i] = new MultiPostingsEnum.EnumWithSlice();
            subDocs[i].Slice = slices[i];
        }

        currentSubs = new TermsEnumWithSlice[slices.Length];
    }

    public override BytesRef Term => current;

    /// <summary>
    /// The terms array must be newly created TermsEnum, ie <see cref="TermsEnum.Next"/> has not yet been
    /// called.
    /// </summary>
    internal TermsEnum Reset(TermsEnumIndex[] termsEnumsIndex)
    {
        if (Asserts.Enabled && !(termsEnumsIndex.Length <= top.Length))
            throw new InvalidOperationException("termsEnumsIndex.length<=top.length");
        numSubs = 0;
        numTop = 0;
        queue.Clear();
        for (int i = 0; i < termsEnumsIndex.Length; i++)
        {
            TermsEnumIndex termsEnumIndex = termsEnumsIndex[i];
            if (Asserts.Enabled && !(termsEnumIndex != null))
                throw new InvalidOperationException("termsEnumIndex!=null");
            BytesRef term = termsEnumIndex.Next();
            if (term != null)
            {
                TermsEnumWithSlice entry = subs[termsEnumIndex.subIndex];
                entry.Reset(termsEnumIndex);
                queue.Add(entry);
                currentSubs[numSubs++] = entry;
            }
            else
            {
            }
        }

        if (queue.Count == 0)
        {
            return TermsEnum.Empty;
        }
        else
        {
            return this;
        }
    }

    public override bool SeekExact(BytesRef term)
    {
        queue.Clear();
        numTop = 0;
        bool seekOpt = false;
        if (lastSeek != null && lastSeek.CompareTo(term) <= 0)
        {
            seekOpt = true;
        }

        lastSeek = null;
        lastSeekExact = true;
        for (int i = 0; i < numSubs; i++)
        {
            bool status;
            // LUCENE-2130: if we had just seek'd already, prior
            // to this seek, and the new seek term is after the
            // previous one, don't try to re-seek this sub if its
            // current term is already beyond this new seek term.
            // Doing so is a waste because this sub will simply
            // seek to the same spot.
            if (seekOpt)
            {
                BytesRef curTerm = currentSubs[i].Term;
                if (curTerm != null)
                {
                    int cmp = term.CompareTo(curTerm);
                    if (cmp == 0)
                    {
                        status = true;
                    }
                    else if (cmp < 0)
                    {
                        status = false;
                    }
                    else
                    {
                        status = currentSubs[i].SeekExact(term);
                    }
                }
                else
                {
                    status = false;
                }
            }
            else
            {
                status = currentSubs[i].SeekExact(term);
            }

            if (status)
            {
                top[numTop++] = currentSubs[i];
                current = currentSubs[i].Term;
                if (Asserts.Enabled && !term.Equals(currentSubs[i].Term))
                    throw new InvalidOperationException("term.Equals(currentSubs[i].Term())");
            }
        }

        // if at least one sub had exact match to the requested
        // term then we found match
        return numTop > 0;
    }

    public override TermsEnum.SeekStatus SeekCeil(BytesRef term)
    {
        queue.Clear();
        numTop = 0;
        lastSeekExact = false;
        bool seekOpt = false;
        if (lastSeek != null && lastSeek.CompareTo(term) <= 0)
        {
            seekOpt = true;
        }

        lastSeekScratch.CopyBytes(term);
        lastSeek = lastSeekScratch.Get();
        for (int i = 0; i < numSubs; i++)
        {
            TermsEnum.SeekStatus status;
            // LUCENE-2130: if we had just seek'd already, prior
            // to this seek, and the new seek term is after the
            // previous one, don't try to re-seek this sub if its
            // current term is already beyond this new seek term.
            // Doing so is a waste because this sub will simply
            // seek to the same spot.
            if (seekOpt)
            {
                BytesRef curTerm = currentSubs[i].Term;
                if (curTerm != null)
                {
                    int cmp = term.CompareTo(curTerm);
                    if (cmp == 0)
                    {
                        status = SeekStatus.Found;
                    }
                    else if (cmp < 0)
                    {
                        status = SeekStatus.NotFound;
                    }
                    else
                    {
                        status = currentSubs[i].SeekCeil(term);
                    }
                }
                else
                {
                    status = SeekStatus.End;
                }
            }
            else
            {
                status = currentSubs[i].SeekCeil(term);
            }

            if (status == SeekStatus.Found)
            {
                top[numTop++] = currentSubs[i];
                current = currentSubs[i].Term;
                queue.Add(currentSubs[i]);
            }
            else
            {
                if (status == SeekStatus.NotFound)
                {
                    if (Asserts.Enabled && !(currentSubs[i].Term != null))
                        throw new InvalidOperationException("currentSubs[i].Term()!=null");
                    queue.Add(currentSubs[i]);
                }
                else
                {
                    if (Asserts.Enabled && !(status == SeekStatus.End))
                        throw new InvalidOperationException("status==SeekStatus.END");
                }
            }
        }

        if (numTop > 0)
        {
            // at least one sub had exact match to the requested term
            return SeekStatus.Found;
        }
        else if (queue.Count > 0)
        {
            // no sub had exact match, but at least one sub found
            // a term after the requested term -- advance to that
            // next term:
            PullTop();
            return SeekStatus.NotFound;
        }
        else
        {
            return SeekStatus.End;
        }
    }

    public override void SeekExact(long ord)
    {
        throw new NotSupportedException();
    }

    public override long Ord
    {
        get
        {
            throw new NotSupportedException();
        }
    }

    private void PullTop()
    {
        // extract all subs from the queue that have the same
        // top term
        if (Asserts.Enabled && !(numTop == 0))
            throw new InvalidOperationException("numTop==0");
        numTop = queue.FillTop(top);
        current = top[0].Term;
    }

    private void PushTop()
    {
        // call next() on each top, and reorder queue
        for (int i = 0; i < numTop; i++)
        {
            TermsEnumWithSlice top = queue.Top;
            if (top.Next() == null)
            {
                queue.Pop();
            }
            else
            {
                queue.UpdateTop();
            }
        }

        numTop = 0;
    }

    public override BytesRef Next()
    {
        if (lastSeekExact)
        {
            // Must seekCeil at this point, so those subs that
            // didn't have the term can find the following term.
            // NOTE: we could save some CPU by only seekCeil the
            // subs that didn't match the last exact seek... but
            // most impls short-circuit if you seekCeil to term
            // they are already on.
            TermsEnum.SeekStatus status = SeekCeil(current);
            if (Asserts.Enabled && !(status == SeekStatus.Found))
                throw new InvalidOperationException("status==SeekStatus.FOUND");
            lastSeekExact = false;
        }

        lastSeek = null;
        // restore queue
        PushTop();
        // gather equal top fields
        if (queue.Count > 0)
        {
            // TODO: we could maybe defer this somewhat costly operation until one of the APIs that
            // needs to see the top is invoked (docFreq, postings, etc.)
            PullTop();
        }
        else
        {
            current = null;
        }

        return current;
    }

    public override int DocFreq
    {
        get
        {
            int sum = 0;
            for (int i = 0; i < numTop; i++)
            {
                sum += top[i].termsEnum.DocFreq;
            }

            return sum;
        }
    }

    public override long TotalTermFreq
    {
        get
        {
            long sum = 0;
            for (int i = 0; i < numTop; i++)
            {
                long v = top[i].termsEnum.TotalTermFreq;
                if (Asserts.Enabled && !(v != -1))
                    throw new InvalidOperationException("v!=-1");
                sum += v;
            }

            return sum;
        }
    }

    public override PostingsEnum GetPostings(PostingsEnum reuse, int flags)
    {
        MultiPostingsEnum docsEnum;
        // Can only reuse if incoming enum is also a MultiDocsEnum
        if (reuse != null && reuse is MultiPostingsEnum mpe)
        {
            docsEnum = mpe;
            // ... and was previously created w/ this MultiTermsEnum:
            if (!docsEnum.CanReuse(this))
            {
                docsEnum = new MultiPostingsEnum(this, subs.Length);
            }
        }
        else
        {
            docsEnum = new MultiPostingsEnum(this, subs.Length);
        }

        int upto = 0;
        ArrayUtil.TimSort(top, 0, numTop, WrapperUtils.Create<TermsEnumWithSlice>((o1, o2) => o1.subIndex - o2.subIndex));
        for (int i = 0; i < numTop; i++)
        {
            TermsEnumWithSlice entry = top[i];
            if (Asserts.Enabled && !(entry.subIndex < docsEnum.subPostingsEnums.Length))
                throw new InvalidOperationException(entry.subIndex + " vs " + docsEnum.subPostingsEnums.Length + "; " + subs.Length);
            PostingsEnum subPostingsEnum = entry.termsEnum.GetPostings(docsEnum.subPostingsEnums[entry.subIndex], flags);
            if (Asserts.Enabled && !(subPostingsEnum != null))
                throw new InvalidOperationException("subPostingsEnum!=null");
            docsEnum.subPostingsEnums[entry.subIndex] = subPostingsEnum;
            subDocs[upto].PostingsEnum = subPostingsEnum;
            subDocs[upto].Slice = entry.subSlice;
            upto++;
        }

        return docsEnum.Reset(subDocs, upto);
    }

    public override ImpactsEnum GetImpacts(int flags)
    {
        // implemented to not fail CheckIndex, but you shouldn't be using impacts on a slow reader
        return new SlowImpactsEnum(GetPostings(null, flags));
    }

    internal sealed class TermsEnumWithSlice : TermsEnumIndex
    {
        internal readonly ReaderSlice subSlice;
        public TermsEnumWithSlice(int index, ReaderSlice subSlice) : base(null, index)
        {
            this.subSlice = subSlice;
            if (Asserts.Enabled && !(subSlice.Length >= 0))
                throw new InvalidOperationException("length=" + subSlice.Length);
        }

        public override string ToString()
        {
            return subSlice.ToString() + ":" + base.ToString();
        }
    }

    private sealed class TermMergeQueue : PriorityQueue<TermsEnumWithSlice>
    {
        internal readonly int[] stack;
        internal TermMergeQueue(int size) : base(size, (a, b) => a.CompareTermTo(b) < 0)
        {
            this.stack = new int[size];
        }

        /// <summary>
        /// Add the <c>Top</c> slice as well as all slices that are positioned on the same term to
        /// <c>tops</c> and return how many of them there are.
        /// </summary>
        internal int FillTop(TermsEnumWithSlice[] tops)
        {
            int size = Count;
            if (size == 0)
            {
                return 0;
            }

            tops[0] = Top;
            int numTop = 1;
            stack[0] = 1;
            int stackLen = 1;
            while (stackLen != 0)
            {
                int index = stack[--stackLen];
                int leftChild = index << 1;
                for (int child = leftChild, end = Math.Min(size, leftChild + 1); child <= end; ++child)
                {
                    TermsEnumWithSlice te = (TermsEnumWithSlice)HeapArray[child];
                    if (te.CompareTermTo(tops[0]) == 0)
                    {
                        tops[numTop++] = te;
                        stack[stackLen++] = child;
                    }
                }
            }

            return numTop;
        }
    }

    public override string ToString()
    {
        return "MultiTermsEnum(" + Arrays.ToString(subs) + ")";
    }
}
