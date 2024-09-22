using static Lucene.Search.DocIdSetIterator;
using Lucene.Search;
using Lucene.Util;
using Lucene.Util.Packed;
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
public interface IndexSorter
{
    /// <summary>
    /// Used for sorting documents across segments
    /// </summary>
    public interface ComparableProvider
    {
        /// <summary>
        /// Returns a long so that the natural ordering of long values matches the ordering of doc IDs
        /// for the given comparator
        /// </summary>
        long GetAsComparableLong(int docID);
    }

    /// <summary>
    /// Caches the sort value of the current document of every segment being merged, and compares them.
    /// 
    /// <p>This is the merge-sort counterpart of {@link DocComparator}. Most sorts reduce a document to
    /// a single sortable {@code long} and should implement {@link #getComparableProviders(List)}
    /// instead; the {@link #fromComparableProviders} adapter exposes them through this interface with
    /// no change in behaviour. Sorts whose value cannot be represented as a {@code long} (for example
    /// raw bytes) implement {@link #getComparableValues(List)} directly.
    /// </summary>
    public interface ComparableValues
    {
        /// <summary>
        /// Reads the value of the current document of the given segment so that it can later be compared
        /// by {@link #compare(int, int)}.
        /// 
        /// <p>The merge sort visits the documents of each segment in increasing docID order, so {@code
        /// docID} is non-decreasing for a given {@code readerIndex} between consecutive calls.
        /// </summary>
        /// <param name = "readerIndex">the index of the segment in the list passed to {@link
        ///     #getComparableValues(List)}</param>
        /// <param name = "docID">the document whose value should be read</param>
        void SetTopValue(int readerIndex, int docID);
        /// <summary>
        /// Compares the values previously read by {@link #setTopValue(int, int)} for the two segments.
        /// The returned value follows the same contract as {@link Comparator#compare(Object, Object)},
        /// without applying the {@code reverse} flag (the caller is responsible for that).
        /// </summary>
        int Compare(int readerIndexA, int readerIndexB);
        /// <summary>
        /// Adapts an array of {@link ComparableProvider} (one per segment) to {@link ComparableValues}
        /// </summary>
        static ComparableValues FromComparableProviders(ComparableProvider[] providers)
        {
            long[] values = new long[providers.Length];
            return new AnonymousComparableValues(values, providers);
        }
    }

    /// <summary>
    /// A comparator of doc IDs, used for sorting documents within a segment
    /// </summary>
    public interface DocComparator
    {
        /// <summary>
        /// Compare docID1 against docID2. The contract for the return value is the same as {@link
        /// Comparator#compare(Object, Object)}.
        /// </summary>
        int Compare(int docID1, int docID2);
    }

    /// <summary>
    /// Get an array of {@link ComparableProvider}, one per segment, for merge sorting documents in
    /// different segments.
    /// 
    /// <p>Implementations whose sort value is a {@code long} should implement this method; it is
    /// exposed to the merger through the default {@link #getComparableValues(List)}. Implementations
    /// that override {@link #getComparableValues(List)} directly need not implement this method.
    /// </summary>
    /// <param name = "readers">the readers to be merged</param>
    ComparableProvider[] GetComparableProviders(IList<LeafReader> readers)
    {
        throw new NotSupportedException(GetType().GetName() + " does not implement getComparableProviders");
    }

    /// <summary>
    /// Get a {@link ComparableValues}, used for merge sorting documents across the given segments.
    /// 
    /// <p>The default implementation adapts {@link #getComparableProviders(List)} and is appropriate
    /// for any sort whose value can be represented as a {@code long}.
    /// </summary>
    /// <param name = "readers">the readers to be merged</param>
    ComparableValues GetComparableValues(IList<LeafReader> readers)
    {
        return ComparableValues.FromComparableProviders(GetComparableProviders(readers));
    }

