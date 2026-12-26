using System.Runtime.CompilerServices;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Packed;

namespace Lucene.Search.Comparators;

/// <summary>
/// Sorts by field's natural Term sort order, using ordinals. This is functionally equivalent to
/// <c>Lucene.Search.FieldComparator.TermValComparator</c>, but it first resolves the
/// string to their relative ordinal positions (using the index returned by <c>Lucene.Index.LeafReader.GetSortedDocValues(string)</c>), and does most comparisons using
/// the ordinals. For medium to large results, this comparator will be much faster than <c>Lucene.Search.FieldComparator.TermValComparator</c>. For very small result sets it may be
/// slower.
/// </summary>
public class TermOrdValComparator : FieldComparator<BytesRef>
{
    /*
     * Ords for each slot.
     * @lucene.internal
     */
    internal readonly int[] ords;
    /*
     * Values for each slot.
     * @lucene.internal
     */
    internal readonly BytesRef[] values;
    private readonly BytesRefBuilder[] tempBRs;
    /*
     * Which reader last copied a value into the slot. When
     * we compare two slots, we just compare-by-ord if the
     * readerGen is the same; else we must compare the
     * values (slower).
     * @lucene.internal
     */
    internal readonly int[] readerGen;
    /*
     * Gen of current reader we are on.
     * @lucene.internal
     */
    internal int currentReaderGen = -1;
    private readonly string field;
    private readonly bool reverse;
    private readonly bool sortMissingLast;
    /*
     * Bottom value (same as values[bottomSlot] once
     * bottomSlot is set).  Cached for faster compares.
     * @lucene.internal
     */
    internal BytesRef bottomValue;
    /* Bottom slot, or -1 if queue isn't full yet */
    internal int bottomSlot = -1;
    /// <summary>
    /// Set by setTopValue.
    /// </summary>
    internal BytesRef topValue;
    /// <summary>
    /// -1 if missing values are sorted first, 1 if they are sorted last
    /// </summary>
    internal readonly int missingSortCmp;
    /// <summary>
    /// How this comparator is allowed to skip documents.
    /// </summary>
    private readonly Pruning pruning;
    /// <summary>
    /// Whether <see cref="SetTopValue"/> has been called, even with a null value.
    /// </summary>
    private bool topValueSet;
    /// <summary>
    /// Whether the collector is done with counting hits so that we can start skipping documents.
    /// </summary>
    private bool hitsThresholdReached = false;
    /// <summary>
    /// Creates this, with control over how missing values are sorted. Pass sortMissingLast=true to put
    /// missing values at the end.
    /// </summary>
    public TermOrdValComparator(int numHits, string field, bool sortMissingLast, bool reverse, Pruning pruning)
    {
        this.pruning = pruning;
        ords = new int[numHits];
        values = new BytesRef[numHits];
        tempBRs = new BytesRefBuilder[numHits];
        readerGen = new int[numHits];
        this.field = field;
        this.reverse = reverse;
        this.sortMissingLast = sortMissingLast;
        if (sortMissingLast)
        {
            missingSortCmp = 1;
        }
        else
        {
            missingSortCmp = -1;
        }
    }

    /// <summary>
    /// Whether there is no tie breaker: this is the only sort field and we are not paging, so
    /// documents that compare equal to the bottom are not competitive.
    /// </summary>
    private bool NoTieBreaker()
    {
        return pruning == Pruning.GreaterThanOrEqualTo && topValueSet == false;
    }

    public override int Compare(int slot1, int slot2)
    {
        if (readerGen[slot1] == readerGen[slot2])
        {
            return ords[slot1] - ords[slot2];
        }

        BytesRef val1 = values[slot1];
        BytesRef val2 = values[slot2];
        if (val1 == null)
        {
            if (val2 == null)
            {
                return 0;
            }

            return missingSortCmp;
        }
        else if (val2 == null)
        {
            return -missingSortCmp;
        }

        return val1.CompareTo(val2);
    }

