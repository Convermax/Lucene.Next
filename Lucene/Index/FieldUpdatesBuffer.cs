using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// This class efficiently buffers numeric and binary field updates and stores terms, values and
/// metadata in a memory efficient way without creating large amounts of objects. Update terms are
/// stored without de-duplicating the update term. In general we try to optimize for several
/// use-cases. For instance we try to use constant space for update terms field since the common case
/// always updates on the same field. Also for docUpTo we try to optimize for the case when updates
/// should be applied to all docs ie. docUpTo=Integer.MaxValue. In other cases each update will
/// likely have a different docUpTo. Along the same lines this impl optimizes the case when all
/// updates have a value. Lastly, if all updates share the same value for a numeric field we only
/// store the value once.
/// </summary>
internal sealed class FieldUpdatesBuffer
{
    private static readonly long SelfShallowSize = RamUsageEstimator.ShallowSizeOfInstance(typeof(FieldUpdatesBuffer));
    private static readonly long StringShallowSize = RamUsageEstimator.ShallowSizeOfInstance(typeof(string));
    private readonly Counter bytesUsed;
    private int numUpdates = 1;
    // we use a very simple approach and store the update term values without de-duplication
    // which is also not a common case to keep updating the same value more than once...
    // we might pay a higher price in terms of memory in certain cases but will gain
    // on CPU for those. We also use a stable sort to sort in order to apply the terms in order
    // since by definition we store them in order.
    private readonly BytesRefArray termValues;
    private BytesRefArray.SortState termSortState;
    // this will be null if we are buffering numerics
    private readonly BytesRefArray byteValues;
    private int[] docsUpTo;
    // this will be null if we are buffering binaries
    private long[] numericValues;
    private FixedBitSet hasValues;
    private long maxNumeric = long.MinValue;
    private long minNumeric = long.MaxValue;
    private string[] fields;
    // the actual doc-values type of the updated field. A SortedNumeric update sets a single long
    // value per doc, identical to a numeric update, so it shares the numeric buffering path but keeps
    // its own type so the write/read side can apply the singleton wrapping.
    private readonly DocValuesType type;
    private readonly bool isNumeric;
    private bool finished = false;
    private FieldUpdatesBuffer(Counter bytesUsed, DocValuesUpdate initialValue, int docUpTo, DocValuesType type)
    {
        this.bytesUsed = bytesUsed;
        this.bytesUsed.AddAndGet(SelfShallowSize);
        termValues = new BytesRefArray(bytesUsed);
        termValues.Append(initialValue.term.bytes);
        fields = new string[]
        {
            initialValue.term.field
        };
        bytesUsed.AddAndGet(SizeOfString(initialValue.term.field));
        docsUpTo = new int[]
        {
            docUpTo
        };
        if (initialValue.hasValue == false)
        {
            hasValues = new FixedBitSet(1);
            bytesUsed.AddAndGet(hasValues.RamBytesUsed);
        }

        this.type = type;
        // NUMERIC and SortedNumeric updates both carry a single long, so they share the storage path.
        this.isNumeric = type == DocValuesType.Numeric || type == DocValuesType.SortedNumeric;
        byteValues = isNumeric ? null : new BytesRefArray(bytesUsed);
    }

    private static long SizeOfString(string @string)
    {
        return StringShallowSize + (@string.Length * (long)sizeof(char));
    }

    internal FieldUpdatesBuffer(Counter bytesUsed, DocValuesUpdate.NumericDocValuesUpdate initialValue, int docUpTo) : this(bytesUsed, initialValue, docUpTo, initialValue.type)
    {
        // NUMERIC and SortedNumeric share this buffer; the update carries which one.
        if (initialValue.HasValue)
        {
            numericValues = new long[]
            {
                initialValue.Value
            };
            maxNumeric = minNumeric = initialValue.Value;
        }
        else
        {
            numericValues = new long[]
            {
                0
            };
        }

        bytesUsed.AddAndGet(sizeof(long));
    }