    /// <summary>
    /// Get a comparator that determines the sort order of docs within a single Reader.
    /// 
    /// <p>NB We cannot simply use the {@link FieldComparator} API because it requires docIDs to be
    /// sent in-order. The default implementations allocate array[maxDoc] to hold native values for
    /// comparison, but 1) they are transient (only alive while sorting this one segment) and 2) in the
    /// typical index sorting case, they are only used to sort newly flushed segments, which will be
    /// smaller than merged segments
    /// </summary>
    /// <param name = "reader">the Reader to sort</param>
    /// <param name = "maxDoc">the number of documents in the Reader</param>
    DocComparator GetDocComparator(LeafReader reader, int maxDoc);
    /// <summary>
    /// The SPI-registered name of a {@link SortFieldProvider} that will deserialize the parent
    /// SortField
    /// </summary>
    string GetProviderName();
    /// <summary>
    /// Provide a NumericDocValues instance for a LeafReader
    /// </summary>
    public interface NumericDocValuesProvider
    {
        /// <summary>
        /// Returns the NumericDocValues instance for this LeafReader
        /// </summary>
        NumericDocValues Get(LeafReader reader);
        Lucene.Index.NumericDocValues this[Lucene.Index.LeafReader reader]
        {
            get
            {
                return Get(reader);
            }
        }
    }

    /// <summary>
    /// Provide a SortedDocValues instance for a LeafReader
    /// </summary>
    public interface SortedDocValuesProvider
    {
        /// <summary>
        /// Returns the SortedDocValues instance for this LeafReader
        /// </summary>
        SortedDocValues Get(LeafReader reader);
        Lucene.Index.SortedDocValues this[Lucene.Index.LeafReader reader]
        {
            get
            {
                return Get(reader);
            }
        }
    }

    /// <summary>
    /// Provide a BinaryDocValues instance for a LeafReader
    /// </summary>
    public interface BinaryDocValuesProvider
    {
        /// <summary>
        /// Returns the BinaryDocValues instance for this LeafReader
        /// </summary>
        BinaryDocValues Get(LeafReader reader);
        Lucene.Index.BinaryDocValues this[Lucene.Index.LeafReader reader]
        {
            get
            {
                return Get(reader);
            }
        }
    }

    /// <summary>
    /// Sorts documents based on integer values from a NumericDocValues instance
    /// </summary>
    internal sealed class IntSorter : Lucene.Index.IndexSorter
    {
        private readonly int missingValue;
        private sealed class AnonymousComparableValues : ComparableValues
        {
            public void SetTopValue(int readerIndex, int docID)
            {
                values[readerIndex] = providers[readerIndex].GetAsComparableLong(docID);
            }

            public int Compare(int readerIndexA, int readerIndexB)
            {
                return Long.Compare(values[readerIndexA], values[readerIndexB]);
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
        public IntSorter(string providerName, int missingValue, bool reverse, NumericDocValuesProvider valuesProvider)
        {
            this.missingValue = missingValue;
            this.reverseMul = reverse ? -1 : 1;
            this.valuesProvider = valuesProvider;
            this.providerName = providerName;
        }

        public ComparableProvider[] GetComparableProviders(IList<LeafReader> readers)
        {
            ComparableProvider[] providers = new ComparableProvider[readers.Count];
            long missingValue;
            if (this.missingValue != null)
            {
                missingValue = this.missingValue;
            }
            else
            {
                missingValue = 0L;
            }

            for (int readerIndex = 0; readerIndex < readers.Count; readerIndex++)
            {
                NumericDocValues values = valuesProvider[readers[readerIndex]];
                providers[readerIndex] = ((docID) =>
                {
                    if (values.AdvanceExact(docID))
                    {
                        return values.LongValue();
                    }
                    else
                    {
                        return missingValue;
                    }
                });
            }

            return providers;
        }

        public DocComparator GetDocComparator(LeafReader reader, int maxDoc)
        {
            NumericDocValues dvs = valuesProvider[reader];
            int[] values = new int[maxDoc];
            if (this.missingValue != null)
            {
                DummyArrays.Fill(values, this.missingValue);
            }

            while (true)
            {
                int docID = dvs.NextDoc();
                if (docID == NO_MORE_DOCS)
                {
                    break;
                }

                values[docID] = (int)(dvs.LongValue());
            }

            return WrapperUtils.Create<int>((docID1, docID2) => reverseMul * values[docID1].CompareTo(values[docID2]));
        }

        public string GetProviderName()
        {
            return providerName;
        }
    }

    /// <summary>
    /// Sorts documents based on long values from a NumericDocValues instance
    /// </summary>
    internal sealed class LongSorter : Lucene.Index.IndexSorter
    {
        private readonly string providerName;
        private readonly long missingValue;
        private readonly int reverseMul;
        private readonly NumericDocValuesProvider valuesProvider;
        /// <summary>
        /// Creates a new LongSorter
        /// </summary>
        public LongSorter(string providerName, long missingValue, bool reverse, NumericDocValuesProvider valuesProvider)
        {
            this.providerName = providerName;
            this.missingValue = missingValue;
            this.reverseMul = reverse ? -1 : 1;
            this.valuesProvider = valuesProvider;
        }

