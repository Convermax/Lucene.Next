using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Packed;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Index;

/// <summary>
/// <para>
/// Handles how documents should be sorted in an index, both within a segment and between segments.
/// </para>
/// <para>
/// Implementers must provide the following methods:
/// </para>
/// <list type="bullet">
/// <item><description><c>GetDocComparator(LeafReader, int)</c> - an object that determines how documents within
///       a segment are to be sorted</description></item>
/// <item><description><c>GetComparableValues(IList)</c> - an object that reads and compares the sort value of
///       documents across segments, used for merge sorting. The default implementation adapts <c>GetComparableProviders(IList)</c>, so sorts whose value can be expressed as a <c>long</c>
///       only need to implement the latter.</description></item>
/// <item><description><c>GetProviderName()</c> - the SPI-registered name of a <see cref="SortFieldProvider"/> to
///       serialize the sort</description></item>
/// </list>
/// <para>
/// The companion <see cref="SortFieldProvider"/> should be registered with SPI via <c>META-INF/services</c>
/// </para>
/// </summary>
public interface IIndexSorter
{
    /// <summary>
    /// Used for sorting documents across segments
    /// </summary>
    /// <summary>
    /// Returns a long so that the natural ordering of long values matches the ordering of doc IDs
    /// for the given comparator
    /// </summary>
    public delegate long ComparableProvider(int docID);

    /// <summary>
    /// <para>
    /// Caches the sort value of the current document of every segment being merged, and compares them.
    /// </para>
    /// <para>
    /// This is the merge-sort counterpart of <see cref="DocComparator"/>. Most sorts reduce a document to
    /// a single sortable <c>long</c> and should implement <c>GetComparableProviders(IList)</c>
    /// instead; the <c>FromComparableProviders</c> adapter exposes them through this interface with
    /// no change in behaviour. Sorts whose value cannot be represented as a <c>long</c> (for example
    /// raw bytes) implement <c>GetComparableValues(IList)</c> directly.
    /// </para>
    /// </summary>
    public interface IComparableValues
    {
        /// <summary>
        /// <para>
        /// Reads the value of the current document of the given segment so that it can later be compared
        /// by <c>Compare(int, int)</c>.
        /// </para>
        /// <para>
        /// The merge sort visits the documents of each segment in increasing docID order, so <c>docID</c> is non-decreasing for a given <c>readerIndex</c> between consecutive calls.
        /// </para>
        /// </summary>
        /// <param name="readerIndex">the index of the segment in the list passed to <c>GetComparableValues(IList)</c></param>
        /// <param name="docID">the document whose value should be read</param>
        void SetTopValue(int readerIndex, int docID);
        /// <summary>
        /// Compares the values previously read by <c>SetTopValue(int, int)</c> for the two segments.
        /// The returned value follows the same contract as <c>IComparer.Compare(object, object)</c>,
        /// without applying the <c>reverse</c> flag (the caller is responsible for that).
        /// </summary>
        int Compare(int readerIndexA, int readerIndexB);
        /// <summary>
        /// Adapts an array of <see cref="Lucene.Index.IIndexSorter.ComparableProvider"/> (one per segment) to <see cref="Lucene.Index.IIndexSorter.IComparableValues"/>
        /// </summary>
        static IComparableValues FromComparableProviders(ComparableProvider[] providers)
        {
            long[] values = new long[providers.Length];
            return new AnonymousComparableValues(values, providers);
        }

        class AnonymousComparableValues(long[] values, ComparableProvider[] providers) : IComparableValues
        {
            public void SetTopValue(int readerIndex, int docID)
            {
                values[readerIndex] = providers[readerIndex](docID);
            }

            public int Compare(int readerIndexA, int readerIndexB)
            {
                return values[readerIndexA].CompareTo(values[readerIndexB]);
            }
        }
    }

    /// <summary>
    /// A comparator of doc IDs, used for sorting documents within a segment
    /// </summary>
    /// <summary>
    /// Compare docID1 against docID2. The contract for the return value is the same as <c>IComparer.Compare(object, object)</c>.
    /// </summary>
    public delegate int DocComparator(int docID1, int docID2);

