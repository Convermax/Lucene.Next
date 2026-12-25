using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search;

/// <summary>
/// <para>
/// Expert: a FieldComparator compares hits so as to determine their sort order when collecting the
/// top results with <see cref="TopFieldCollector"/>. The concrete public FieldComparator classes here
/// correspond to the SortField types.
/// </para>
/// <para>
/// The document IDs passed to these methods must only move forwards, since they are using doc
/// values iterators to retrieve sort values.
/// </para>
/// <para>
/// This API is designed to achieve high performance sorting, by exposing a tight interaction with
/// <c>FieldValueHitQueue</c> as it visits hits. Whenever a hit is competitive, it's enrolled into a
/// virtual slot, which is an int ranging from 0 to numHits-1. Segment transitions are handled by
/// creating a dedicated per-segment <see cref="ILeafFieldComparator"/> which also needs to interact with
/// the <c>FieldValueHitQueue</c> but can optimize based on the segment to collect.
/// </para>
/// <para>
/// The following functions need to be implemented
/// </para>
/// <list type="bullet">
/// <item><description><c>Compare</c> Compare a hit at 'slot a' with hit 'slot b'.</description></item>
/// <item><description><c>SetTopValue</c> This method is called by <see cref="TopFieldCollector"/> to notify the
///       FieldComparator of the top most value, which is used by future calls to <c>LeafFieldComparator.CompareTop</c>.</description></item>
/// <item><description><c>GetLeafComparator(Lucene.Index.LeafReaderContext)</c> Invoked when the
///       search is switching to the next segment. You may need to update internal state of the
///       comparator, for example retrieving new values from DocValues.</description></item>
/// <item><description><c>Value</c> Return the sort value stored in the specified slot. This is only called at
///       the end of the search, in order to populate <c>FieldDoc.Fields</c> when returning the top
///       results.</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="ILeafFieldComparator"/>
public abstract class FieldComparator<T> : FieldComparator
    where T : notnull
{
    /// <summary>
    /// Record the top value, for future calls to <c>LeafFieldComparator.CompareTop</c>. This is only
    /// called for searches that use searchAfter (deep paging), and is called before any calls to
    /// <c>GetLeafComparator(LeafReaderContext)</c>.
    /// </summary>
    public abstract void SetTopValue(T value);
    /// <summary>
    /// Return the actual value in the slot.
    /// </summary>
    /// <param name = "slot">the value</param>
    /// <returns>value in this slot</returns>
    public abstract T GetValue(int slot);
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
            // To Java -0 is less than 0 and NaN is the greatest number, .NET takes the zeros for equal and NaN for the least.
            return (first, second) switch
            {
                (double a, double b) => DoubleUtils.Compare(a, b),
                (float a, float b) => FloatUtils.Compare(a, b),
                _ => ((IComparable<T>)first).CompareTo(second)
            };
        }
    }

    /// <summary>
    /// Returns a negative integer if first is less than second, 0 if they are equal and a positive
    /// integer otherwise. Default impl to assume the type implements Comparable and invoke .compareTo;
    /// be sure to override this method if your FieldComparator's type isn't a Comparable or if your
    /// values may sometimes be null
    /// </summary>
    public override int CompareValues(object first, object second)
    {
        return CompareValues((T)first, (T)second);
    }

    /// <summary>
    /// Record the top value, for future calls to <c>LeafFieldComparator.CompareTop</c>. This is only
    /// called for searches that use searchAfter (deep paging), and is called before any calls to
    /// <c>GetLeafComparator(LeafReaderContext)</c>.
    /// </summary>
    public override void SetTopValue(object value)
    {
        SetTopValue((T)value);
    }

    public override object GetObjectValue(int slot)
    {
        T value = GetValue(slot);
        return (object)value;
    }
}