        public ComparableProvider[] GetComparableProviders(IList<LeafReader> readers)
        {
            ComparableProvider[] providers = new ComparableProvider[readers.Count];
            long missingValue;
            if (this.missingValue != null)
            {
                missingValue = this.missingValue;
            }
            else
            {
                missingValue = 0L;
            }

            for (int readerIndex = 0; readerIndex < readers.Count; readerIndex++)
            {
                NumericDocValues values = valuesProvider[readers[readerIndex]];
                providers[readerIndex] = ((docID) =>
                {
                    if (values.AdvanceExact(docID))
                    {
                        return values.LongValue();
                    }
                    else
                    {
                        return missingValue;
                    }
                });
            }

            return providers;
        }

        public DocComparator GetDocComparator(LeafReader reader, int maxDoc)
        {
            NumericDocValues dvs = valuesProvider[reader];
            long[] values = new long[maxDoc];
            if (this.missingValue != null)
            {
                DummyArrays.Fill(values, this.missingValue);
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

            return WrapperUtils.Create<int>((docID1, docID2) => reverseMul * values[docID1].CompareTo(values[docID2]));
        }

        public string GetProviderName()
        {
            return providerName;
        }
    }

    /// <summary>
    /// Sorts documents based on float values from a NumericDocValues instance
    /// </summary>
    internal sealed class FloatSorter : Lucene.Index.IndexSorter
    {
        private readonly string providerName;
        private readonly float missingValue;
        private readonly int reverseMul;
        private readonly NumericDocValuesProvider valuesProvider;
        /// <summary>
        /// Creates a new FloatSorter
        /// </summary>
        public FloatSorter(string providerName, float missingValue, bool reverse, NumericDocValuesProvider valuesProvider)
        {
            this.providerName = providerName;
            this.missingValue = missingValue;
            this.reverseMul = reverse ? -1 : 1;
            this.valuesProvider = valuesProvider;
        }

        public ComparableProvider[] GetComparableProviders(IList<LeafReader> readers)
        {
            ComparableProvider[] providers = new ComparableProvider[readers.Count];
            int missValueBits = FloatUtils.FloatToIntBits(missingValue != null ? missingValue : 0.0F);
            for (int readerIndex = 0; readerIndex < readers.Count; readerIndex++)
            {
                NumericDocValues values = valuesProvider[readers[readerIndex]];
                providers[readerIndex] = ((docID) =>
                {
                    int valueBits = values.AdvanceExact(docID) ? (int)(values.LongValue()) : missValueBits;
                    return NumericUtils.SortableFloatBits(valueBits);
                });
            }

            return providers;
        }

        public DocComparator GetDocComparator(LeafReader reader, int maxDoc)
        {
            NumericDocValues dvs = valuesProvider[reader];
            float[] values = new float[maxDoc];
            if (this.missingValue != null)
            {
                DummyArrays.Fill(values, this.missingValue);
            }

            while (true)
            {
                int docID = dvs.NextDoc();
                if (docID == NO_MORE_DOCS)
                {
                    break;
                }

                values[docID] = FloatUtils.IntBitsToFloat((int)(dvs.LongValue()));
            }

            return WrapperUtils.Create<int>(((docID1, docID2) => reverseMul * values[docID1].CompareTo(values[docID2])));
        }

        public string GetProviderName()
        {
            return providerName;
        }
    }

    /// <summary>
    /// Sorts documents based on double values from a NumericDocValues instance
    /// </summary>
    internal sealed class DoubleSorter : Lucene.Index.IndexSorter
    {
        private readonly string providerName;
        private readonly double missingValue;
        private readonly int reverseMul;
        private readonly NumericDocValuesProvider valuesProvider;
        /// <summary>
        /// Creates a new DoubleSorter
        /// </summary>
        public DoubleSorter(string providerName, double missingValue, bool reverse, NumericDocValuesProvider valuesProvider)
        {
            this.providerName = providerName;
            this.missingValue = missingValue;
            this.reverseMul = reverse ? -1 : 1;
            this.valuesProvider = valuesProvider;
        }