    internal FieldUpdatesBuffer(Counter bytesUsed, DocValuesUpdate.BinaryDocValuesUpdate initialValue, int docUpTo) : this(bytesUsed, initialValue, docUpTo, DocValuesType.Binary)
    {
        if (initialValue.HasValue)
        {
            byteValues.Append(initialValue.Value);
        }
    }

    internal new DocValuesType GetType()
    {
        return type;
    }

    internal long MaxNumeric
    {
        get
        {
            if (Asserts.Enabled && !isNumeric)
                throw new InvalidOperationException("isNumeric");
            if (minNumeric == long.MaxValue && maxNumeric == long.MinValue)
            {
                // we don't have any value;
                return 0;
            }

            return maxNumeric;
        }
    }

    internal long MinNumeric
    {
        get
        {
            if (Asserts.Enabled && !isNumeric)
                throw new InvalidOperationException("isNumeric");
            if (minNumeric == long.MaxValue && maxNumeric == long.MinValue)
            {
                // we don't have any value
                return 0;
            }

            return minNumeric;
        }
    }

    internal void Add(string field, int docUpTo, int ord, bool hasValue)
    {
        if (Asserts.Enabled && !(finished == false))
            throw new InvalidOperationException("buffer was finished already");
        if (fields[0].Equals(field) == false || fields.Length != 1)
        {
            if (fields.Length <= ord)
            {
                string[] array = ArrayUtil.Grow(fields, ord + 1);
                if (fields.Length == 1)
                {
                    Arrays.Fill(array, 1, ord, fields[0]);
                }

                bytesUsed.AddAndGet((array.Length - fields.Length) * (long)RamUsageEstimator.NumBytesObjectRef);
                fields = array;
            }

            if (field != fields[0])
            {
                // that's an easy win of not accounting if there is an outlier
                bytesUsed.AddAndGet(SizeOfString(field));
            }

            fields[ord] = field;
        }

        if (docsUpTo[0] != docUpTo || docsUpTo.Length != 1)
        {
            if (docsUpTo.Length <= ord)
            {
                int[] array = ArrayUtil.Grow(docsUpTo, ord + 1);
                if (docsUpTo.Length == 1)
                {
                    Arrays.Fill(array, 1, ord, docsUpTo[0]);
                }

                bytesUsed.AddAndGet((array.Length - docsUpTo.Length) * (long)sizeof(int));
                docsUpTo = array;
            }

            docsUpTo[ord] = docUpTo;
        }

        if (hasValue == false || hasValues != null)
        {
            if (hasValues == null)
            {
                hasValues = new FixedBitSet(ord + 1);
                hasValues.Set(0, ord);
                bytesUsed.AddAndGet(hasValues.RamBytesUsed);
            }
            else if (hasValues.Length <= ord)
            {
                FixedBitSet fixedBitSet = FixedBitSet.EnsureCapacity(hasValues, ArrayUtil.Oversize(ord + 1, 1));
                bytesUsed.AddAndGet(fixedBitSet.RamBytesUsed - hasValues.RamBytesUsed);
                hasValues = fixedBitSet;
            }

            if (hasValue)
            {
                hasValues.Set(ord);
            }
        }
    }

    internal void AddUpdate(Term term, long value, int docUpTo)
    {
        if (Asserts.Enabled && !isNumeric)
            throw new InvalidOperationException("isNumeric");
        int ord = Append(term);
        string field = term.field;
        Add(field, docUpTo, ord, true);
        minNumeric = Math.Min(minNumeric, value);
        maxNumeric = Math.Max(maxNumeric, value);
        if (numericValues[0] != value || numericValues.Length != 1)
        {
            if (numericValues.Length <= ord)
            {
                long[] array = ArrayUtil.Grow(numericValues, ord + 1);
                if (numericValues.Length == 1)
                {
                    Arrays.Fill(array, 1, ord, numericValues[0]);
                }

                bytesUsed.AddAndGet((array.Length - numericValues.Length) * (long)sizeof(long));
                numericValues = array;
            }

            numericValues[ord] = value;
        }
    }