    /// <summary>
    /// <para>
    /// Get an array of <see cref="ComparableProvider"/>, one per segment, for merge sorting documents in
    /// different segments.
    /// </para>
    /// <para>
    /// Implementations whose sort value is a <c>long</c> should implement this method; it is
    /// exposed to the merger through the default <c>GetComparableValues(IList)</c>. Implementations
    /// that override <c>GetComparableValues(IList)</c> directly need not implement this method.
    /// </para>
    /// </summary>
    /// <param name="readers">the readers to be merged</param>
    ComparableProvider[] GetComparableProviders(IReadOnlyList<LeafReader> readers)
    {
        throw new NotSupportedException(GetType().GetName() + " does not implement getComparableProviders");
    }

    /// <summary>
    /// <para>
    /// Get a <see cref="IComparableValues"/>, used for merge sorting documents across the given segments.
    /// </para>
    /// <para>
    /// The default implementation adapts <c>GetComparableProviders(IList)</c> and is appropriate
    /// for any sort whose value can be represented as a <c>long</c>.
    /// </para>
    /// </summary>
    /// <param name="readers">the readers to be merged</param>
    IComparableValues GetComparableValues(IReadOnlyList<LeafReader> readers)
    {
        return IComparableValues.FromComparableProviders(GetComparableProviders(readers));
    }

    /// <summary>
    /// <para>
    /// Get a comparator that determines the sort order of docs within a single Reader.
    /// </para>
    /// <para>
    /// NB We cannot simply use the <c>FieldComparator</c> API because it requires docIDs to be
    /// sent in-order. The default implementations allocate array[maxDoc] to hold native values for
    /// comparison, but 1) they are transient (only alive while sorting this one segment) and 2) in the
    /// typical index sorting case, they are only used to sort newly flushed segments, which will be
    /// smaller than merged segments
    /// </para>
    /// </summary>
    /// <param name="reader">the Reader to sort</param>
    /// <param name="maxDoc">the number of documents in the Reader</param>
    DocComparator GetDocComparator(LeafReader reader, int maxDoc);
    /// <summary>
    /// The SPI-registered name of a <see cref="SortFieldProvider"/> that will deserialize the parent
    /// SortField
    /// </summary>
    string GetProviderName();
    /// <summary>
    /// Provide a NumericDocValues instance for a LeafReader
    /// </summary>
    /// <summary>
    /// Returns the NumericDocValues instance for this LeafReader
    /// </summary>
    public delegate NumericDocValues NumericDocValuesProvider(LeafReader reader);

    /// <summary>
    /// Provide a SortedDocValues instance for a LeafReader
    /// </summary>
    /// <summary>
    /// Returns the SortedDocValues instance for this LeafReader
    /// </summary>
    public delegate SortedDocValues SortedDocValuesProvider(LeafReader reader);

    /// <summary>
    /// Provide a BinaryDocValues instance for a LeafReader
    ///
    /// Returns the BinaryDocValues instance for this LeafReader
    /// </summary>
    public delegate
        BinaryDocValues BinaryDocValuesProvider(LeafReader reader);

    /// <summary>
    /// Sorts documents based on integer values from a NumericDocValues instance
    /// </summary>
    internal sealed class IntSorter : IIndexSorter
    {
        private readonly int? missingValue;
        private sealed class AnonymousComparableValues : IComparableValues
        {
            public void SetTopValue(int readerIndex, int docID)
            {
                values[readerIndex] = providers[readerIndex](docID);
            }

            public int Compare(int readerIndexA, int readerIndexB)
            {
                return values[readerIndexA].CompareTo(values[readerIndexB]);
            }

            private readonly long[] values;
            private readonly ComparableProvider[] providers;
            public AnonymousComparableValues(long[] values, ComparableProvider[] providers)
            {
                this.values = values;
                this.providers = providers;
            }
        }

        private readonly int reverseMul;
        private readonly NumericDocValuesProvider valuesProvider;
        private readonly string providerName;
        /// <summary>
        /// Creates a new IntSorter
        /// </summary>
        public IntSorter(string providerName, int? missingValue, bool reverse, NumericDocValuesProvider valuesProvider)
        {
            this.missingValue = missingValue;
            this.reverseMul = reverse ? -1 : 1;
            this.valuesProvider = valuesProvider;
            this.providerName = providerName;
        }

