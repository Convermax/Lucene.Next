using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Search.Comparators;
public class TermOrdValComparator : FieldComparator<BytesRef>
{
    /* Ords for each slot.
     @lucene.internal */
    internal readonly int[] ords;
    /* Values for each slot.
     @lucene.internal */
    internal readonly BytesRef[] values;
    private readonly BytesRefBuilder[] tempBRs;
    /* Which reader last copied a value into the slot. When
     we compare two slots, we just compare-by-ord if the
     readerGen is the same; else we must compare the
     values (slower).
     @lucene.internal */
    internal readonly int[] readerGen;
    /* Gen of current reader we are on.
     @lucene.internal */
    internal int currentReaderGen = -1;
    private readonly string field;
    private readonly bool reverse;
    private readonly bool sortMissingLast;
    /* Bottom value (same as values[bottomSlot] once
     bottomSlot is set).  Cached for faster compares.
     @lucene.internal */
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
    /// Whether this is the only comparator.
    /// </summary>
    private bool singleSort;
    /// <summary>
    /// Whether this comparator is allowed to skip documents.
    /// </summary>
    private bool canSkipDocuments;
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
        canSkipDocuments = pruning != Pruning.NONE;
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

    public override void DisableSkipping()
    {
        canSkipDocuments = false;
    }

    public override void SetSingleSort()
    {
        singleSort = true;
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
        return DocValues.GetSorted(context.Reader(), field);
    }

    public override LeafFieldComparator GetLeafComparator(LeafReaderContext context)
    {
        currentReaderGen++;
        return new TermOrdValLeafComparator(context, GetSortedDocValues(context, field));
    }

    public override void SetTopValue(BytesRef value)
    {
        // null is fine: it means the last doc of the prior
        // search was missing this value
        topValue = value; // System.out.println("setTopValue " + topValue);
    }

    public override BytesRef Value(int slot)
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

    private class TermOrdValLeafComparator : LeafFieldComparator
    {
        /* Current reader's doc ord/values. */
        internal readonly SortedDocValues termsIndex;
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
        private readonly CompetitiveIterator competitiveIterator;
        private readonly bool dense;
        internal TermOrdValLeafComparator(LeafReaderContext context, SortedDocValues values)
        {
            termsIndex = values;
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
            if (this.pclass.canSkipDocuments == false)
            {
                dense = false;
                enableSkipping = false;
            }
            else
            {
                FieldInfo fieldInfo = context.Reader().GetFieldInfos().FieldInfo(this.pclass.field);
                if (fieldInfo == null)
                {
                    if (termsIndex.GetValueCount() != 0)
                    {
                        throw new InvalidOperationException("Field [" + this.pclass.field + "] cannot be found in field infos");
                    }

                    dense = false;
                    enableSkipping = true;
                }
                else if (fieldInfo.GetIndexOptions() == IndexOptions.NONE)
                {
                    // No terms index
                    dense = false;
                    enableSkipping = false;
                }
                else
                {
                    Terms terms = context.Reader().Terms(this.pclass.field);
                    dense = terms != null && terms.GetDocCount() == context.Reader().MaxDoc();
                    if (dense || this.pclass.topValue != null)
                    {
                        enableSkipping = true;
                    }
                    else if (this.pclass.reverse == this.pclass.sortMissingLast)
                    {
                        // Missing values are always competitive, we can never skip
                        enableSkipping = false;
                    }
                    else
                    {
                        enableSkipping = true;
                    }
                }
            }

            if (enableSkipping)
            {
                competitiveIterator = new CompetitiveIterator(context, this.pclass.field, dense, values.TermsEnum());
            }
            else
            {
                competitiveIterator = null;
            }

            UpdateCompetitiveIterator();
        }