    /// <summary>
    /// Retrieves the SortedDocValues for the field in this segment
    /// </summary>
    protected virtual SortedDocValues GetSortedDocValues(LeafReaderContext context, string field)
    {
        return DocValues.GetSorted(context.Reader, field);
    }

    public override ILeafFieldComparator GetLeafComparator(LeafReaderContext context)
    {
        currentReaderGen++;
        return new TermOrdValLeafComparator(this, context, GetSortedDocValues(context, field));
    }

    public override void SetTopValue(BytesRef value)
    {
        // null is fine: it means the last doc of the prior
        // search was missing this value
        topValue = value; // System.out.println("setTopValue " + topValue);
        topValueSet = true;
    }

    public override BytesRef GetValue(int slot)
    {
        return values[slot];
    }

    public override int CompareValues(BytesRef val1, BytesRef val2)
    {
        if (val1 == null)
        {
            if (val2 == null)
            {
                return 0;
            }

            return missingSortCmp;
        }
        else if (val2 == null)
        {
            return -missingSortCmp;
        }

        return val1.CompareTo(val2);
    }

    internal class TermOrdValLeafComparator : ILeafFieldComparator, IBlockComparator
    {
        /* Current reader's doc ord/values. */
        internal readonly SortedDocValues termsIndex;
        private readonly DirectBlock.Reader ordsAhead;
        /* True if current bottom slot matches the current reader. */
        internal bool bottomSameReader;
        /* Bottom ord (same as ords[bottomSlot] once bottomSlot is set).  Cached for faster compares. */
        internal int bottomOrd;
        internal readonly bool topSameReader;
        internal readonly int topOrd;
        /// <summary>
        /// Which ordinal to use for a missing value.
        /// </summary>
        internal readonly int missingOrd;
        private CompetitiveState competitiveState;
        private readonly bool dense;
        internal TermOrdValLeafComparator(TermOrdValComparator pclass, LeafReaderContext context, SortedDocValues values)
        {
            this.pclass = pclass;
            termsIndex = values;
            ordsAhead = values.GetOrdsAhead();
            if (this.pclass.sortMissingLast)
            {
                missingOrd = int.MaxValue;
            }
            else
            {
                missingOrd = -1;
            }

            if (this.pclass.topValue != null)
            {
                // Recompute topOrd/SameReader
                int ord = termsIndex.LookupTerm(this.pclass.topValue);
                if (ord >= 0)
                {
                    topSameReader = true;
                    topOrd = ord;
                }
                else
                {
                    topSameReader = false;
                    topOrd = -ord - 2;
                }
            }
            else
            {
                topOrd = missingOrd;
                topSameReader = true;
            }

            if (this.pclass.bottomSlot != -1)
            {
                // Recompute bottomOrd/SameReader
                SetBottom(this.pclass.bottomSlot);
            }

            bool enableSkipping;
            Terms terms = null;
            DocValuesSkipper skipper = null;
            if (this.pclass.pruning == Pruning.None)
            {
                dense = false;
                enableSkipping = false;
            }
            else
            {
                FieldInfo fieldInfo = context.Reader.FieldInfos.GetFieldInfo(this.pclass.field);
                if (fieldInfo == null)
                {
                    if (termsIndex.ValueCount != 0)
                    {
                        throw new InvalidOperationException("Field [" + this.pclass.field + "] cannot be found in field infos");
                    }

                    dense = false;
                    enableSkipping = true;
                }
                else if (fieldInfo.IndexOptions != IndexOptions.None)
                {
                    terms = context.Reader.GetTerms(this.pclass.field);
                    dense = terms != null && terms.DocCount == context.Reader.MaxDoc;
                    enableSkipping = ShouldEnableSkipping(dense);
                }
                else if (fieldInfo.DocValuesSkipIndexType != DocValuesSkipIndexType.None)
                {
                    skipper = context.Reader.GetDocValuesSkipper(this.pclass.field);
                    dense = skipper != null && skipper.DocCount == context.Reader.MaxDoc;
                    enableSkipping = ShouldEnableSkipping(dense);
                }
                else
                {
                    dense = false;
                    enableSkipping = false;
                }
            }

            if (enableSkipping)
            {
                if (terms != null)
                {
                    competitiveState = new PostingsBasedCompetitiveState(context, this.pclass.field, dense, values.GetTermsEnum(), this.pclass);
                }
                else if (skipper != null)
                {
                    competitiveState = new SkipperBasedCompetitiveState(context, skipper);
                }
                else
                {
                    competitiveState = new EmptyCompetitiveState(context);
                }
            }
            else
            {
                competitiveState = null;
            }

            UpdateCompetitiveIterator();
        }