        public ComparableProvider[] GetComparableProviders(IList<LeafReader> readers)
        {
            ComparableProvider[] providers = new ComparableProvider[readers.Count];
            long missingValueBits = BitConverter.DoubleToInt64Bits(missingValue != null ? missingValue : 0.0F);
            for (int readerIndex = 0; readerIndex < readers.Count; readerIndex++)
            {
                NumericDocValues values = valuesProvider[readers[readerIndex]];
                providers[readerIndex] = ((docID) =>
                {
                    long valueBits = values.AdvanceExact(docID) ? values.LongValue() : missingValueBits;
                    return NumericUtils.SortableDoubleBits(valueBits);
                });
            }

            return providers;
        }

        public DocComparator GetDocComparator(LeafReader reader, int maxDoc)
        {
            NumericDocValues dvs = valuesProvider[reader];
            double[] values = new double[maxDoc];
            if (missingValue != null)
            {
                DummyArrays.Fill(values, missingValue);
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

            return WrapperUtils.Create<int>((docID1, docID2) => reverseMul * values[docID1].CompareTo(values[docID2]));
        }

        public string GetProviderName()
        {
            return providerName;
        }
    }

    /// <summary>
    /// Sorts documents based on terms from a SortedDocValues instance
    /// </summary>
    internal sealed class StringSorter : Lucene.Index.IndexSorter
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

        public ComparableProvider[] GetComparableProviders(IList<LeafReader> readers)
        {
            ComparableProvider[] providers = new ComparableProvider[readers.Count];
            SortedDocValues[] values = new SortedDocValues[readers.Count];
            for (int i = 0; i < readers.Count; i++)
            {
                SortedDocValues sorted = valuesProvider[readers[i]];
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
                providers[readerIndex] = ((docID) =>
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
                });
            }

            return providers;
        }

        public DocComparator GetDocComparator(LeafReader reader, int maxDoc)
        {
            SortedDocValues sorted = valuesProvider[reader];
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
            DummyArrays.Fill(ords, missingOrd);
            int docID;
            while ((docID = sorted.NextDoc()) != NO_MORE_DOCS)
            {
                ords[docID] = sorted.OrdValue();
            }

            return WrapperUtils.Create<int>((docID1, docID2) => reverseMul * ords[docID1].CompareTo(ords[docID2]));
        }

        public string GetProviderName()
        {
            return providerName;
        }
    }

    /// <summary>
    /// Sorts documents by the bytes of a {@link BinaryDocValues} instance, using the given comparator.
    /// 
    /// <p>Unlike {@link StringSorter} there is no global ordinal map: values are compared directly, so
    /// the merge reads each (already sorted) segment strictly sequentially via {@link
    /// BinaryDocValues#nextDoc()}, which stays linear and efficient even for block-compressed formats.
    /// </summary>
    internal sealed class BinarySorter : Lucene.Index.IndexSorter
    {
        private readonly string providerName;
        private readonly int reverseMul;
        /// <summary>
        /// Compares two values. Either argument may be {@code null}, which represents a missing value;
        /// the {@code reverse} flag is <em>not</em> applied by this comparator.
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

        public ComparableValues GetComparableValues(IList<LeafReader> readers)
        {
            BinaryDocValues[] values = new BinaryDocValues[readers.Count];
            // The current sort key of each segment's head, or null if the head document has no value. We
            // keep the BytesRef without copying: it stays valid until this segment's cursor advances
            // again
            // (its next setTopValue), which is exactly the window during which the head is compared.
            BytesRef[] heads = new BytesRef[readers.Count];
            for (int i = 0; i < readers.Count; i++)
            {
                values[i] = valuesProvider[readers[i]];
            }

            int[] lastDoc = new int[readers.Count];
            DummyArrays.Fill(lastDoc, -1);
            return new AnonymousComparableValues1(this, lastDoc, values, heads);
        }

        private sealed class AnonymousComparableValues1 : ComparableValues
        {
            public void SetTopValue(int readerIndex, int docID)
            {
                // The merge sort visits each segment in non-decreasing docID order (consecutive documents
                // of the same block map to the same parent docID); we only ever scan forward, never seek,
                // so reads stay sequential even for block-compressed formats.
                if (!(docID >= lastDoc[readerIndex]))
                    Debug.Fail("out of order access: docID=" + docID + " < lastDoc=" + lastDoc[readerIndex]);
                if (!((lastDoc[readerIndex] = docID) >= 0))
                    Debug.Fail("(lastDoc[readerIndex]=docID)>=0");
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
            BinaryDocValues values = valuesProvider[reader];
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
            return ((docID1, docID2) =>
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
            });
        }

        public string GetProviderName()
        {
            return providerName;
        }
    }
}