        private int GetOrdForDoc(int doc)
        {
            if (termsIndex.AdvanceExact(doc))
            {
                return termsIndex.OrdValue();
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

        public virtual int CompareBottom(int doc)
        {
            if (!(this.pclass.bottomSlot != -1))
                Debug.Fail("bottomSlot!=-1");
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
                if (!(ord >= 0))
                    Debug.Fail("ord>=0");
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
                    if (!(this.pclass.ords[this.pclass.bottomSlot] == missingOrd))
                        Debug.Fail("ords[bottomSlot]==missingOrd");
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
            if (competitiveIterator == null || this.pclass.hitsThresholdReached == false || this.pclass.bottomSlot == -1)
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
                else
                {
                    // Missing values are still competitive.
                    minOrd = -1;
                }

                if (bottomOrd == missingOrd)
                {
                    // The queue still contains missing values.
                    if (this.pclass.singleSort)
                    {
                        // If there is no tie breaker, we can start ignoring missing values from now on.
                        maxOrd = termsIndex.GetValueCount() - 1;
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
                    maxOrd = this.pclass.singleSort ? bottomOrd - 1 : bottomOrd;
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
                    if (this.pclass.singleSort)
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
                    minOrd = this.pclass.singleSort ? bottomOrd + 1 : bottomOrd;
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
                    maxOrd = termsIndex.GetValueCount() - 1;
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

            if (!(minOrd >= 0))
                Debug.Fail("minOrd>=0");
            if (!(maxOrd < termsIndex.GetValueCount()))
                Debug.Fail("maxOrd<termsIndex.GetValueCount()");
            competitiveIterator.Update(minOrd, maxOrd);
        }

        public virtual DocIdSetIterator CompetitiveIterator()
        {
            return competitiveIterator;
        }

        private readonly TermOrdValComparator pclass;
    }

    private record PostingsEnumAndOrd(PostingsEnum postings, int ord)
    {
    }

    private class CompetitiveIterator : DocIdSetIterator
    {
        private static readonly int MAX_TERMS = 1024;
        private readonly LeafReaderContext context;
        private readonly int maxDoc;
        private readonly string field;
        private readonly bool dense;
        private readonly Org.Apache.Lucene.Index.TermsEnum docValuesTerms;
        private int doc = -1;
        private ArrayDeque<PostingsEnumAndOrd> postings;
        private DocIdSetIterator docsWithField;
        private PriorityQueue<PostingsEnumAndOrd> disjunction;
        internal CompetitiveIterator(LeafReaderContext context, string field, bool dense, Org.Apache.Lucene.Index.TermsEnum docValuesTerms)
        {
            this.context = context;
            this.maxDoc = context.Reader().MaxDoc();
            this.field = field;
            this.dense = dense;
            this.docValuesTerms = docValuesTerms;
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return Advance(DocID() + 1);
        }

        public override int Advance(int target)
        {
            if (target >= maxDoc)
            {
                return doc = NO_MORE_DOCS;
            }
            else if (disjunction == null)
            {
                if (docsWithField != null)
                {
                    // The field is sparse and we're only interested in documents that have a value.
                    if (!(dense == false))
                        Debug.Fail("dense==false");
                    return doc = docsWithField.Advance(target);
                }
                else
                {
                    // We haven't started skipping yet
                    return doc = target;
                }
            }
            else
            {
                PostingsEnumAndOrd top = disjunction.Top();
                if (top == null)
                {
                    // priority queue is empty, none of the remaining documents are competitive
                    return doc = NO_MORE_DOCS;
                }

                while (top.postings.DocID() < target)
                {
                    top.postings.Advance(target);
                    top = disjunction.UpdateTop();
                }

                return doc = top.postings.DocID();
            }
        }

        public override long Cost()
        {
            return context.Reader().MaxDoc();
        }

        /// <summary>
        /// Update this iterator to only match postings whose term has an ordinal between {@code minOrd}
        /// included and {@code maxOrd} included.
        /// </summary>
        private void Update(int minOrd, int maxOrd)
        {
            int maxTerms = Math.Min(MAX_TERMS, IndexSearcher.GetMaxClauseCount());
            int size = Math.Max(0, maxOrd - minOrd + 1);
            if (size > maxTerms)
            {
                if (dense == false && docsWithField == null)
                {
                    docsWithField = this.pclass.GetSortedDocValues(context, field);
                }
            }
            else if (postings == null)
            {
                Init(minOrd, maxOrd);
            }
            else if (size < postings.Count())
            {
                // One or more ords got removed
                if (!(postings.IsEmpty() || postings.GetFirst().ord <= minOrd))
                    Debug.Fail("postings.IsEmpty()||postings.GetFirst().ord<=minOrd");
                while (postings.IsEmpty() == false && postings.GetFirst().ord < minOrd)
                {
                    postings.RemoveFirst();
                }

                if (!(postings.IsEmpty() || postings.GetLast().ord >= maxOrd))
                    Debug.Fail("postings.IsEmpty()||postings.GetLast().ord>=maxOrd");
                while (postings.IsEmpty() == false && postings.GetLast().ord > maxOrd)
                {
                    postings.RemoveLast();
                }

                disjunction.Clear();
                disjunction.AddAll(postings);
            }
        }

        /// <summary>
        /// For the first time, this iterator is allowed to skip documents. It needs to pull {@link
        /// PostingsEnum}s from the terms dictionary of the inverted index and create a priority queue
        /// out of them.
        /// </summary>
        private void Init(int minOrd, int maxOrd)
        {
            int size = Math.Max(0, maxOrd - minOrd + 1);
            postings = new ArrayDeque(size);
            if (size > 0)
            {
                docValuesTerms.SeekExact(minOrd);
                BytesRef minTerm = docValuesTerms.Term();
                Org.Apache.Lucene.Index.TermsEnum terms = context.Reader().Terms(field).GetEnumerator();
                if (terms.SeekExact(minTerm) == false)
                {
                    throw new InvalidOperationException("Term " + minTerm + " exists in doc values but not in the terms index");
                }

                postings.Add(new PostingsEnumAndOrd(terms.Postings(null, PostingsEnum.NONE), minOrd));
                for (int ord = minOrd + 1; ord <= maxOrd; ++ord)
                {
                    BytesRef next = terms.Next();
                    if (next == null)
                    {
                        throw new InvalidOperationException("Terms have more than " + ord + " unique terms while doc values have exactly " + ord + " terms");
                    }

                    if (!(docValuesTerms.SeekExact(next) && docValuesTerms.Ord() == ord))
                        Debug.Fail("docValuesTerms.SeekExact(next)&&docValuesTerms.Ord()==ord");
                    postings.Add(new PostingsEnumAndOrd(terms.Postings(null, PostingsEnum.NONE), ord));
                }
            }

            disjunction = new AnonymousPriorityQueue(size);
            disjunction.AddAll(postings);
        }

        private sealed class AnonymousPriorityQueue : PriorityQueue<PostingsEnumAndOrd>
        {
            protected override bool LessThan(PostingsEnumAndOrd a, PostingsEnumAndOrd b)
            {
                return a.postings.DocID() < b.postings.DocID();
            }
        }

        private readonly TermOrdValComparator pclass;
    }
}