        private bool ShouldEnableSkipping(bool dense)
        {
            if (dense || this.pclass.topValue != null)
            {
                return true;
            }
            else if (this.pclass.reverse == this.pclass.sortMissingLast)
            {
                // Missing values sort best here, so they stay competitive for as long as the queue is not
                // full of them. With no tie breaker they stop competing once it is, so skipping is still
                // worth enabling; updateCompetitiveIterator decides when it can actually start.
                return this.pclass.NoTieBreaker();
            }
            else
            {
                return true;
            }
        }

        private int GetOrdForDoc(int doc)
        {
            if (termsIndex.AdvanceExact(doc))
            {
                return termsIndex.OrdValue;
            }
            else
            {
                return -1;
            }
        }

        public virtual void SetHitsThresholdReached()
        {
            this.pclass.hitsThresholdReached = true;
            UpdateCompetitiveIterator();
        }

        // Mostly the ordinal is in memory already, and with a bottom of the same segment nothing has to be called. HotSpot finds this in Java's code.
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int CompareBottom(int doc)
        {
            return bottomSameReader && ordsAhead != null && ordsAhead.TryGet(doc, out long docOrd) ? bottomOrd - (int)docOrd : CompareBottomSlowly(doc);
        }

        private int[] blockOrds = [];
        private int blockSize;

        bool IBlockComparator.HasBlocks => ordsAhead != null;

        void IBlockComparator.LoadBlock(int[] docs, int size)
        {
            if (blockOrds.Length < size)
            {
                blockOrds = new int[ArrayUtil.Oversize(size, sizeof(int))];
            }

            blockSize = size;
            ordsAhead.Get<int>(docs.AsSpan(0, size), blockOrds);
        }

        int IBlockComparator.NextCompetitive(int i, bool reverse)
        {
            // a bottom from another segment lies between two ordinals of this one: the lower is bottomOrd
            return BlockComparator.NextBeyond(blockOrds.AsSpan(0, blockSize), i, reverse || bottomSameReader ? bottomOrd : bottomOrd + 1, reverse);
        }

        private int CompareBottomSlowly(int doc)
        {
            if (Asserts.Enabled && !(this.pclass.bottomSlot != -1))
                throw new InvalidOperationException("bottomSlot!=-1");
            int docOrd = GetOrdForDoc(doc);
            if (docOrd == -1)
            {
                docOrd = missingOrd;
            }

            if (bottomSameReader)
            {
                // ord is precisely comparable, even in the equal case
                return bottomOrd - docOrd;
            }
            else if (bottomOrd >= docOrd)
            {
                // the equals case always means bottom is > doc
                // (because we set bottomOrd to the lower bound in
                // setBottom):
                return 1;
            }
            else
            {
                return -1;
            }
        }

        public virtual void Copy(int slot, int doc)
        {
            int ord = GetOrdForDoc(doc);
            if (ord == -1)
            {
                ord = missingOrd;
                this.pclass.values[slot] = null;
            }
            else
            {
                if (Asserts.Enabled && !(ord >= 0))
                    throw new InvalidOperationException("ord>=0");
                if (this.pclass.tempBRs[slot] == null)
                {
                    this.pclass.tempBRs[slot] = new BytesRefBuilder();
                }

                this.pclass.tempBRs[slot].CopyBytes(termsIndex.LookupOrd(ord));
                this.pclass.values[slot] = this.pclass.tempBRs[slot].Get();
            }

            this.pclass.ords[slot] = ord;
            this.pclass.readerGen[slot] = this.pclass.currentReaderGen;
        }