/// <summary>
/// <para>
/// Expert: a FieldComparator compares hits so as to determine their sort order when collecting the
/// top results with <see cref="TopFieldCollector"/>. The concrete public FieldComparator classes here
/// correspond to the SortField types.
/// </para>
/// <para>
/// The document IDs passed to these methods must only move forwards, since they are using doc
/// values iterators to retrieve sort values.
/// </para>
/// <para>
/// This API is designed to achieve high performance sorting, by exposing a tight interaction with
/// <c>FieldValueHitQueue</c> as it visits hits. Whenever a hit is competitive, it's enrolled into a
/// virtual slot, which is an int ranging from 0 to numHits-1. Segment transitions are handled by
/// creating a dedicated per-segment <see cref="ILeafFieldComparator"/> which also needs to interact with
/// the <c>FieldValueHitQueue</c> but can optimize based on the segment to collect.
/// </para>
/// <para>
/// The following functions need to be implemented
/// </para>
/// <list type="bullet">
/// <item><description><see cref="Compare"/> Compare a hit at 'slot a' with hit 'slot b'.</description></item>
/// <item><description><c>SetTopValue(T)</c> This method is called by <see cref="TopFieldCollector"/> to notify the
///       FieldComparator of the top most value, which is used by future calls to <c>LeafFieldComparator.CompareTop</c>.</description></item>
/// <item><description><see cref="GetLeafComparator(LeafReaderContext)"/> Invoked when the
///       search is switching to the next segment. You may need to update internal state of the
///       comparator, for example retrieving new values from DocValues.</description></item>
/// <item><description><c>Value</c> Return the sort value stored in the specified slot. This is only called at
///       the end of the search, in order to populate <c>FieldDoc.Fields</c> when returning the top
///       results.</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
/// <seealso cref="ILeafFieldComparator"/>
public abstract class FieldComparator
{
    /// <summary>
    /// Record the top value, for future calls to <c>LeafFieldComparator.CompareTop</c>. This is only
    /// called for searches that use searchAfter (deep paging), and is called before any calls to
    /// <see cref="GetLeafComparator(LeafReaderContext)"/>.
    /// </summary>
    public abstract void SetTopValue(object value);
    public abstract object GetObjectValue(int slot);
    /// <summary>
    /// Returns a negative integer if first is less than second, 0 if they are equal and a positive
    /// integer otherwise. Default impl to assume the type implements Comparable and invoke .compareTo;
    /// be sure to override this method if your FieldComparator's type isn't a Comparable or if your
    /// values may sometimes be null
    /// </summary>
    public abstract int CompareValues(object first, object second);
    /// <summary>
    /// Compare hit at slot1 with hit at slot2.
    /// </summary>
    /// <param name="slot1">first slot to compare</param>
    /// <param name="slot2">second slot to compare</param>
    /// <returns>any <c>N &lt; 0</c> if slot2's value is sorted after slot1, any <c>N &gt; 0</c> if the
    ///     slot2's value is sorted before slot1 and <c>0</c> if they are equal</returns>
    public abstract int Compare(int slot1, int slot2);
    /// <summary>
    /// Get a per-segment <see cref="ILeafFieldComparator"/> to collect the given <c>lucene.index.LeafReaderContext</c>. All docIDs supplied to this <see cref="ILeafFieldComparator"/> are relative to the current reader (you must add docBase if you need to
    /// map it to a top-level docID).
    /// </summary>
    /// <param name="context">current reader context</param>
    /// <returns>the comparator to use for this segment</returns>
    /// <exception cref="IOException">if there is a low-level IO error</exception>
    public abstract ILeafFieldComparator GetLeafComparator(LeafReaderContext context);

    /// <summary>
    /// Sorts by descending relevance. NOTE: if you are sorting only by descending relevance and then
    /// secondarily by ascending docID, performance is faster using <see cref="TopScoreDocCollector"/>
    /// directly (which <see cref="IndexSearcher.Search(Query, int)"/> uses when no <see cref="Sort"/> is
    /// specified).
    /// </summary>
    public sealed class RelevanceComparator : FieldComparator<float>, ILeafFieldComparator
    {
        private readonly float[] scores;
        private float bottom;
        private Scorable scorer;
        private float topValue;
        /// <summary>
        /// Creates a new comparator based on relevance for <c>numHits</c>.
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
            if (Asserts.Enabled && !(!float.IsNaN(score)))
                throw new InvalidOperationException("!Float.IsNaN(score)");
            return FloatUtils.Compare(score, bottom);
        }

        public void Copy(int slot, int doc)
        {
            scores[slot] = scorer.Score();
            if (Asserts.Enabled && !(!float.IsNaN(scores[slot])))
                throw new InvalidOperationException("!Float.IsNaN(scores[slot])");
        }

        public override ILeafFieldComparator GetLeafComparator(LeafReaderContext context)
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

        public override float GetValue(int slot)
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
            if (Asserts.Enabled && !(!float.IsNaN(docValue)))
                throw new InvalidOperationException("!Float.IsNaN(docValue)");
            return FloatUtils.Compare(docValue, topValue);
        }
    }

    /// <summary>
    /// Sorts by field's natural Term sort order. All comparisons are done using BytesRef.compareTo,
    /// which is slow for medium to large result sets but possibly very fast for very small results
    /// sets.
    /// </summary>
    public class TermValComparator : FieldComparator<BytesRef>, ILeafFieldComparator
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
                return docTerms.BinaryValue;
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
            return DocValues.GetBinary(context.Reader, field);
        }

        public override ILeafFieldComparator GetLeafComparator(LeafReaderContext context)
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

        public override BytesRef GetValue(int slot)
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