    internal void AddNoValue(Term term, int docUpTo)
    {
        int ord = Append(term);
        Add(term.field, docUpTo, ord, false);
    }

    internal void AddUpdate(Term term, BytesRef value, int docUpTo)
    {
        if (Asserts.Enabled && !(isNumeric == false))
            throw new InvalidOperationException("isNumeric==false");
        int ord = Append(term);
        byteValues.Append(value);
        Add(term.field, docUpTo, ord, true);
    }

    private int Append(Term term)
    {
        termValues.Append(term.bytes);
        return numUpdates++;
    }

    internal void Finish()
    {
        if (finished)
        {
            throw new InvalidOperationException("buffer was finished already");
        }

        finished = true;
        bool sortedTerms = HasSingleValue && hasValues == null && fields.Length == 1;
        if (sortedTerms)
        {
            termSortState = termValues.Sort(BytesRefComparator.Natural, true);
            if (Asserts.Enabled && !AssertTermAndDocInOrder())
                throw new InvalidOperationException("AssertTermAndDocInOrder()");
            bytesUsed.AddAndGet(termSortState.RamBytesUsed);
        }
    }

    private bool AssertTermAndDocInOrder()
    {
        try
        {
            BytesRefArray.IIndexedBytesRefIterator iterator = termValues.GetEnumerator(termSortState);
            BytesRef last = null;
            int lastOrd = -1;
            BytesRef current;
            while ((current = iterator.Next()) != null)
            {
                if (last != null)
                {
                    int cmp = current.CompareTo(last);
                    if (Asserts.Enabled && !(cmp >= 0))
                        throw new InvalidOperationException("term in reverse order");
                    if (Asserts.Enabled && !(cmp != 0 || docsUpTo[GetArrayIndex(docsUpTo.Length, lastOrd)] <= docsUpTo[GetArrayIndex(docsUpTo.Length, iterator.Ord)]))
                        throw new InvalidOperationException("doc id in reverse order");
                }

                last = BytesRef.DeepCopyOf(current);
                lastOrd = iterator.Ord;
            }
        }
        catch (IOException e)
        {
            if (Asserts.Enabled && !false)
                throw new InvalidOperationException(e.GetMessage());
        }

        return true;
    }

    internal BufferedUpdateIterator GetIterator()
    {
        if (finished == false)
        {
            throw new InvalidOperationException("buffer is not finished yet");
        }

        return new BufferedUpdateIterator(this);
    }

    internal bool IsNumeric
    {
        get
        {
            if (Asserts.Enabled && !(isNumeric || byteValues != null))
                throw new InvalidOperationException("isNumeric||byteValues!=null");
            return isNumeric;
        }
    }

    internal bool HasSingleValue
    {
        get
        {
            // we only do this optimization for numerics so far.
            return isNumeric && numericValues.Length == 1;
        }
    }

    internal long GetNumericValue(int idx)
    {
        if (hasValues != null && hasValues[idx] == false)
        {
            return 0;
        }

        return numericValues[GetArrayIndex(numericValues.Length, idx)];
    }

    /// <summary>
    /// Struct like class that is used to iterate over all updates in this buffer
    /// </summary>
    internal class BufferedUpdate
    {
        internal BufferedUpdate()
        {
        }

        /// <summary>
        /// the max document ID this update should be applied to
        /// </summary>
        internal int docUpTo;
        /// <summary>
        /// a numeric value or 0 if this buffer holds binary updates
        /// </summary>
        internal long numericValue;
        /// <summary>
        /// a binary value or null if this buffer holds numeric updates
        /// </summary>
        internal BytesRef binaryValue;
        /// <summary>
        /// <c>true</c> if this update has a value
        /// </summary>
        internal bool hasValue;
        /// <summary>
        /// The update terms field. This will never be null.
        /// </summary>
        internal string termField;
        /// <summary>
        /// The update terms value. This will never be null.
        /// </summary>
        internal BytesRef termValue;
        public override int GetHashCode()
        {
            throw new NotSupportedException("this struct should not be use in map or other data-structures that use hashCode / equals");
        }