        public virtual void SetBottom(int bottom)
        {
            this.pclass.bottomSlot = bottom;
            this.pclass.bottomValue = this.pclass.values[this.pclass.bottomSlot];
            if (this.pclass.currentReaderGen == this.pclass.readerGen[this.pclass.bottomSlot])
            {
                bottomOrd = this.pclass.ords[this.pclass.bottomSlot];
                bottomSameReader = true;
            }
            else
            {
                if (this.pclass.bottomValue == null)
                {
                    // missingOrd is null for all segments
                    if (Asserts.Enabled && !(this.pclass.ords[this.pclass.bottomSlot] == missingOrd))
                        throw new InvalidOperationException("ords[bottomSlot]==missingOrd");
                    bottomOrd = missingOrd;
                    bottomSameReader = true;
                    this.pclass.readerGen[this.pclass.bottomSlot] = this.pclass.currentReaderGen;
                }
                else
                {
                    int ord = termsIndex.LookupTerm(this.pclass.bottomValue);
                    if (ord < 0)
                    {
                        bottomOrd = -ord - 2;
                        bottomSameReader = false;
                    }
                    else
                    {
                        bottomOrd = ord;
                        // exact value match
                        bottomSameReader = true;
                        this.pclass.readerGen[this.pclass.bottomSlot] = this.pclass.currentReaderGen;
                        this.pclass.ords[this.pclass.bottomSlot] = bottomOrd;
                    }
                }
            }

            UpdateCompetitiveIterator();
        }

        public virtual int CompareTop(int doc)
        {
            int ord = GetOrdForDoc(doc);
            if (ord == -1)
            {
                ord = missingOrd;
            }

            if (topSameReader)
            {
                // ord is precisely comparable, even in the equal case
                // System.out.println("compareTop doc=" + doc + " ord=" + ord + " ret=" + (topOrd-ord));
                return topOrd - ord;
            }
            else if (ord <= topOrd)
            {
                // the equals case always means doc is < value
                // (because we set topOrd to the lower bound)
                return 1;
            }
            else
            {
                return -1;
            }
        }

        public virtual void SetScorer(Scorable scorer)
        {
        }

        private void UpdateCompetitiveIterator()
        {
            if (competitiveState == null || this.pclass.hitsThresholdReached == false || this.pclass.bottomSlot == -1)
            {
                return;
            }

            // This logic to figure out min and max ords is quite complex and verbose, can it be made
            // simpler?
            int minOrd;
            int maxOrd;
            if (this.pclass.reverse == false)
            {
                if (this.pclass.topValue != null)
                {
                    if (topSameReader)
                    {
                        minOrd = topOrd;
                    }
                    else
                    {
                        // In the case when the top value doesn't exist in the segment, topOrd is set as the
                        // previous ord, and we are only interested in values that compare strictly greater than
                        // this.
                        minOrd = topOrd + 1;
                    }
                }
                else if (this.pclass.sortMissingLast || dense)
                {
                    minOrd = 0;
                }
                else if (this.pclass.bottomValue == null && this.pclass.NoTieBreaker())
                {
                    // The worst entry in the queue is itself a missing value and there is no tie breaker, so
                    // another missing value can no longer compete: missing values are no longer competitive.
                    // (bottomValue==null is stronger than bottomOrd==missingOrd, which can also be produced
                    // by
                    // a real value that maps before ord 0 in this segment.)
                    minOrd = 0;
                }
                else
                {
                    // Missing values are still competitive.
                    minOrd = -1;
                }

                if (bottomOrd == missingOrd)
                {
                    // The queue still contains missing values.
                    if (this.pclass.NoTieBreaker())
                    {
                        // If there is no tie breaker, we can start ignoring missing values from now on.
                        maxOrd = termsIndex.ValueCount - 1;
                    }
                    else
                    {
                        maxOrd = int.MaxValue;
                    }
                }
                else if (bottomSameReader)
                {
                    // If there is no tie breaker, we can start ignoring values that compare equal to the
                    // current top value too.
                    maxOrd = this.pclass.NoTieBreaker() ? bottomOrd - 1 : bottomOrd;
                }
                else
                {
                    maxOrd = bottomOrd;
                }
            }
            else
            {
                if (bottomOrd == missingOrd)
                {
                    // The queue still contains missing values.
                    if (this.pclass.NoTieBreaker())
                    {
                        // If there is no tie breaker, we can start ignoring missing values from now on.
                        minOrd = 0;
                    }
                    else
                    {
                        minOrd = -1;
                    }
                }
                else if (bottomSameReader)
                {
                    // If there is no tie breaker, we can start ignoring values that compare equal to the
                    // current top value too.
                    minOrd = this.pclass.NoTieBreaker() ? bottomOrd + 1 : bottomOrd;
                }
                else
                {
                    minOrd = bottomOrd + 1;
                }

                if (this.pclass.topValue != null)
                {
                    maxOrd = topOrd;
                }
                else if (this.pclass.sortMissingLast == false || dense)
                {
                    maxOrd = termsIndex.ValueCount - 1;
                }
                else
                {
                    maxOrd = int.MaxValue;
                }
            }

            if (minOrd == -1 || maxOrd == int.MaxValue)
            {
                // Missing values are still competitive, we can't skip yet.
                return;
            }

            if (Asserts.Enabled && !(minOrd >= 0))
                throw new InvalidOperationException("minOrd>=0");
            if (Asserts.Enabled && !(maxOrd < termsIndex.ValueCount))
                throw new InvalidOperationException("maxOrd<termsIndex.GetValueCount()");
            competitiveState.Update(minOrd, maxOrd);
        }