        public ComparableProvider[] GetComparableProviders(IReadOnlyList<LeafReader> readers)
        {
            ComparableProvider[] providers = new ComparableProvider[readers.Count];
            long missingValue;
            if (this.missingValue != null)
            {
                missingValue = this.missingValue.Value;
            }
            else
            {
                missingValue = 0L;
            }

            for (int readerIndex = 0; readerIndex < readers.Count; readerIndex++)
            {
                NumericDocValues values = valuesProvider(readers[readerIndex]);
                providers[readerIndex] = (docID) =>
                {
                    if (values.AdvanceExact(docID))
                    {
                        return values.LongValue();
                    }
                    else
                    {
                        return missingValue;
                    }
                };
            }

            return providers;
        }

        public DocComparator GetDocComparator(LeafReader reader, int maxDoc)
        {
            NumericDocValues dvs = valuesProvider(reader);
            int[] values = new int[maxDoc];
            if (this.missingValue != null)
            {
                Arrays.Fill(values, this.missingValue.Value);
            }

            while (true)
            {
                int docID = dvs.NextDoc();
                if (docID == NO_MORE_DOCS)
                {
                    break;
                }

                values[docID] = (int)dvs.LongValue();
            }

            return (docID1, docID2) => reverseMul * values[docID1].CompareTo(values[docID2]);
        }

        public string GetProviderName()
        {
            return providerName;
        }
    }

    /// <summary>
    /// Sorts documents based on long values from a NumericDocValues instance
    /// </summary>
    internal sealed class LongSorter : IIndexSorter
    {
        private readonly string providerName;
        private readonly long? missingValue;
        private readonly int reverseMul;
        private readonly NumericDocValuesProvider valuesProvider;
        /// <summary>
        /// Creates a new LongSorter
        /// </summary>
        public LongSorter(string providerName, long? missingValue, bool reverse, NumericDocValuesProvider valuesProvider)
        {
            this.providerName = providerName;
            this.missingValue = missingValue;
            this.reverseMul = reverse ? -1 : 1;
            this.valuesProvider = valuesProvider;
        }

        public ComparableProvider[] GetComparableProviders(IReadOnlyList<LeafReader> readers)
        {
            ComparableProvider[] providers = new ComparableProvider[readers.Count];
            long missingValue;
            if (this.missingValue != null)
            {
                missingValue = this.missingValue.Value;
            }
            else
            {
                missingValue = 0L;
            }

            for (int readerIndex = 0; readerIndex < readers.Count; readerIndex++)
            {
                NumericDocValues values = valuesProvider(readers[readerIndex]);
                providers[readerIndex] = (docID) =>
                {
                    if (values.AdvanceExact(docID))
                    {
                        return values.LongValue();
                    }
                    else
                    {
                        return missingValue;
                    }
                };
            }

            return providers;
        }

        public DocComparator GetDocComparator(LeafReader reader, int maxDoc)
        {
            NumericDocValues dvs = valuesProvider(reader);
            long[] values = new long[maxDoc];
            if (this.missingValue != null)
            {
                Arrays.Fill(values, this.missingValue.Value);
            }

            while (true)
            {
                int docID = dvs.NextDoc();
                if (docID == NO_MORE_DOCS)
                {
                    break;
                }

                values[docID] = dvs.LongValue();
            }

            return (docID1, docID2) => reverseMul * values[docID1].CompareTo(values[docID2]);
        }

        public string GetProviderName()
        {
            return providerName;
        }
    }

    /// <summary>
    /// Sorts documents based on float values from a NumericDocValues instance
    /// </summary>
    internal sealed class FloatSorter : IIndexSorter
    {
        private readonly string providerName;
        private readonly float? missingValue;
        private readonly int reverseMul;
        private readonly NumericDocValuesProvider valuesProvider;
        /// <summary>
        /// Creates a new FloatSorter
        /// </summary>
        public FloatSorter(string providerName, float? missingValue, bool reverse, NumericDocValuesProvider valuesProvider)
        {
            this.providerName = providerName;
            this.missingValue = missingValue;
            this.reverseMul = reverse ? -1 : 1;
            this.valuesProvider = valuesProvider;
        }

