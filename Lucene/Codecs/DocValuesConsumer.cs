using System.Collections;
using Lucene.Index;
using Lucene.Util;
using Lucene.Util.Packed;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Codecs;

/// <summary>
/// <para>
/// Abstract API that consumes numeric, binary and sorted docvalues. Concrete implementations of this
/// actually do "something" with the docvalues (write it into the index in a specific format).
/// </para>
/// <para>
/// The lifecycle is:
/// </para>
/// <list type="number">
/// <item><description>DocValuesConsumer is created by <see cref="DocValuesFormat.FieldsConsumer(SegmentWriteState)"/>.</description></item>
/// <item><description><c>AddNumericField</c>, <c>AddBinaryField</c>, <c>AddSortedField</c>, <c>AddSortedSetField</c>, or <c>AddSortedNumericField</c> are called for each Numeric, Binary,
///       Sorted, SortedSet, or SortedNumeric docvalues field. The API is a "pull" rather than
///       "push", and the implementation is free to iterate over the values multiple times (<c>IEnumerable.GetEnumerator()</c>).</description></item>
/// <item><description>After all fields are added, the consumer is <c>Dispose</c>d.</description></item>
/// </list>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class DocValuesConsumer : IDisposable
{
    /// <summary>
    /// Sole constructor. (For invocation by subclass constructors, typically implicit.)
    /// </summary>
    protected DocValuesConsumer()
    {
    }

    /// <summary>
    /// Writes numeric docvalues for a field.
    /// </summary>
    /// <param name = "field">field information</param>
    /// <param name = "valuesProducer">Numeric values to write.</param>
    /// <exception cref = "IOException">if an I/O error occurred.</exception>
    public abstract void AddNumericField(FieldInfo field, DocValuesProducer valuesProducer);
    /// <summary>
    /// Writes binary docvalues for a field.
    /// </summary>
    /// <param name = "field">field information</param>
    /// <param name = "valuesProducer">Binary values to write.</param>
    /// <exception cref = "IOException">if an I/O error occurred.</exception>
    public abstract void AddBinaryField(FieldInfo field, DocValuesProducer valuesProducer);
    /// <summary>
    /// Writes pre-sorted binary docvalues for a field.
    /// </summary>
    /// <param name = "field">field information</param>
    /// <param name = "valuesProducer">produces the values and ordinals to write</param>
    /// <exception cref = "IOException">if an I/O error occurred.</exception>
    public abstract void AddSortedField(FieldInfo field, DocValuesProducer valuesProducer);
    /// <summary>
    /// Writes pre-sorted numeric docvalues for a field
    /// </summary>
    /// <param name = "field">field information</param>
    /// <param name = "valuesProducer">produces the values to write</param>
    /// <exception cref = "IOException">if an I/O error occurred.</exception>
    public abstract void AddSortedNumericField(FieldInfo field, DocValuesProducer valuesProducer);
    /// <summary>
    /// Writes pre-sorted set docvalues for a field
    /// </summary>
    /// <param name = "field">field information</param>
    /// <param name = "valuesProducer">produces the values to write</param>
    /// <exception cref = "IOException">if an I/O error occurred.</exception>
    public abstract void AddSortedSetField(FieldInfo field, DocValuesProducer valuesProducer);
    /// <summary>
    /// Merges in the fields from the readers in <c>mergeState</c>. The default implementation
    /// calls <see cref="MergeNumericField"/>, <see cref="MergeBinaryField"/>, <see cref="MergeSortedField"/>, <see cref="MergeSortedSetField"/>, or <see cref="MergeSortedNumericField"/> for each field, depending on its
    /// type. Implementations can override this method for more sophisticated merging (bulk-byte
    /// copying, etc).
    /// </summary>
    public virtual void Merge(MergeState mergeState)
    {
        foreach (DocValuesProducer docValuesProducer in mergeState.docValuesProducers)
        {
            if (docValuesProducer != null)
            {
                mergeState.CheckAborted();
                docValuesProducer.CheckIntegrity(mergeState.oneMerge);
            }
        }

        foreach (FieldInfo mergeFieldInfo in mergeState.mergeFieldInfos)
        {
            DocValuesType type = mergeFieldInfo.GetDocValuesType();
            if (type != DocValuesType.NONE)
            {
                if (type == DocValuesType.NUMERIC)
                {
                    MergeNumericField(mergeFieldInfo, mergeState);
                }
                else if (type == DocValuesType.BINARY)
                {
                    MergeBinaryField(mergeFieldInfo, mergeState);
                }
                else if (type == DocValuesType.SORTED)
                {
                    MergeSortedField(mergeFieldInfo, mergeState);
                }
                else if (type == DocValuesType.SORTED_SET)
                {
                    MergeSortedSetField(mergeFieldInfo, mergeState);
                }
                else if (type == DocValuesType.SORTED_NUMERIC)
                {
                    MergeSortedNumericField(mergeFieldInfo, mergeState);
                }
                else
                {
                    throw new InvalidOperationException("type=" + type);
                }
            }
        }
    }

    /// <summary>
    /// Tracks state of one numeric sub-reader that we are merging
    /// </summary>
    private class NumericDocValuesSub : DocIDMerger<NumericDocValuesSub>.Sub
    {
        internal readonly NumericDocValues values;
        public NumericDocValuesSub(MergeState.DocMap docMap, NumericDocValues values) : base(docMap)
        {
            this.values = values;
            if (Asserts.Enabled && !(values.DocID() == -1))
                throw new InvalidOperationException("values.DocID()==-1");
        }

        public override int NextDoc()
        {
            return values.NextDoc();
        }
    }

    /// <summary>
    /// <para>
    /// Merges the numeric docvalues from <c>MergeState</c>.
    /// </para>
    /// <para>
    /// The default implementation calls <see cref="AddNumericField"/>, passing a DocValuesProducer that
    /// merges and filters deleted documents on the fly.
    /// </para>
    /// </summary>
    public virtual void MergeNumericField(FieldInfo mergeFieldInfo, MergeState mergeState)
    {
        AddNumericField(mergeFieldInfo, new AnonymousEmptyDocValuesProducer(mergeFieldInfo, mergeState));
    }

    private sealed class AnonymousEmptyDocValuesProducer : EmptyDocValuesProducer
    {
        private readonly FieldInfo mergeFieldInfo;
        private readonly MergeState mergeState;

        public AnonymousEmptyDocValuesProducer(FieldInfo mergeFieldInfo, MergeState mergeState)
        {
            this.mergeFieldInfo = mergeFieldInfo;
            this.mergeState = mergeState;
        }

        public override NumericDocValues GetNumeric(FieldInfo fieldInfo)
        {
            if (fieldInfo != mergeFieldInfo)
            {
                throw new ArgumentException("wrong fieldInfo");
            }

            return GetMergedNumericDocValues(mergeState, mergeFieldInfo);
        }
    }

    /// <summary>
    /// Returns a merged numeric doc values instance from all producers in the provided merge state.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    protected static NumericDocValues GetMergedNumericDocValues(MergeState mergeState, FieldInfo mergeFieldInfo)
    {
        IList<NumericDocValuesSub> subs = new List<NumericDocValuesSub>();
        if (Asserts.Enabled && !(mergeState.docMaps.Length == mergeState.docValuesProducers.Length))
            throw new InvalidOperationException("mergeState.docMaps.length==mergeState.docValuesProducers.length");
        for (int i = 0; i < mergeState.docValuesProducers.Length; i++)
        {
            NumericDocValues values = null;
            DocValuesProducer docValuesProducer = mergeState.docValuesProducers[i];
            if (docValuesProducer != null)
            {
                FieldInfo readerFieldInfo = mergeState.fieldInfos[i].FieldInfo(mergeFieldInfo.name);
                if (readerFieldInfo != null && readerFieldInfo.GetDocValuesType() == DocValuesType.NUMERIC)
                {
                    values = docValuesProducer.GetNumeric(readerFieldInfo);
                }
            }

            if (values != null)
            {
                subs.Add(new NumericDocValuesSub(mergeState.docMaps[i], values));
            }
        }

        return MergeNumericValues(subs, mergeState.needsIndexSort);
    }

    private static NumericDocValues MergeNumericValues(IList<NumericDocValuesSub> subs, bool indexIsSorted)
    {
        long cost = 0;
        foreach (NumericDocValuesSub sub in subs)
        {
            cost += sub.values.Cost();
        }

        long finalCost = cost;
        DocIDMerger<NumericDocValuesSub> docIDMerger = DocIDMerger<NumericDocValuesSub>.Of(subs, indexIsSorted);
        return new AnonymousNumericDocValues(docIDMerger, finalCost);
    }

    private sealed class AnonymousNumericDocValues : NumericDocValues
    {
        private int docID = -1;
        private NumericDocValuesSub current;
        public override int DocID()
        {
            return docID;
        }

        public override int NextDoc()
        {
            current = docIDMerger.Next();
            if (current == null)
            {
                docID = NO_MORE_DOCS;
            }
            else
            {
                docID = current.mappedDocID;
            }

            return docID;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override bool AdvanceExact(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost()
        {
            return finalCost;
        }

        public override long LongValue()
        {
            return current.values.LongValue();
        }

        private readonly DocIDMerger<NumericDocValuesSub> docIDMerger;
        private readonly long finalCost;
        public AnonymousNumericDocValues(DocIDMerger<NumericDocValuesSub> docIDMerger, long finalCost)
        {
            this.docIDMerger = docIDMerger;
            this.finalCost = finalCost;
        }
    }

    /// <summary>
    /// Tracks state of one binary sub-reader that we are merging
    /// </summary>
    private class BinaryDocValuesSub : DocIDMerger<BinaryDocValuesSub>.Sub
    {
        internal readonly BinaryDocValues values;
        public BinaryDocValuesSub(MergeState.DocMap docMap, BinaryDocValues values) : base(docMap)
        {
            this.values = values;
            if (Asserts.Enabled && !(values.DocID() == -1))
                throw new InvalidOperationException("values.DocID()==-1");
        }

        public override int NextDoc()
        {
            return values.NextDoc();
        }
    }

    /// <summary>
    /// <para>
    /// Merges the binary docvalues from <c>MergeState</c>.
    /// </para>
    /// <para>
    /// The default implementation calls <see cref="AddBinaryField"/>, passing a DocValuesProducer that
    /// merges and filters deleted documents on the fly.
    /// </para>
    /// </summary>
    public virtual void MergeBinaryField(FieldInfo mergeFieldInfo, MergeState mergeState)
    {
        AddBinaryField(mergeFieldInfo, new AnonymousEmptyDocValuesProducer1(mergeFieldInfo, mergeState));
    }

    private sealed class AnonymousEmptyDocValuesProducer1 : EmptyDocValuesProducer
    {
        private FieldInfo mergeFieldInfo;
        private MergeState mergeState;

        public AnonymousEmptyDocValuesProducer1(FieldInfo mergeFieldInfo, MergeState mergeState)
        {
            this.mergeFieldInfo = mergeFieldInfo;
            this.mergeState = mergeState;
        }

        public override BinaryDocValues GetBinary(FieldInfo fieldInfo)
        {
            if (fieldInfo != mergeFieldInfo)
            {
                throw new ArgumentException("wrong fieldInfo");
            }

            return GetMergedBinaryDocValues(mergeFieldInfo, mergeState);
        }
    }

    /// <summary>
    /// Returns a merged binary doc values instance from all producers in the provided merge state.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    protected static BinaryDocValues GetMergedBinaryDocValues(FieldInfo mergeFieldInfo, MergeState mergeState)
    {
        IList<BinaryDocValuesSub> subs = new List<BinaryDocValuesSub>();
        long cost = 0;
        for (int i = 0; i < mergeState.docValuesProducers.Length; i++)
        {
            BinaryDocValues values = null;
            DocValuesProducer docValuesProducer = mergeState.docValuesProducers[i];
            if (docValuesProducer != null)
            {
                FieldInfo readerFieldInfo = mergeState.fieldInfos[i].FieldInfo(mergeFieldInfo.name);
                if (readerFieldInfo != null && readerFieldInfo.GetDocValuesType() == DocValuesType.BINARY)
                {
                    values = docValuesProducer.GetBinary(readerFieldInfo);
                }
            }

            if (values != null)
            {
                cost += values.Cost();
                subs.Add(new BinaryDocValuesSub(mergeState.docMaps[i], values));
            }
        }

        DocIDMerger<BinaryDocValuesSub> docIDMerger = DocIDMerger<BinaryDocValuesSub>.Of(subs, mergeState.needsIndexSort);
        long finalCost = cost;
        return new AnonymousBinaryDocValues(docIDMerger, finalCost);
    }

    private sealed class AnonymousBinaryDocValues : BinaryDocValues
    {
        private BinaryDocValuesSub current;
        private int docID = -1;
        public override int DocID()
        {
            return docID;
        }

        public override int NextDoc()
        {
            current = docIDMerger.Next();
            if (current == null)
            {
                docID = NO_MORE_DOCS;
            }
            else
            {
                docID = current.mappedDocID;
            }

            return docID;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override bool AdvanceExact(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost()
        {
            return finalCost;
        }

        public override BytesRef BinaryValue()
        {
            return current.values.BinaryValue();
        }

        private readonly DocIDMerger<BinaryDocValuesSub> docIDMerger;
        private readonly long finalCost;
        public AnonymousBinaryDocValues(DocIDMerger<BinaryDocValuesSub> docIDMerger, long finalCost)
        {
            this.docIDMerger = docIDMerger;
            this.finalCost = finalCost;
        }
    }

    /// <summary>
    /// Tracks state of one sorted numeric sub-reader that we are merging
    /// </summary>
    private class SortedNumericDocValuesSub : DocIDMerger<SortedNumericDocValuesSub>.Sub
    {
        internal readonly SortedNumericDocValues values;
        public SortedNumericDocValuesSub(MergeState.DocMap docMap, SortedNumericDocValues values) : base(docMap)
        {
            this.values = values;
            if (Asserts.Enabled && !(values.DocID() == -1))
                throw new InvalidOperationException("values.DocID()==-1");
        }

        public override int NextDoc()
        {
            return values.NextDoc();
        }
    }

    /// <summary>
    /// <para>
    /// Merges the sorted docvalues from <c>toMerge</c>.
    /// </para>
    /// <para>
    /// The default implementation calls <see cref="AddSortedNumericField"/>, passing iterables that
    /// filter deleted documents.
    /// </para>
    /// </summary>
    public virtual void MergeSortedNumericField(FieldInfo mergeFieldInfo, MergeState mergeState)
    {
        AddSortedNumericField(mergeFieldInfo, new AnonymousEmptyDocValuesProducer2(mergeFieldInfo, mergeState));
    }

    private sealed class AnonymousEmptyDocValuesProducer2 : EmptyDocValuesProducer
    {
        private readonly FieldInfo mergeFieldInfo;
        private readonly MergeState mergeState;

        public AnonymousEmptyDocValuesProducer2(FieldInfo mergeFieldInfo, MergeState mergeState)
        {
            this.mergeFieldInfo = mergeFieldInfo;
            this.mergeState = mergeState;
        }

        public override SortedNumericDocValues GetSortedNumeric(FieldInfo fieldInfo)
        {
            if (fieldInfo != mergeFieldInfo)
            {
                throw new ArgumentException("wrong FieldInfo");
            }

            return GetMergedSortedNumericDocValues(mergeFieldInfo, mergeState);
        }
    }

    /// <summary>
    /// Returns a merged sorted numeric doc values instance from all producers in the provided merge
    /// state.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    protected static SortedNumericDocValues GetMergedSortedNumericDocValues(FieldInfo mergeFieldInfo, MergeState mergeState)
    {
        // We must make new iterators + DocIDMerger for each iterator:
        IList<SortedNumericDocValuesSub> subs = new List<SortedNumericDocValuesSub>();
        long cost = 0;
        bool allSingletons = true;
        for (int i = 0; i < mergeState.docValuesProducers.Length; i++)
        {
            DocValuesProducer docValuesProducer = mergeState.docValuesProducers[i];
            SortedNumericDocValues values = null;
            if (docValuesProducer != null)
            {
                FieldInfo readerFieldInfo = mergeState.fieldInfos[i].FieldInfo(mergeFieldInfo.name);
                if (readerFieldInfo != null && readerFieldInfo.GetDocValuesType() == DocValuesType.SORTED_NUMERIC)
                {
                    values = docValuesProducer.GetSortedNumeric(readerFieldInfo);
                }
            }

            if (values == null)
            {
                values = DocValues.EmptySortedNumeric();
            }

            cost += values.Cost();
            if (allSingletons && DocValues.UnwrapSingleton(values) == null)
            {
                allSingletons = false;
            }

            subs.Add(new SortedNumericDocValuesSub(mergeState.docMaps[i], values));
        }

        if (allSingletons)
        {
            // All subs are single-valued.
            // We specialize for that case since it makes it easier for codecs to optimize
            // for single-valued fields.
            IList<NumericDocValuesSub> singleValuedSubs = new List<NumericDocValuesSub>();
            foreach (SortedNumericDocValuesSub sub in subs)
            {
                NumericDocValues singleValuedValues = DocValues.UnwrapSingleton(sub.values);
                if (Asserts.Enabled && !(singleValuedValues != null))
                    throw new InvalidOperationException("singleValuedValues!=null");
                singleValuedSubs.Add(new NumericDocValuesSub(sub.docMap, singleValuedValues));
            }

            return DocValues.Singleton(MergeNumericValues(singleValuedSubs, mergeState.needsIndexSort));
        }

        long finalCost = cost;
        DocIDMerger<SortedNumericDocValuesSub> docIDMerger = DocIDMerger<SortedNumericDocValuesSub>.Of(subs, mergeState.needsIndexSort);
        return new AnonymousSortedNumericDocValues(docIDMerger, finalCost);
    }

    private sealed class AnonymousSortedNumericDocValues : SortedNumericDocValues
    {
        private int docID = -1;
        private SortedNumericDocValuesSub currentSub;
        public override int DocID()
        {
            return docID;
        }

        public override int NextDoc()
        {
            currentSub = docIDMerger.Next();
            if (currentSub == null)
            {
                docID = NO_MORE_DOCS;
            }
            else
            {
                docID = currentSub.mappedDocID;
            }

            return docID;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override bool AdvanceExact(int target)
        {
            throw new NotSupportedException();
        }

        public override int DocValueCount()
        {
            return currentSub.values.DocValueCount();
        }

        public override long Cost()
        {
            return finalCost;
        }

        public override long NextValue()
        {
            return currentSub.values.NextValue();
        }

        private readonly DocIDMerger<SortedNumericDocValuesSub> docIDMerger;
        private readonly long finalCost;
        public AnonymousSortedNumericDocValues(DocIDMerger<SortedNumericDocValuesSub> docIDMerger, long finalCost)
        {
            this.docIDMerger = docIDMerger;
            this.finalCost = finalCost;
        }
    }

    /// <summary>
    /// A merged <see cref="TermsEnum"/>. This helps avoid relying on the default terms enum, which calls
    /// <c>SortedDocValues.LookupOrd(int)</c> or <c>SortedSetDocValues.LookupOrd(long)</c> on every
    /// call to <c>TermsEnum.Next()</c>.
    /// </summary>
    private class MergedTermsEnum : BaseTermsEnum
    {
        private readonly TermsEnum[] subs;
        private readonly OrdinalMap ordinalMap;
        private readonly long valueCount;
        private long ord = -1;
        private BytesRef term;
        internal MergedTermsEnum(OrdinalMap ordinalMap, TermsEnum[] subs)
        {
            this.ordinalMap = ordinalMap;
            this.subs = subs;
            this.valueCount = ordinalMap.GetValueCount();
        }

        public override BytesRef Term()
        {
            return term;
        }

        public override long Ord()
        {
            return ord;
        }

        public override BytesRef Next()
        {
            if (++ord >= valueCount)
            {
                return null;
            }

            int subNum = ordinalMap.GetFirstSegmentNumber(ord);
            TermsEnum sub = subs[subNum];
            long subOrd = ordinalMap.GetFirstSegmentOrd(ord);
            do
            {
                term = sub.Next();
            }
            while (sub.Ord() < subOrd);
            if (Asserts.Enabled && !(sub.Ord() == subOrd))
                throw new InvalidOperationException("sub.Ord()==subOrd");
            return term;
        }

        public override AttributeSource Attributes()
        {
            throw new NotSupportedException();
        }

        public override TermsEnum.SeekStatus SeekCeil(BytesRef text)
        {
            throw new NotSupportedException();
        }

        public override void SeekExact(long ord)
        {
            throw new NotSupportedException();
        }

        public override int DocFreq()
        {
            throw new NotSupportedException();
        }

        public override long TotalTermFreq()
        {
            throw new NotSupportedException();
        }

        public override PostingsEnum Postings(PostingsEnum reuse, int flags)
        {
            throw new NotSupportedException();
        }

        public override ImpactsEnum Impacts(int flags)
        {
            throw new NotSupportedException();
        }

        public override TermState TermState()
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>
    /// Tracks state of one sorted sub-reader that we are merging
    /// </summary>
    internal class SortedDocValuesSub : DocIDMerger<SortedDocValuesSub>.Sub
    {
        internal readonly SortedDocValues values;
        internal readonly LongValues map;
        public SortedDocValuesSub(MergeState.DocMap docMap, SortedDocValues values, LongValues map) : base(docMap)
        {
            this.values = values;
            this.map = map;
            if (Asserts.Enabled && !(values.DocID() == -1))
                throw new InvalidOperationException("values.DocID()==-1");
        }

        public override int NextDoc()
        {
            return values.NextDoc();
        }
    }

    /// <summary>
    /// <para>
    /// Merges the sorted docvalues from <c>toMerge</c>.
    /// </para>
    /// <para>
    /// The default implementation calls <see cref="AddSortedField"/>, passing an Iterable that merges
    /// ordinals and values and filters deleted documents .
    /// </para>
    /// </summary>
    public virtual void MergeSortedField(FieldInfo fieldInfo, MergeState mergeState)
    {
        // step 1: iterate thru each sub and mark terms still in use
        // step 2: create ordinal map (this conceptually does the "merging")
        OrdinalMap map = CreateOrdinalMapForSortedDV(fieldInfo, mergeState);
        // step 3: add field
        AddSortedField(fieldInfo, new AnonymousEmptyDocValuesProducer3(fieldInfo, mergeState, map));
    }

    private sealed class AnonymousEmptyDocValuesProducer3 : EmptyDocValuesProducer
    {
        private FieldInfo fieldInfo;
        private MergeState mergeState;
        private OrdinalMap map;

        public AnonymousEmptyDocValuesProducer3(FieldInfo fieldInfo, MergeState mergeState, OrdinalMap map)
        {
            this.fieldInfo = fieldInfo;
            this.mergeState = mergeState;
            this.map = map;
        }

        public override SortedDocValues GetSorted(FieldInfo fieldInfoIn)
        {
            if (fieldInfoIn != fieldInfo)
            {
                throw new ArgumentException("wrong FieldInfo");
            }

            return GetMergedSortedSetDocValues(fieldInfo, mergeState, map);
        }
    }

    /// <summary>
    /// Returns a merged sorted doc values instance from all producers in the provided merge state.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    protected static OrdinalMap CreateOrdinalMapForSortedDV(FieldInfo fieldInfo, MergeState mergeState)
    {
        IList<SortedDocValues> toMerge = new List<SortedDocValues>();
        for (int i = 0; i < mergeState.docValuesProducers.Length; i++)
        {
            SortedDocValues values = null;
            DocValuesProducer docValuesProducer = mergeState.docValuesProducers[i];
            if (docValuesProducer != null)
            {
                FieldInfo readerFieldInfo = mergeState.fieldInfos[i].FieldInfo(fieldInfo.name);
                if (readerFieldInfo != null && readerFieldInfo.GetDocValuesType() == DocValuesType.SORTED)
                {
                    values = docValuesProducer.GetSorted(readerFieldInfo);
                }
            }

            if (values == null)
            {
                values = DocValues.EmptySorted();
            }

            toMerge.Add(values);
        }

        int numReaders = toMerge.Count;
        SortedDocValues[] dvs = toMerge.ToArray();
        TermsEnum[] liveTerms = new TermsEnum[dvs.Length];
        long[] weights = new long[liveTerms.Length];
        for (int sub = 0; sub < numReaders; sub++)
        {
            SortedDocValues dv = dvs[sub];
            IBits liveDocs = mergeState.liveDocs[sub];
            if (liveDocs == null)
            {
                liveTerms[sub] = dv.TermsEnum();
                weights[sub] = dv.GetValueCount();
            }
            else
            {
                LongBitSet bitset = new LongBitSet(dv.GetValueCount());
                int docID;
                while ((docID = dv.NextDoc()) != NO_MORE_DOCS)
                {
                    if (liveDocs[docID])
                    {
                        int ord = dv.OrdValue();
                        if (ord >= 0)
                        {
                            bitset.Set(ord);
                        }
                    }
                }

                liveTerms[sub] = new BitsFilteredTermsEnum(dv.TermsEnum(), bitset);
                weights[sub] = bitset.Cardinality();
            }
        }

        return OrdinalMap.Build(null, liveTerms, weights, PackedInts.COMPACT);
    }

    /// <summary>
    /// Returns a merged sorted doc values instance from all producers in the provided merge state.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    protected static SortedDocValues GetMergedSortedSetDocValues(FieldInfo fieldInfo, MergeState mergeState, OrdinalMap map)
    {
        // We must make new iterators + DocIDMerger for each iterator:
        IList<SortedDocValuesSub> subs = new List<SortedDocValuesSub>();
        for (int i = 0; i < mergeState.docValuesProducers.Length; i++)
        {
            SortedDocValues values = null;
            DocValuesProducer docValuesProducer = mergeState.docValuesProducers[i];
            if (docValuesProducer != null)
            {
                FieldInfo readerFieldInfo = mergeState.fieldInfos[i].FieldInfo(fieldInfo.name);
                if (readerFieldInfo != null && readerFieldInfo.GetDocValuesType() == DocValuesType.SORTED)
                {
                    values = docValuesProducer.GetSorted(readerFieldInfo);
                }
            }

            if (values == null)
            {
                values = DocValues.EmptySorted();
            }

            subs.Add(new SortedDocValuesSub(mergeState.docMaps[i], values, map.GetGlobalOrds(i)));
        }

        return MergeSortedValues(subs, mergeState, map);
    }

    /// <summary>
    /// Returns a merged sorted doc values instance from all producers in the provided merge state.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    internal static SortedDocValues MergeSortedValues(IList<SortedDocValuesSub> subs, MergeState mergeState, OrdinalMap map)
    {
        long cost = 0;
        foreach (SortedDocValuesSub sub in subs)
        {
            cost += sub.values.Cost();
        }

        long finalCost = cost;
        DocIDMerger<SortedDocValuesSub> docIDMerger = DocIDMerger<SortedDocValuesSub>.Of(subs, mergeState.needsIndexSort);
        return new AnonymousSortedDocValues(docIDMerger, finalCost, map, subs);
    }

    private sealed class AnonymousSortedDocValues : SortedDocValues
    {
        private int docID = -1;
        private SortedDocValuesSub current;
        public override int DocID()
        {
            return docID;
        }

        public override int NextDoc()
        {
            current = docIDMerger.Next();
            if (current == null)
            {
                docID = NO_MORE_DOCS;
            }
            else
            {
                docID = current.mappedDocID;
            }

            return docID;
        }

        public override int OrdValue()
        {
            int subOrd = current.values.OrdValue();
            if (Asserts.Enabled && !(subOrd != -1))
                throw new InvalidOperationException("subOrd!=-1");
            return (int)current.map[subOrd];
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override bool AdvanceExact(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost()
        {
            return finalCost;
        }

        public override int GetValueCount()
        {
            return (int)map.GetValueCount();
        }

        public override BytesRef LookupOrd(int ord)
        {
            int segmentNumber = map.GetFirstSegmentNumber(ord);
            int segmentOrd = (int)map.GetFirstSegmentOrd(ord);
            return subs[segmentNumber].values.LookupOrd(segmentOrd);
        }

        public override TermsEnum TermsEnum()
        {
            TermsEnum[] termsEnurmSubs = new TermsEnum[subs.Count];
            for (int sub = 0; sub < termsEnurmSubs.Length; ++sub)
            {
                termsEnurmSubs[sub] = subs[sub].values.TermsEnum();
            }

            return new MergedTermsEnum(map, termsEnurmSubs);
        }

        private readonly DocIDMerger<SortedDocValuesSub> docIDMerger;
        private readonly long finalCost;
        private readonly OrdinalMap map;
        private readonly IList<SortedDocValuesSub> subs;
        public AnonymousSortedDocValues(DocIDMerger<SortedDocValuesSub> docIDMerger, long finalCost, OrdinalMap map, IList<SortedDocValuesSub> subs)
        {
            this.docIDMerger = docIDMerger;
            this.finalCost = finalCost;
            this.map = map;
            this.subs = subs;
        }
    }

    /// <summary>
    /// Tracks state of one sorted set sub-reader that we are merging
    /// </summary>
    private class SortedSetDocValuesSub : DocIDMerger<SortedSetDocValuesSub>.Sub
    {
        internal readonly SortedSetDocValues values;
        internal readonly LongValues map;
        public SortedSetDocValuesSub(MergeState.DocMap docMap, SortedSetDocValues values, LongValues map) : base(docMap)
        {
            this.values = values;
            this.map = map;
            if (Asserts.Enabled && !(values.DocID() == -1))
                throw new InvalidOperationException("values.DocID()==-1");
        }

        public override int NextDoc()
        {
            return values.NextDoc();
        }

        public override string ToString()
        {
            return "SortedSetDocValuesSub(mappedDocID=" + mappedDocID + " values=" + values + ")";
        }
    }

    /// <summary>
    /// <para>
    /// Merges the sortedset docvalues from <c>toMerge</c>.
    /// </para>
    /// <para>
    /// The default implementation calls <see cref="AddSortedSetField"/>, passing an Iterable that merges
    /// ordinals and values and filters deleted documents .
    /// </para>
    /// </summary>
    public virtual void MergeSortedSetField(FieldInfo mergeFieldInfo, MergeState mergeState)
    {
        // step 1: iterate thru each sub and mark terms still in use
        // step 2: create ordinal map (this conceptually does the "merging")
        IList<SortedSetDocValues> toMerge = SelectLeavesToMerge(mergeFieldInfo, mergeState);
        OrdinalMap map = CreateOrdinalMapForSortedSetDV(toMerge, mergeState);
        // step 3: add field
        AddSortedSetField(mergeFieldInfo, new AnonymousEmptyDocValuesProducer4(mergeFieldInfo, mergeState, map, toMerge));
    }

    private sealed class AnonymousEmptyDocValuesProducer4 : EmptyDocValuesProducer
    {
        private FieldInfo mergeFieldInfo;
        private MergeState mergeState;
        private OrdinalMap map;
        private IList<SortedSetDocValues> toMerge;

        public AnonymousEmptyDocValuesProducer4(FieldInfo mergeFieldInfo, MergeState mergeState, OrdinalMap map, IList<SortedSetDocValues> toMerge)
        {
            this.mergeFieldInfo = mergeFieldInfo;
            this.mergeState = mergeState;
            this.map = map;
            this.toMerge = toMerge;
        }

        public override SortedSetDocValues GetSortedSet(FieldInfo fieldInfo)
        {
            if (fieldInfo != mergeFieldInfo)
            {
                throw new ArgumentException("wrong FieldInfo");
            }

            return GetMergedSortedSetDocValues(mergeFieldInfo, mergeState, map, toMerge);
        }
    }

    /// <summary>
    /// Creates an ordinal map based on the provided sorted set doc values to merges
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    protected static OrdinalMap CreateOrdinalMapForSortedSetDV(IList<SortedSetDocValues> toMerge, MergeState mergeState)
    {
        TermsEnum[] liveTerms = new TermsEnum[toMerge.Count];
        long[] weights = new long[liveTerms.Length];
        for (int sub = 0; sub < liveTerms.Length; sub++)
        {
            SortedSetDocValues dv = toMerge[sub];
            IBits liveDocs = mergeState.liveDocs[sub];
            if (liveDocs == null)
            {
                liveTerms[sub] = dv.TermsEnum();
                weights[sub] = dv.GetValueCount();
            }
            else
            {
                LongBitSet bitset = new LongBitSet(dv.GetValueCount());
                int docID;
                while ((docID = dv.NextDoc()) != NO_MORE_DOCS)
                {
                    if (liveDocs[docID])
                    {
                        for (int i = 0; i < dv.DocValueCount(); i++)
                        {
                            bitset.Set(dv.NextOrd());
                        }
                    }
                }

                liveTerms[sub] = new BitsFilteredTermsEnum(dv.TermsEnum(), bitset);
                weights[sub] = bitset.Cardinality();
            }
        }

        return OrdinalMap.Build(null, liveTerms, weights, PackedInts.COMPACT);
    }

    /// <summary>
    /// Selects the sorted set doc values to merge.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    protected static IList<SortedSetDocValues> SelectLeavesToMerge(FieldInfo mergeFieldInfo, MergeState mergeState)
    {
        IList<SortedSetDocValues> toMerge = new List<SortedSetDocValues>();
        for (int i = 0; i < mergeState.docValuesProducers.Length; i++)
        {
            SortedSetDocValues values = null;
            DocValuesProducer docValuesProducer = mergeState.docValuesProducers[i];
            if (docValuesProducer != null)
            {
                FieldInfo fieldInfo = mergeState.fieldInfos[i].FieldInfo(mergeFieldInfo.name);
                if (fieldInfo != null && fieldInfo.GetDocValuesType() == DocValuesType.SORTED_SET)
                {
                    values = docValuesProducer.GetSortedSet(fieldInfo);
                }
            }

            if (values == null)
            {
                values = DocValues.EmptySortedSet();
            }

            toMerge.Add(values);
        }

        return toMerge;
    }

    /// <summary>
    /// Returns a sorted set doc values instance from all producers in the provided merge state.
    /// </summary>
    /// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
    protected static SortedSetDocValues GetMergedSortedSetDocValues(FieldInfo mergeFieldInfo, MergeState mergeState, OrdinalMap map, IList<SortedSetDocValues> toMerge)
    {
        // We must make new iterators + DocIDMerger for each iterator:
        IList<SortedSetDocValuesSub> subs = new List<SortedSetDocValuesSub>();
        long cost = 0;
        bool allSingletons = true;
        for (int i = 0; i < mergeState.docValuesProducers.Length; i++)
        {
            SortedSetDocValues values = null;
            DocValuesProducer docValuesProducer = mergeState.docValuesProducers[i];
            if (docValuesProducer != null)
            {
                FieldInfo readerFieldInfo = mergeState.fieldInfos[i].FieldInfo(mergeFieldInfo.name);
                if (readerFieldInfo != null && readerFieldInfo.GetDocValuesType() == DocValuesType.SORTED_SET)
                {
                    values = docValuesProducer.GetSortedSet(readerFieldInfo);
                }
            }

            if (values == null)
            {
                values = DocValues.EmptySortedSet();
            }

            cost += values.Cost();
            if (allSingletons && DocValues.UnwrapSingleton(values) == null)
            {
                allSingletons = false;
            }

            subs.Add(new SortedSetDocValuesSub(mergeState.docMaps[i], values, map.GetGlobalOrds(i)));
        }

        if (allSingletons)
        {
            // All subs are single-valued.
            // We specialize for that case since it makes it easier for codecs to optimize
            // for single-valued fields.
            IList<SortedDocValuesSub> singleValuedSubs = new List<SortedDocValuesSub>();
            foreach (SortedSetDocValuesSub sub in subs)
            {
                SortedDocValues singleValuedValues = DocValues.UnwrapSingleton(sub.values);
                if (Asserts.Enabled && !(singleValuedValues != null))
                    throw new InvalidOperationException("singleValuedValues!=null");
                singleValuedSubs.Add(new SortedDocValuesSub(sub.docMap, singleValuedValues, sub.map));
            }

            return DocValues.Singleton(MergeSortedValues(singleValuedSubs, mergeState, map));
        }

        DocIDMerger<SortedSetDocValuesSub> docIDMerger = DocIDMerger<SortedSetDocValuesSub>.Of(subs, mergeState.needsIndexSort);
        long finalCost = cost;
        return new AnonymousSortedSetDocValues(docIDMerger, finalCost, map, toMerge);
    }

    private sealed class AnonymousSortedSetDocValues : SortedSetDocValues
    {
        private int docID = -1;
        private SortedSetDocValuesSub currentSub;
        public override int DocID()
        {
            return docID;
        }

        public override int NextDoc()
        {
            currentSub = docIDMerger.Next();
            if (currentSub == null)
            {
                docID = NO_MORE_DOCS;
            }
            else
            {
                docID = currentSub.mappedDocID;
            }

            return docID;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override bool AdvanceExact(int target)
        {
            throw new NotSupportedException();
        }

        public override long NextOrd()
        {
            long subOrd = currentSub.values.NextOrd();
            return currentSub.map[subOrd];
        }

        public override int DocValueCount()
        {
            return currentSub.values.DocValueCount();
        }

        public override long Cost()
        {
            return finalCost;
        }

        public override BytesRef LookupOrd(long ord)
        {
            int segmentNumber = map.GetFirstSegmentNumber(ord);
            long segmentOrd = map.GetFirstSegmentOrd(ord);
            return toMerge[segmentNumber].LookupOrd(segmentOrd);
        }

        public override long GetValueCount()
        {
            return map.GetValueCount();
        }

        public override TermsEnum TermsEnum()
        {
            TermsEnum[] subs = new TermsEnum[toMerge.Count];
            for (int sub = 0; sub < subs.Length; ++sub)
            {
                subs[sub] = toMerge[sub].TermsEnum();
            }

            return new MergedTermsEnum(map, subs);
        }

        private readonly OrdinalMap map;
        private readonly DocIDMerger<SortedSetDocValuesSub> docIDMerger;
        private readonly long finalCost;
        private readonly IList<SortedSetDocValues> toMerge;
        public AnonymousSortedSetDocValues(DocIDMerger<SortedSetDocValuesSub> docIDMerger, long finalCost, OrdinalMap map, IList<SortedSetDocValues> toMerge)
        {
            this.map = map;
            this.docIDMerger = docIDMerger;
            this.finalCost = finalCost;
            this.toMerge = toMerge;
        }
    }

    // TODO: seek-by-ord to nextSetBit
    internal class BitsFilteredTermsEnum : FilteredTermsEnum
    {
        internal readonly LongBitSet liveTerms;
        internal BitsFilteredTermsEnum(TermsEnum @in, LongBitSet liveTerms) : base(@in, false)
        {
            if (Asserts.Enabled && !(liveTerms != null))
                throw new InvalidOperationException("liveTerms!=null");
            this.liveTerms = liveTerms;
        }

        protected override AcceptStatus Accept(BytesRef term)
        {
            if (liveTerms[Ord()])
            {
                return AcceptStatus.YES;
            }
            else
            {
                return AcceptStatus.NO;
            }
        }
    }

    /// <summary>
    /// Helper: returns true if the given docToValue count contains only at most one value
    /// </summary>
    public static bool IsSingleValued(IEnumerable<Number> docToValueCount)
    {
        foreach (Number count in docToValueCount)
        {
            if (count.LongValue() > 1)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Helper: returns single-valued view, using <c>missingValue</c> when count is zero
    /// </summary>
    public static IEnumerable<Number> SingletonView(IEnumerable<Number> docToValueCount, IEnumerable<Number> values, Number missingValue)
    {
        if (Asserts.Enabled && !IsSingleValued(docToValueCount))
            throw new InvalidOperationException("IsSingleValued(docToValueCount)");
        return new AnonymousIEnumerable(docToValueCount, values, missingValue);
    }

    public abstract void Dispose();

    private sealed class AnonymousIEnumerator : JavaIteratorAdapter<Number>
    {
        public override bool HasNext()
        {
            return countIterator.HasNext();
        }

        public override Number Next()
        {
            int count = countIterator.Next().IntValue();
            if (count == 0)
            {
                return missingValue;
            }
            else
            {
                return valuesIterator.Next();
            }
        }

        public void Remove()
        {
            throw new NotSupportedException();
        }

        private readonly IPeekableEnumerator<Number> countIterator;
        private readonly IEnumerator<Number> valuesIterator;
        private readonly Number missingValue;

        public AnonymousIEnumerator(IPeekableEnumerator<Number> countIterator, IEnumerator<Number> valuesIterator, Number missingValue)
        {
            this.countIterator = countIterator;
            this.valuesIterator = valuesIterator;
            this.missingValue = missingValue;
        }
    }

    private sealed class AnonymousIEnumerable : IEnumerable<Number>
    {
        public IEnumerator<Number> GetEnumerator()
        {
            IPeekableEnumerator<Number> countIterator = docToValueCount.GetEnumerator().AsPeekable();
            IEnumerator<Number> valuesIterator = values.GetEnumerator();
            return new AnonymousIEnumerator(countIterator, valuesIterator, missingValue);
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }

        private readonly IEnumerable<Number> docToValueCount;
        private readonly IEnumerable<Number> values;
        private readonly Number missingValue;

        public AnonymousIEnumerable(IEnumerable<Number> docToValueCount, IEnumerable<Number> values, Number missingValue)
        {
            this.docToValueCount = docToValueCount;
            this.values = values;
            this.missingValue = missingValue;
        }
    }
}