        public virtual DocIdSetIterator GetCompetitiveIterator()
        {
            return competitiveState != null ? competitiveState.iterator : null;
        }

        // package-private for testing
        internal virtual bool IsSkippingDisabled
        {
            get
            {
                // index-based competitive iterators are never disabled
                return competitiveState is SkipperBasedCompetitiveState skipperState && skipperState.state == SkipperBasedCompetitiveState.State.Disabled;
            }
        }

        private readonly TermOrdValComparator pclass;
    }

    private record PostingsEnumAndOrd(PostingsEnum Postings, int Ord)
    {
    }

    internal abstract class CompetitiveState
    {
        internal readonly UpdateableDocIdSetIterator iterator;
        internal CompetitiveState(LeafReaderContext context)
        {
            iterator = new UpdateableDocIdSetIterator();
            iterator.Update(DocIdSetIterator.All(context.Reader.MaxDoc));
        }

        internal abstract void Update(int minOrd, int maxOrd);
    }

    private class EmptyCompetitiveState : CompetitiveState
    {
        internal EmptyCompetitiveState(LeafReaderContext context) : base(context)
        {
        }

        internal override void Update(int minOrd, int maxOrd)
        {
            iterator.Update(DocIdSetIterator.Empty());
        }
    }

    private class PostingsBasedCompetitiveState : CompetitiveState
    {
        private static readonly int MaxTerms = 1024;
        private readonly LeafReaderContext context;
        private readonly string field;
        private readonly bool dense;
        private readonly TermsEnum docValuesTerms;
        private ArrayDeque<PostingsEnumAndOrd> postings;
        private DocIdSetIterator docsWithField;
        private PriorityQueue<PostingsEnumAndOrd> disjunction;
        private readonly DocIdSetIterator disjunctionIterator;
        internal PostingsBasedCompetitiveState(LeafReaderContext context, string field, bool dense, TermsEnum docValuesTerms, TermOrdValComparator pclass) : base(context)
        {
            this.pclass = pclass;
            this.context = context;
            this.field = field;
            this.dense = dense;
            this.docValuesTerms = docValuesTerms;
            this.disjunctionIterator = new AnonymousAbstractDocIdSetIterator(this);
        }

        private sealed class AnonymousAbstractDocIdSetIterator : AbstractDocIdSetIterator
        {
            public override int NextDoc()
            {
                return Advance(doc + 1);
            }