        public override bool Equals(object obj)
        {
            throw new NotSupportedException("this struct should not be use in map or other data-structures that use hashCode / equals");
        }
    }

    /// <summary>
    /// An iterator that iterates over all updates in insertion order
    /// </summary>
    internal class BufferedUpdateIterator
    {
        private readonly BytesRefArray.IIndexedBytesRefIterator termValuesIterator;
        private readonly BytesRefArray.IIndexedBytesRefIterator lookAheadTermIterator;
        private readonly IBytesRefIterator byteValuesIterator;
        private readonly BufferedUpdate bufferedUpdate = new BufferedUpdate();
        private readonly IBits updatesWithValue;
        internal BufferedUpdateIterator(FieldUpdatesBuffer pclass)
        {
            this.pclass = pclass;
            this.termValuesIterator = this.pclass.termValues.GetEnumerator(this.pclass.termSortState);
            this.lookAheadTermIterator = this.pclass.termSortState != null ? this.pclass.termValues.GetEnumerator(this.pclass.termSortState) : null;
            this.byteValuesIterator = this.pclass.isNumeric ? null : this.pclass.byteValues.GetIterator();
            updatesWithValue = this.pclass.hasValues == null ? new IBits.MatchAllBits(this.pclass.numUpdates) : this.pclass.hasValues;
        }

        /// <summary>
        /// If all updates update a single field to the same value, then we can apply these updates in
        /// the term order instead of the request order as both will yield the same result. This
        /// optimization allows us to iterate the term dictionary faster and de-duplicate updates.
        /// </summary>
        internal virtual bool IsSortedTerms => this.pclass.termSortState != null;

        /// <summary>
        /// Moves to the next BufferedUpdate or return null if all updates are consumed. The returned
        /// instance is a shared instance and must be fully consumed before the next call to this method.
        /// </summary>
        internal virtual BufferedUpdate Next()
        {
            BytesRef next = NextTerm();
            if (next != null)
            {
                int idx = termValuesIterator.Ord;
                bufferedUpdate.termValue = next;
                bufferedUpdate.hasValue = updatesWithValue[idx];
                bufferedUpdate.termField = this.pclass.fields[GetArrayIndex(this.pclass.fields.Length, idx)];
                bufferedUpdate.docUpTo = this.pclass.docsUpTo[GetArrayIndex(this.pclass.docsUpTo.Length, idx)];
                if (bufferedUpdate.hasValue)
                {
                    if (this.pclass.isNumeric)
                    {
                        bufferedUpdate.numericValue = this.pclass.numericValues[GetArrayIndex(this.pclass.numericValues.Length, idx)];
                        bufferedUpdate.binaryValue = null;
                    }
                    else
                    {
                        bufferedUpdate.binaryValue = byteValuesIterator.Next();
                    }
                }
                else
                {
                    bufferedUpdate.binaryValue = null;
                    bufferedUpdate.numericValue = 0;
                }

                return bufferedUpdate;
            }
            else
            {
                return null;
            }
        }

        private BytesRef NextTerm()
        {
            if (lookAheadTermIterator != null)
            {
                if (bufferedUpdate.termValue == null)
                {
                    lookAheadTermIterator.Next();
                }

                BytesRef lastTerm, aheadTerm;
                do
                {
                    aheadTerm = lookAheadTermIterator.Next();
                    lastTerm = termValuesIterator.Next();
                }
                while (aheadTerm != null && lookAheadTermIterator.Ord > termValuesIterator.Ord && aheadTerm.Equals(lastTerm));
                return lastTerm;
            }
            else
            {
                return termValuesIterator.Next();
            }
        }

        private readonly FieldUpdatesBuffer pclass;
    }

    private static int GetArrayIndex(int arrayLength, int index)
    {
        if (Asserts.Enabled && !(arrayLength == 1 || arrayLength > index))
            throw new InvalidOperationException("illegal array index length: " + arrayLength + " index: " + index);
        return Math.Min(arrayLength - 1, index);
    }
}
