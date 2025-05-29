using static Org.Apache.Lucene.Search.DocIdSetIterator;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Packed;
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

namespace Org.Apache.Lucene.Index;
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
    /// different segments
    /// </summary>
    /// <param name = "readers">the readers to be merged</param>
    ComparableProvider[] GetComparableProviders(IList<LeafReader> readers);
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
        Org.Apache.Lucene.Index.NumericDocValues this[Org.Apache.Lucene.Index.LeafReader reader]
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
        Org.Apache.Lucene.Index.SortedDocValues this[Org.Apache.Lucene.Index.LeafReader reader]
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
    internal sealed class IntSorter : Org.Apache.Lucene.Index.IndexSorter
    {
        private readonly int missingValue;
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

            return ((docID1, docID2) => reverseMul * Integer.Compare(values[docID1], values[docID2]));
        }

        public string GetProviderName()
        {
            return providerName;
        }
    }

    /// <summary>
    /// Sorts documents based on long values from a NumericDocValues instance
    /// </summary>
    internal sealed class LongSorter : Org.Apache.Lucene.Index.IndexSorter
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

            return ((docID1, docID2) => reverseMul * Long.Compare(values[docID1], values[docID2]));
        }

        public string GetProviderName()
        {
            return providerName;
        }
    }

    /// <summary>
    /// Sorts documents based on float values from a NumericDocValues instance
    /// </summary>
    internal sealed class FloatSorter : Org.Apache.Lucene.Index.IndexSorter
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
            int missValueBits = Float.FloatToIntBits(missingValue != null ? missingValue : 0.0F);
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

                values[docID] = Float.IntBitsToFloat((int)(dvs.LongValue()));
            }

            return ((docID1, docID2) => reverseMul * Float.Compare(values[docID1], values[docID2]));
        }

        public string GetProviderName()
        {
            return providerName;
        }
    }

    /// <summary>
    /// Sorts documents based on double values from a NumericDocValues instance
    /// </summary>
    internal sealed class DoubleSorter : Org.Apache.Lucene.Index.IndexSorter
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

            return ((docID1, docID2) => reverseMul * Double.Compare(values[docID1], values[docID2]));
        }

        public string GetProviderName()
        {
            return providerName;
        }
    }

    /// <summary>
    /// Sorts documents based on terms from a SortedDocValues instance
    /// </summary>
    internal sealed class StringSorter : Org.Apache.Lucene.Index.IndexSorter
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
                Org.Apache.Lucene.Util.LongValues globalOrds = ordinalMap.GetGlobalOrds(readerIndex);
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

            return ((docID1, docID2) => reverseMul * Integer.Compare(ords[docID1], ords[docID2]));
        }

        public string GetProviderName()
        {
            return providerName;
        }
    }
}