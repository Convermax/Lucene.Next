using Lucene.Index;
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

namespace Lucene.Search;
public abstract class FieldComparator<T>: FieldComparator
    where T: notnull
{

    /// <summary>
    /// Record the top value, for future calls to {@link LeafFieldComparator#compareTop}. This is only
    /// called for searches that use searchAfter (deep paging), and is called before any calls to
    /// {@link #getLeafComparator(LeafReaderContext)}.
    /// </summary>
    public abstract void SetTopValue(T value);
    /// <summary>
    /// Return the actual value in the slot.
    /// </summary>
    /// <param name = "slot">the value</param>
    /// <returns>value in this slot</returns>
    public abstract T Value(int slot);
    /// <summary>
    /// Returns a negative integer if first is less than second, 0 if they are equal and a positive
    /// integer otherwise. Default impl to assume the type implements Comparable and invoke .compareTo;
    /// be sure to override this method if your FieldComparator's type isn't a Comparable or if your
    /// values may sometimes be null
    /// </summary>
    public virtual int CompareValues(T first, T second)
    {
        if (first == null)
        {
            if (second == null)
            {
                return 0;
            }
            else
            {
                return -1;
            }
        }
        else if (second == null)
        {
            return 1;
        }
        else
        {
            return ((IComparable<T>)(first)).CompareTo(second);
        }
    }

    public override int CompareValues(object first, object second)
    {
        return CompareValues((T)first, (T)second);
    }

    public override void SetTopValue(object value)
    {
        SetTopValue((T)value);
    }
    public override object ObjValue(int slot)
    {
        T value = Value(slot);
        return (object)value;
    }
}
public abstract class FieldComparator
{

    public abstract void SetTopValue(object value);
    public abstract object ObjValue(int slot);
    public abstract int CompareValues(object first, object second);
    /// <summary>
    /// Compare hit at slot1 with hit at slot2.
    /// </summary>
    /// <param name = "slot1">first slot to compare</param>
    /// <param name = "slot2">second slot to compare</param>
    /// <returns>any {@code N < 0 } if  slot2 ' s  value  is  sorted  after  slot1 , any { @ code  N> 0} if the
    ///     slot2's value is sorted before slot1 and {@code 0} if they are equal</returns>
    public abstract int Compare(int slot1, int slot2);
    /// <summary>
    /// Get a per-segment {@link LeafFieldComparator} to collect the given {@link
    /// lucene.index.LeafReaderContext}. All docIDs supplied to this {@link
    /// LeafFieldComparator} are relative to the current reader (you must add docBase if you need to
    /// map it to a top-level docID).
    /// </summary>
    /// <param name = "context">current reader context</param>
    /// <returns>the comparator to use for this segment</returns>
    /// <exception cref = "IOException">if there is a low-level IO error</exception>
    public abstract LeafFieldComparator GetLeafComparator(LeafReaderContext context);

    /// <summary>
    /// Informs the comparator that sort is done on this single field. This is useful to enable some
    /// optimizations for skipping non-competitive documents.
    /// </summary>
    public virtual void SetSingleSort()
    {
    }

    /// <summary>
    /// Informs the comparator that the skipping of documents should be disabled. This function is
    /// called by TopFieldCollector in cases when the skipping functionality should not be applied or
    /// not necessary. An example could be when search sort is a part of the index sort, and can be
    /// already efficiently handled by TopFieldCollector, and doing extra work for skipping in the
    /// comparator is redundant.
    /// </summary>
    public virtual void DisableSkipping()
    {
    }

    /// <summary>
    /// Sorts by descending relevance. NOTE: if you are sorting only by descending relevance and then
    /// secondarily by ascending docID, performance is faster using {@link TopScoreDocCollector}
    /// directly (which {@link IndexSearcher#search(Query, int)} uses when no {@link Sort} is
    /// specified).
    /// </summary>
    public sealed class RelevanceComparator : FieldComparator<float>, LeafFieldComparator
    {
        private readonly float[] scores;
        private float bottom;
        private Scorable scorer;
        private float topValue;
        /// <summary>
        /// Creates a new comparator based on relevance for {@code numHits}.
        /// </summary>
        public RelevanceComparator(int numHits)
        {
            scores = new float[numHits];
        }