        public ComparableProvider[] GetComparableProviders(IReadOnlyList<LeafReader> readers)
        {
            ComparableProvider[] providers = new ComparableProvider[readers.Count];
            int missValueBits = FloatUtils.FloatToIntBits(missingValue != null ? missingValue.Value : 0F);
            for (int readerIndex = 0; readerIndex < readers.Count; readerIndex++)
            {
                NumericDocValues values = valuesProvider(readers[readerIndex]);
                providers[readerIndex] = (docID) =>
                {
                    int valueBits = values.AdvanceExact(docID) ? (int)values.LongValue() : missValueBits;
                    return NumericUtils.SortableFloatBits(valueBits);
                };
            }

            return providers;
        }

        public DocComparator GetDocComparator(LeafReader reader, int maxDoc)
        {
            NumericDocValues dvs = valuesProvider(reader);
            float[] values = new float[maxDoc];
            if (this.missingValue != null)
            {
                Arrays.Fill(values, this.missingValue.Value);
            }

            while (true)
            {
                int docID = dvs.NextDoc();
                if (docID == NO_MORE_DOCS)
                {
                    break;
                }

                values[docID] = FloatUtils.IntBitsToFloat((int)dvs.LongValue());
            }

            return (docID1, docID2) => reverseMul * FloatUtils.Compare(values[docID1], values[docID2]);
        }

        public string GetProviderName()
        {
            return providerName;
        }
    }

    /// <summary>
    /// Sorts documents based on double values from a NumericDocValues instance
    /// </summary>
    internal sealed class DoubleSorter : IIndexSorter
    {
        private readonly string providerName;
        private readonly double? missingValue;
        private readonly int reverseMul;
        private readonly NumericDocValuesProvider valuesProvider;
        /// <summary>
        /// Creates a new DoubleSorter
        /// </summary>
        public DoubleSorter(string providerName, double? missingValue, bool reverse, NumericDocValuesProvider valuesProvider)
        {
            this.providerName = providerName;
            this.missingValue = missingValue;
            this.reverseMul = reverse ? -1 : 1;
            this.valuesProvider = valuesProvider;
        }

        public ComparableProvider[] GetComparableProviders(IReadOnlyList<LeafReader> readers)
        {
            ComparableProvider[] providers = new ComparableProvider[readers.Count];
            long missingValueBits = DoubleUtils.DoubleToInt64Bits(missingValue != null ? missingValue.Value : 0F);
            for (int readerIndex = 0; readerIndex < readers.Count; readerIndex++)
            {
                NumericDocValues values = valuesProvider(readers[readerIndex]);
                providers[readerIndex] = (docID) =>
                {
                    long valueBits = values.AdvanceExact(docID) ? values.LongValue() : missingValueBits;
                    return NumericUtils.SortableDoubleBits(valueBits);
                };
            }

            return providers;
        }

        public DocComparator GetDocComparator(LeafReader reader, int maxDoc)
        {
            NumericDocValues dvs = valuesProvider(reader);
            double[] values = new double[maxDoc];
            if (missingValue != null)
            {
                Arrays.Fill(values, missingValue.Value);
            }

            while (true)
            {
                int docID = dvs.NextDoc();
                if (docID == NO_MORE_DOCS)
                {
                    break;
                }

                values[docID] = BitConverter.Int64BitsToDouble(dvs.LongValue());
            }

            return (docID1, docID2) => reverseMul * DoubleUtils.Compare(values[docID1], values[docID2]);
        }

        public string GetProviderName()
        {
            return providerName;
        }
    }

    /// <summary>
    /// Sorts documents based on terms from a SortedDocValues instance
    /// </summary>
    internal sealed class StringSorter : IIndexSorter
    {
        private readonly string providerName;
        private readonly object missingValue;
        private readonly int reverseMul;
        private readonly SortedDocValuesProvider valuesProvider;
        /// <summary>
        /// Creates a new StringSorter
        /// </summary>
        public StringSorter(string providerName, object missingValue, bool reverse, SortedDocValuesProvider valuesProvider)
        {
            this.providerName = providerName;
            this.missingValue = missingValue;
            this.reverseMul = reverse ? -1 : 1;
            this.valuesProvider = valuesProvider;
        }