            public override int Advance(int target)
            {
                PostingsEnumAndOrd top = this.pclass.disjunction.Top;
                if (top == null)
                {
                    // priority queue is empty, none of the remaining documents are competitive
                    return doc = NoMoreDocs;
                }

                while (top.Postings.DocID < target)
                {
                    top.Postings.Advance(target);
                    top = this.pclass.disjunction.UpdateTop();
                }

                return this.doc = top.Postings.DocID;
            }

            public override long Cost
            {
                get
                {
                    long cost = 0;
                    foreach (PostingsEnumAndOrd posting in this.pclass.disjunction)
                    {
                        cost += posting.Postings.Cost;
                    }

                    return cost;
                }
            }

            private readonly PostingsBasedCompetitiveState pclass;
            public AnonymousAbstractDocIdSetIterator(PostingsBasedCompetitiveState pclass)
            {
                this.pclass = pclass;
            }
        }

        /// <summary>
        /// Update this iterator to only match postings whose term has an ordinal between <c>minOrd</c>
        /// included and <c>maxOrd</c> included.
        /// </summary>
        internal override void Update(int minOrd, int maxOrd)
        {
            int maxTerms = Math.Min(MaxTerms, IndexSearcher.MaxClauseCount);
            int size = Math.Max(0, maxOrd - minOrd + 1);
            if (size > maxTerms)
            {
                if (dense == false && docsWithField == null)
                {
                    docsWithField = this.pclass.GetSortedDocValues(context, field);
                    iterator.Update(docsWithField);
                }
            }
            else if (postings == null)
            {
                Init(minOrd, maxOrd);
                iterator.Update(disjunctionIterator);
            }
            else if (size < postings.Count)
            {
                // One or more ords got removed
                if (Asserts.Enabled && !(postings.IsEmpty || postings.First.Ord <= minOrd))
                    throw new InvalidOperationException("postings.IsEmpty()||postings.GetFirst().ord<=minOrd");
                while (postings.IsEmpty == false && postings.First.Ord < minOrd)
                {
                    postings.RemoveFirst();
                }

                if (Asserts.Enabled && !(postings.IsEmpty || postings.Last.Ord >= maxOrd))
                    throw new InvalidOperationException("postings.IsEmpty()||postings.GetLast().ord>=maxOrd");
                while (postings.IsEmpty == false && postings.Last.Ord > maxOrd)
                {
                    postings.RemoveLast();
                }

                disjunction.Clear();
                disjunction.AddAll(postings);
            }
        }

        /// <summary>
        /// For the first time, this iterator is allowed to skip documents. It needs to pull <see cref="PostingsEnum"/>s from the terms dictionary of the inverted index and create a priority queue
        /// out of them.
        /// </summary>
        private void Init(int minOrd, int maxOrd)
        {
            int size = Math.Max(0, maxOrd - minOrd + 1);
            postings = new ArrayDeque<PostingsEnumAndOrd>(size);
            if (size > 0)
            {
                docValuesTerms.SeekExact(minOrd);
                BytesRef minTerm = docValuesTerms.Term;
                TermsEnum terms = context.Reader.GetTerms(field).GetIterator();
                if (terms.SeekExact(minTerm) == false)
                {
                    throw new InvalidOperationException("Term " + minTerm + " exists in doc values but not in the terms index");
                }

                postings.Add(new PostingsEnumAndOrd(terms.GetPostings(null, PostingsEnum.None), minOrd));
                for (int ord = minOrd + 1; ord <= maxOrd; ++ord)
                {
                    BytesRef next = terms.Next();
                    if (next == null)
                    {
                        throw new InvalidOperationException("Terms have more than " + ord + " unique terms while doc values have exactly " + ord + " terms");
                    }

                    if (Asserts.Enabled && !(docValuesTerms.SeekExact(next) && docValuesTerms.Ord == ord))
                        throw new InvalidOperationException("docValuesTerms.SeekExact(next)&&docValuesTerms.Ord()==ord");
                    postings.Add(new PostingsEnumAndOrd(terms.GetPostings(null, PostingsEnum.None), ord));
                }
            }

            disjunction = PriorityQueue<PostingsEnumAndOrd>.UsingLessThan<PostingsEnumAndOrd>(size, (a, b) => a.Postings.DocID < b.Postings.DocID);
            disjunction.AddAll(postings);
        }