        public override int Compare(int slot1, int slot2)
        {
            return FloatUtils.Compare(scores[slot2], scores[slot1]);
        }

        public int CompareBottom(int doc)
        {
            float score = scorer.Score();
            if (!(!float.IsNaN(score)))
                throw new InvalidOperationException("!Float.IsNaN(score)");
            return FloatUtils.Compare(score, bottom);
        }

        public void Copy(int slot, int doc)
        {
            scores[slot] = scorer.Score();
            if (!(!float.IsNaN(scores[slot])))
                throw new InvalidOperationException("!Float.IsNaN(scores[slot])");
        }

        public override LeafFieldComparator GetLeafComparator(LeafReaderContext context)
        {
            return this;
        }

        public void SetBottom(int bottom)
        {
            this.bottom = scores[bottom];
        }

        public override void SetTopValue(float value)
        {
            topValue = value;
        }

        public void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public override float Value(int slot)
        {
            return scores[slot];
        }

        // Override because we sort reverse of natural Float order:
        public override int CompareValues(float first, float second)
        {
            // Reversed intentionally because relevance by default
            // sorts descending:
            return second.CompareTo(first);
        }

        public int CompareTop(int doc)
        {
            float docValue = scorer.Score();
            if (!(!float.IsNaN(docValue)))
                throw new InvalidOperationException("!Float.IsNaN(docValue)");
            return FloatUtils.Compare(docValue, topValue);
        }
    }

    /// <summary>
    /// Sorts by field's natural Term sort order. All comparisons are done using BytesRef.compareTo,
    /// which is slow for medium to large result sets but possibly very fast for very small results
    /// sets.
    /// </summary>
    public class TermValComparator : FieldComparator<BytesRef>, LeafFieldComparator
    {
        private readonly BytesRef[] values;
        private readonly BytesRefBuilder[] tempBRs;
        private BinaryDocValues docTerms;
        private readonly string field;
        private BytesRef bottom;
        private BytesRef topValue;
        private readonly int missingSortCmp;
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public TermValComparator(int numHits, string field, bool sortMissingLast)
        {
            values = new BytesRef[numHits];
            tempBRs = new BytesRefBuilder[numHits];
            this.field = field;
            missingSortCmp = sortMissingLast ? 1 : -1;
        }

        private BytesRef GetValueForDoc(int doc)
        {
            if (docTerms.AdvanceExact(doc))
            {
                return docTerms.BinaryValue();
            }
            else
            {
                return null;
            }
        }

        public override int Compare(int slot1, int slot2)
        {
            BytesRef val1 = values[slot1];
            BytesRef val2 = values[slot2];
            return CompareValues(val1, val2);
        }

        public virtual int CompareBottom(int doc)
        {
            BytesRef comparableBytes = GetValueForDoc(doc);
            return CompareValues(bottom, comparableBytes);
        }

        public virtual void Copy(int slot, int doc)
        {
            BytesRef comparableBytes = GetValueForDoc(doc);
            if (comparableBytes == null)
            {
                values[slot] = null;
            }
            else
            {
                if (tempBRs[slot] == null)
                {
                    tempBRs[slot] = new BytesRefBuilder();
                }

                tempBRs[slot].CopyBytes(comparableBytes);
                values[slot] = tempBRs[slot].Get();
            }
        }

        /// <summary>
        /// Retrieves the BinaryDocValues for the field in this segment
        /// </summary>
        protected virtual BinaryDocValues GetBinaryDocValues(LeafReaderContext context, string field)
        {
            return DocValues.GetBinary(context.Reader(), field);
        }

        public override LeafFieldComparator GetLeafComparator(LeafReaderContext context)
        {
            docTerms = GetBinaryDocValues(context, field);
            return this;
        }

        public virtual void SetBottom(int bottom)
        {
            this.bottom = values[bottom];
        }

        public override void SetTopValue(BytesRef value)
        {
            // null is fine: it means the last doc of the prior
            // search was missing this value
            topValue = value;
        }

        public override BytesRef Value(int slot)
        {
            return values[slot];
        }

        public override int CompareValues(BytesRef val1, BytesRef val2)
        {
            // missing always sorts first:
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

        public virtual int CompareTop(int doc)
        {
            return CompareValues(topValue, GetValueForDoc(doc));
        }

        public virtual void SetScorer(Scorable scorer)
        {
        }
    }
}