        public ComparableProvider[] GetComparableProviders(IReadOnlyList<LeafReader> readers)
        {
            ComparableProvider[] providers = new ComparableProvider[readers.Count];
            SortedDocValues[] values = new SortedDocValues[readers.Count];
            for (int i = 0; i < readers.Count; i++)
            {
                SortedDocValues sorted = valuesProvider(readers[i]);
                values[i] = sorted;
            }

            OrdinalMap ordinalMap = OrdinalMap.Build(null, values, PackedInts.DEFAULT);
            int missingOrd;
            if (missingValue == SortField.STRING_LAST)
            {
                missingOrd = int.MaxValue;
            }
            else
            {
                missingOrd = int.MinValue;
            }

            for (int readerIndex = 0; readerIndex < readers.Count; readerIndex++)
            {
                SortedDocValues readerValues = values[readerIndex];
                Util.LongValues globalOrds = ordinalMap.GetGlobalOrds(readerIndex);
                providers[readerIndex] = (docID) =>
                {
                    if (readerValues.AdvanceExact(docID))
                    {
                        // translate segment's ord to global ord space:
                        return globalOrds[readerValues.OrdValue()];
                    }
                    else
                    {
                        return missingOrd;
                    }
                };
            }

            return providers;
        }

        public DocComparator GetDocComparator(LeafReader reader, int maxDoc)
        {
            SortedDocValues sorted = valuesProvider(reader);
            int missingOrd;
            if (missingValue == SortField.STRING_LAST)
            {
                missingOrd = int.MaxValue;
            }
            else
            {
                missingOrd = int.MinValue;
            }

            int[] ords = new int[maxDoc];
            Arrays.Fill(ords, missingOrd);
            int docID;
            while ((docID = sorted.NextDoc()) != NO_MORE_DOCS)
            {
                ords[docID] = sorted.OrdValue();
            }

            return (docID1, docID2) => reverseMul * ords[docID1].CompareTo(ords[docID2]);
        }

        public string GetProviderName()
        {
            return providerName;
        }
    }

    /// <summary>
    /// <para>
    /// Sorts documents by the bytes of a <see cref="BinaryDocValues"/> instance, using the given comparator.
    /// </para>
    /// <para>
    /// Unlike <see cref="StringSorter"/> there is no global ordinal map: values are compared directly, so
    /// the merge reads each (already sorted) segment strictly sequentially via <c>BinaryDocValues.NextDoc()</c>, which stays linear and efficient even for block-compressed formats.
    /// </para>
    /// </summary>
    internal sealed class BinarySorter : IIndexSorter
    {
        private readonly string providerName;
        private readonly int reverseMul;
        /// <summary>
        /// Compares two values. Either argument may be <c>null</c>, which represents a missing value;
        /// the <c>reverse</c> flag is <i>not</i> applied by this comparator.
        /// </summary>
        private readonly IComparer<BytesRef> comparator;
        private readonly BinaryDocValuesProvider valuesProvider;
        /// <summary>
        /// Creates a new BinarySorter
        /// </summary>
        public BinarySorter(string providerName, bool reverse, IComparer<BytesRef> comparator, BinaryDocValuesProvider valuesProvider)
        {
            this.providerName = providerName;
            this.reverseMul = reverse ? -1 : 1;
            this.comparator = comparator;
            this.valuesProvider = valuesProvider;
        }

        public IComparableValues GetComparableValues(IReadOnlyList<LeafReader> readers)
        {
            BinaryDocValues[] values = new BinaryDocValues[readers.Count];
            // The current sort key of each segment's head, or null if the head document has no value. We
            // keep the BytesRef without copying: it stays valid until this segment's cursor advances
            // again
            // (its next setTopValue), which is exactly the window during which the head is compared.
            BytesRef[] heads = new BytesRef[readers.Count];
            for (int i = 0; i < readers.Count; i++)
            {
                values[i] = valuesProvider(readers[i]);
            }

            int[] lastDoc = new int[readers.Count];
            Arrays.Fill(lastDoc, -1);
            return new AnonymousComparableValues1(this, lastDoc, values, heads);
        }