        private readonly TermOrdValComparator pclass;
    }

    internal class SkipperBasedCompetitiveState : CompetitiveState
    {
        private static readonly int WarmupBoundaryCrossings = 16;
        internal enum State
        {
            Warming,
            Active,
            Disabled
        }

        private readonly DocValuesSkipper skipper;
        private readonly int maxDoc;
        private int prevMinOrd = int.MinValue;
        private int prevMaxOrd = int.MinValue;
        internal State state = State.Warming;
        internal SkipperBasedCompetitiveState(LeafReaderContext context, DocValuesSkipper skipper) : base(context)
        {
            this.skipper = skipper;
            this.maxDoc = context.Reader.MaxDoc;
            this.iterator.Update(DocIdSetIterator.All(maxDoc));
        }

        internal override void Update(int minOrd, int maxOrd)
        {
            if (state == State.Disabled)
            {
                return;
            }

            if (minOrd == prevMinOrd && maxOrd == prevMaxOrd)
            {
                return;
            }

            prevMinOrd = minOrd;
            prevMaxOrd = maxOrd;
            iterator.Update(new AdaptiveSkipIterator(new SkipBlockRangeIterator(skipper, minOrd, maxOrd), this));
        }

        /// <summary>
        /// Wraps a <see cref="Lucene.Search.SkipBlockRangeIterator"/> and monitors whether skipping is effective. Tracks
        /// block boundary crossings using the skipper's level-0 block end so that within-block advances
        /// (which always return target) do not dilute the signal. After <see cref="WarmupBoundaryCrossings"/> boundary crossings with no effective skip observed, the wrapper
        /// disables itself and becomes a trivial pass-through iterator. If any boundary crossing
        /// produces an effective skip, the wrapper stops monitoring and continues using the skip
        /// iterator permanently.
        /// </summary>
        private class AdaptiveSkipIterator : AbstractDocIdSetIterator
        {
            private readonly SkipBlockRangeIterator @in;
            private int blockEndDoc = -1;
            private int boundaryCrossings;
            internal AdaptiveSkipIterator(SkipBlockRangeIterator @in, SkipperBasedCompetitiveState pclass)
            {
                this.pclass = pclass;
                this.@in = @in;
            }

            public override int NextDoc()
            {
                return Advance(doc + 1);
            }

            public override int Advance(int target)
            {
                return doc = this.pclass.state switch
                {
                    State.Disabled => target,
                    State.Active => @in.Advance(target),
                    State.Warming => ((Func<int>)(() =>
                    {
                        int result = @in.Advance(target);
                        if (target > blockEndDoc)
                        {
                            blockEndDoc = this.pclass.skipper.GetMaxDocID(0);
                            boundaryCrossings++;
                            if (result > target)
                            {
                                // skipping has happened, so switch to permanently active skipping
                                this.pclass.state = State.Active;
                            }
                            else if (boundaryCrossings >= WarmupBoundaryCrossings)
                            {
                                // we've crossed a number of block boundaries without any skipping
                                // happening, so it's not helping.  Switch to no skipping to avoid
                                // overhead.
                                this.pclass.state = State.Disabled;
                                this.pclass.iterator.Update(DocIdSetIterator.All(this.pclass.maxDoc));
                            }
                        }

                        return result;
                    }))()
                };
            }

            public override long Cost => @in.Cost;

            public override int DocIDRunEnd
            {
                get
                {
                    if (this.pclass.state == State.Disabled)
                    {
                        return NoMoreDocs;
                    }

                    return @in.DocIDRunEnd;
                }
            }

            public override void IntoBitSet(int upTo, FixedBitSet bitSet, int offset)
            {
                if (this.pclass.state == State.Disabled)
                {
                    bitSet.Set(doc - offset, upTo - offset);
                    doc = upTo;
                    return;
                }

                @in.IntoBitSet(upTo, bitSet, offset);
                doc = @in.DocID;
            }

            private readonly SkipperBasedCompetitiveState pclass;
        }
    }
}