        private sealed class AnonymousComparableValues1 : IComparableValues
        {
            public void SetTopValue(int readerIndex, int docID)
            {
                // The merge sort visits each segment in non-decreasing docID order (consecutive documents
                // of the same block map to the same parent docID); we only ever scan forward, never seek,
                // so reads stay sequential even for block-compressed formats.
                if (Asserts.Enabled && !(docID >= lastDoc[readerIndex]))
                    throw new InvalidOperationException("out of order access: docID=" + docID + " < lastDoc=" + lastDoc[readerIndex]);
                if (Asserts.Enabled && !((lastDoc[readerIndex] = docID) >= 0))
                    throw new InvalidOperationException("(lastDoc[readerIndex]=docID)>=0");
                BinaryDocValues v = values[readerIndex];
                int doc = v.DocID();
                while (doc < docID)
                {
                    doc = v.NextDoc();
                }

                heads[readerIndex] = doc == docID ? v.BinaryValue() : null;
            }

            public int Compare(int readerIndexA, int readerIndexB)
            {
                return this.pclass.comparator.Compare(heads[readerIndexA], heads[readerIndexB]);
            }

            private readonly BinarySorter pclass;
            private readonly int[] lastDoc;
            private readonly BinaryDocValues[] values;
            private readonly // The current sort key of each segment's head, or null if the head document has no value. We
                             // keep the BytesRef without copying: it stays valid until this segment's cursor advances
                             // again
                             // (its next setTopValue), which is exactly the window during which the head is compared.
            BytesRef[] heads;
            public AnonymousComparableValues1(BinarySorter pclass, int[] lastDoc, BinaryDocValues[] values, // The current sort key of each segment's head, or null if the head document has no value. We
                                                                                                            // keep the BytesRef without copying: it stays valid until this segment's cursor advances
                                                                                                            // again
                                                                                                            // (its next setTopValue), which is exactly the window during which the head is compared.
            BytesRef[] heads)
            {
                this.pclass = pclass;
                this.lastDoc = lastDoc;
                this.values = values;
                this.heads = heads;
            }
        }

        public DocComparator GetDocComparator(LeafReader reader, int maxDoc)
        {
            BinaryDocValues values = valuesProvider(reader);
            // Materialize the values once for random access during the in-memory sort: concatenate them
            // into a single byte[] with a per-document offset array, tracking presence in a bitset.
            // Comparisons then view slices of that buffer in place, with no per-comparison copy.
            byte[] blob = new byte[Math.Max(16, maxDoc)];
            int[] offsets = new int[maxDoc + 1];
            FixedBitSet present = new FixedBitSet(maxDoc);
            int pos = 0;
            int doc = values.NextDoc();
            for (int i = 0; i < maxDoc; i++)
            {
                offsets[i] = pos;
                if (doc == i)
                {
                    BytesRef v = values.BinaryValue();
                    blob = ArrayUtil.Grow(blob, pos + v.length);
                    Array.Copy(v.bytes, v.offset, blob, pos, v.length);
                    pos += v.length;
                    present.Set(i);
                    doc = values.NextDoc();
                }
            }

            offsets[maxDoc] = pos;
            byte[] data = blob;
            BytesRef ref1 = new BytesRef(data);
            BytesRef ref2 = new BytesRef(data);
            return (docID1, docID2) =>
            {
                BytesRef v1 = null;
                BytesRef v2 = null;
                if (present[docID1])
                {
                    ref1.offset = offsets[docID1];
                    ref1.length = offsets[docID1 + 1] - offsets[docID1];
                    v1 = ref1;
                }

                if (present[docID2])
                {
                    ref2.offset = offsets[docID2];
                    ref2.length = offsets[docID2 + 1] - offsets[docID2];
                    v2 = ref2;
                }

                return reverseMul * comparator.Compare(v1, v2);
            };
        }

        public string GetProviderName()
        {
            return providerName;
        }
    }
}
