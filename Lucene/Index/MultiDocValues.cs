using Lucene.Util;
using Lucene.Util.Packed;

namespace Lucene.Index;

/// <summary>
/// <para>
/// A wrapper for CompositeIndexReader providing access to DocValues.
/// </para>
/// <para>
/// <b>NOTE</b>: for multi readers, you'll get better performance by gathering the sub readers
/// using <see cref="IndexReader.Context"/> to get the atomic leaves and then operate per-LeafReader,
/// instead of using this class.
/// </para>
/// <para>
/// <b>NOTE</b>: This is very costly.
/// </para>
/// </summary>
/// <remarks>
/// <para>This API is experimental and might change in incompatible ways in the next release.</para>
/// <para>This API is for internal purposes only and might change in incompatible ways in the next release.</para>
/// </remarks>
public class MultiDocValues
{
    /// <summary>
    /// No instantiation
    /// </summary>
    private MultiDocValues()
    {
    }

    /// <summary>
    /// <para>
    /// Returns a NumericDocValues for a reader's norms (potentially merging on-the-fly).
    /// </para>
    /// <para>
    /// This is a slow way to access normalization values. Instead, access them per-segment with
    /// <see cref="LeafReader.GetNormValues(string)"/>
    /// </para>
    /// </summary>
    public static NumericDocValues GetNormValues(IndexReader r, string field)
    {
        IList<LeafReaderContext> leaves = r.Leaves;
        int size = leaves.Count;
        if (size == 0)
        {
            return null;
        }
        else if (size == 1)
        {
            return leaves[0].Reader.GetNormValues(field);
        }

        // Check if any of the leaf reader which has this field has norms.
        bool normFound = false;
        foreach (LeafReaderContext leaf in leaves)
        {
            LeafReader reader = leaf.Reader;
            FieldInfo info = reader.FieldInfos.GetFieldInfo(field);
            if (info != null && info.HasNorms)
            {
                normFound = true;
                break;
            }
        }

        if (normFound == false)
        {
            return null;
        }

        return new AnonymousNumericDocValues(leaves, field);
    }

    private sealed class AnonymousNumericDocValues : NumericDocValues
    {
        private int nextLeaf;
        private NumericDocValues currentValues;
        private LeafReaderContext currentLeaf;
        private int docID = -1;
        public override int NextDoc()
        {
            while (true)
            {
                if (currentValues == null)
                {
                    if (nextLeaf == leaves.Count)
                    {
                        docID = NoMoreDocs;
                        return docID;
                    }

                    currentLeaf = leaves[nextLeaf];
                    currentValues = currentLeaf.Reader.GetNormValues(field);
                    nextLeaf++;
                    continue;
                }

                int newDocID = currentValues.NextDoc();
                if (newDocID == NoMoreDocs)
                {
                    currentValues = null;
                }
                else
                {
                    docID = currentLeaf.DocBase + newDocID;
                    return docID;
                }
            }
        }

        public override int DocID => docID;

        public override int Advance(int targetDocID)
        {
            if (targetDocID <= docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.GetSubIndex(targetDocID, leaves);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == leaves.Count)
                {
                    currentValues = null;
                    docID = NoMoreDocs;
                    return docID;
                }

                currentLeaf = leaves[readerIndex];
                currentValues = currentLeaf.Reader.GetNormValues(field);
                if (currentValues == null)
                {
                    return NextDoc();
                }

                nextLeaf = readerIndex + 1;
            }

            int newDocID = currentValues.Advance(targetDocID - currentLeaf.DocBase);
            if (newDocID == NoMoreDocs)
            {
                currentValues = null;
                return NextDoc();
            }
            else
            {
                docID = currentLeaf.DocBase + newDocID;
                return docID;
            }
        }

        public override bool AdvanceExact(int targetDocID)
        {
            if (targetDocID < docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.GetSubIndex(targetDocID, leaves);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == leaves.Count)
                {
                    throw new ArgumentException("Out of range: " + targetDocID);
                }

                currentLeaf = leaves[readerIndex];
                currentValues = currentLeaf.Reader.GetNormValues(field);
                nextLeaf = readerIndex + 1;
            }

            docID = targetDocID;
            if (currentValues == null)
            {
                return false;
            }

            return currentValues.AdvanceExact(targetDocID - currentLeaf.DocBase);
        }

        public override long LongValue => currentValues.LongValue;

        public override long Cost
        {
            get
            {
                // TODO
                return 0;
            }
        }

        private readonly IList<LeafReaderContext> leaves;
        private readonly string field;
        public AnonymousNumericDocValues(IList<LeafReaderContext> leaves, string field)
        {
            this.leaves = leaves;
            this.field = field;
        }
    }

    /// <summary>
    /// Returns a NumericDocValues for a reader's docvalues (potentially merging on-the-fly)
    /// </summary>
    public static NumericDocValues GetNumericValues(IndexReader r, string field)
    {
        IList<LeafReaderContext> leaves = r.Leaves;
        int size = leaves.Count;
        if (size == 0)
        {
            return null;
        }
        else if (size == 1)
        {
            return leaves[0].Reader.GetNumericDocValues(field);
        }

        bool anyReal = false;
        foreach (LeafReaderContext leaf in leaves)
        {
            FieldInfo fieldInfo = leaf.Reader.FieldInfos.GetFieldInfo(field);
            if (fieldInfo != null)
            {
                DocValuesType dvType = fieldInfo.DocValuesType;
                if (dvType == DocValuesType.Numeric)
                {
                    anyReal = true;
                    break;
                }
            }
        }

        if (anyReal == false)
        {
            return null;
        }

        return new AnonymousNumericDocValues1(leaves, field);
    }

    private sealed class AnonymousNumericDocValues1 : NumericDocValues
    {
        private int nextLeaf;
        private NumericDocValues currentValues;
        private LeafReaderContext currentLeaf;
        private int docID = -1;
        public override int DocID => docID;

        public override int NextDoc()
        {
            while (true)
            {
                while (currentValues == null)
                {
                    if (nextLeaf == leaves.Count)
                    {
                        docID = NoMoreDocs;
                        return docID;
                    }

                    currentLeaf = leaves[nextLeaf];
                    currentValues = currentLeaf.Reader.GetNumericDocValues(field);
                    nextLeaf++;
                }

                int newDocID = currentValues.NextDoc();
                if (newDocID == NoMoreDocs)
                {
                    currentValues = null;
                }
                else
                {
                    docID = currentLeaf.DocBase + newDocID;
                    return docID;
                }
            }
        }

        public override int Advance(int targetDocID)
        {
            if (targetDocID <= docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.GetSubIndex(targetDocID, leaves);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == leaves.Count)
                {
                    currentValues = null;
                    docID = NoMoreDocs;
                    return docID;
                }

                currentLeaf = leaves[readerIndex];
                currentValues = currentLeaf.Reader.GetNumericDocValues(field);
                nextLeaf = readerIndex + 1;
                if (currentValues == null)
                {
                    return NextDoc();
                }
            }

            int newDocID = currentValues.Advance(targetDocID - currentLeaf.DocBase);
            if (newDocID == NoMoreDocs)
            {
                currentValues = null;
                return NextDoc();
            }
            else
            {
                docID = currentLeaf.DocBase + newDocID;
                return docID;
            }
        }

        public override bool AdvanceExact(int targetDocID)
        {
            if (targetDocID < docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.GetSubIndex(targetDocID, leaves);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == leaves.Count)
                {
                    throw new ArgumentException("Out of range: " + targetDocID);
                }

                currentLeaf = leaves[readerIndex];
                currentValues = currentLeaf.Reader.GetNumericDocValues(field);
                nextLeaf = readerIndex + 1;
            }

            docID = targetDocID;
            if (currentValues == null)
            {
                return false;
            }

            return currentValues.AdvanceExact(targetDocID - currentLeaf.DocBase);
        }

        public override long LongValue => currentValues.LongValue;

        public override long Cost
        {
            get
            {
                // TODO
                return 0;
            }
        }

        private readonly IList<LeafReaderContext> leaves;
        private readonly string field;
        public AnonymousNumericDocValues1(IList<LeafReaderContext> leaves, string field)
        {
            this.leaves = leaves;
            this.field = field;
        }
    }

    /// <summary>
    /// Returns a BinaryDocValues for a reader's docvalues (potentially merging on-the-fly)
    /// </summary>
    public static BinaryDocValues GetBinaryValues(IndexReader r, string field)
    {
        IList<LeafReaderContext> leaves = r.Leaves;
        int size = leaves.Count;
        if (size == 0)
        {
            return null;
        }
        else if (size == 1)
        {
            return leaves[0].Reader.GetBinaryDocValues(field);
        }

        bool anyReal = false;
        foreach (LeafReaderContext leaf in leaves)
        {
            FieldInfo fieldInfo = leaf.Reader.FieldInfos.GetFieldInfo(field);
            if (fieldInfo != null)
            {
                DocValuesType dvType = fieldInfo.DocValuesType;
                if (dvType == DocValuesType.Binary)
                {
                    anyReal = true;
                    break;
                }
            }
        }

        if (anyReal == false)
        {
            return null;
        }

        return new AnonymousBinaryDocValues(leaves, field);
    }

    private sealed class AnonymousBinaryDocValues : BinaryDocValues
    {
        private int nextLeaf;
        private BinaryDocValues currentValues;
        private LeafReaderContext currentLeaf;
        private int docID = -1;
        public override int NextDoc()
        {
            while (true)
            {
                while (currentValues == null)
                {
                    if (nextLeaf == leaves.Count)
                    {
                        docID = NoMoreDocs;
                        return docID;
                    }

                    currentLeaf = leaves[nextLeaf];
                    currentValues = currentLeaf.Reader.GetBinaryDocValues(field);
                    nextLeaf++;
                }

                int newDocID = currentValues.NextDoc();
                if (newDocID == NoMoreDocs)
                {
                    currentValues = null;
                }
                else
                {
                    docID = currentLeaf.DocBase + newDocID;
                    return docID;
                }
            }
        }

        public override int DocID => docID;

        public override int Advance(int targetDocID)
        {
            if (targetDocID <= docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.GetSubIndex(targetDocID, leaves);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == leaves.Count)
                {
                    currentValues = null;
                    docID = NoMoreDocs;
                    return docID;
                }

                currentLeaf = leaves[readerIndex];
                currentValues = currentLeaf.Reader.GetBinaryDocValues(field);
                nextLeaf = readerIndex + 1;
                if (currentValues == null)
                {
                    return NextDoc();
                }
            }

            int newDocID = currentValues.Advance(targetDocID - currentLeaf.DocBase);
            if (newDocID == NoMoreDocs)
            {
                currentValues = null;
                return NextDoc();
            }
            else
            {
                docID = currentLeaf.DocBase + newDocID;
                return docID;
            }
        }

        public override bool AdvanceExact(int targetDocID)
        {
            if (targetDocID < docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.GetSubIndex(targetDocID, leaves);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == leaves.Count)
                {
                    throw new ArgumentException("Out of range: " + targetDocID);
                }

                currentLeaf = leaves[readerIndex];
                currentValues = currentLeaf.Reader.GetBinaryDocValues(field);
                nextLeaf = readerIndex + 1;
            }

            docID = targetDocID;
            if (currentValues == null)
            {
                return false;
            }

            return currentValues.AdvanceExact(targetDocID - currentLeaf.DocBase);
        }

        public override BytesRef BinaryValue => currentValues.BinaryValue;

        public override long Cost
        {
            get
            {
                // TODO
                return 0;
            }
        }

        private readonly IList<LeafReaderContext> leaves;
        private readonly string field;
        public AnonymousBinaryDocValues(IList<LeafReaderContext> leaves, string field)
        {
            this.leaves = leaves;
            this.field = field;
        }
    }

    /// <summary>
    /// <para>
    /// Returns a SortedNumericDocValues for a reader's docvalues (potentially merging on-the-fly)
    /// </para>
    /// <para>
    /// This is a slow way to access sorted numeric values. Instead, access them per-segment with
    /// <see cref="LeafReader.GetSortedNumericDocValues(string)"/>
    /// </para>
    /// </summary>
    public static SortedNumericDocValues GetSortedNumericValues(IndexReader r, string field)
    {
        IList<LeafReaderContext> leaves = r.Leaves;
        int size = leaves.Count;
        if (size == 0)
        {
            return null;
        }
        else if (size == 1)
        {
            return leaves[0].Reader.GetSortedNumericDocValues(field);
        }

        bool anyReal = false;
        SortedNumericDocValues[] values = new SortedNumericDocValues[size];
        long totalCost = 0;
        for (int i = 0; i < size; i++)
        {
            LeafReaderContext context = leaves[i];
            SortedNumericDocValues v = context.Reader.GetSortedNumericDocValues(field);
            if (v == null)
            {
                v = DocValues.EmptySortedNumeric();
            }
            else
            {
                anyReal = true;
            }

            values[i] = v;
            totalCost += v.Cost;
        }

        if (anyReal == false)
        {
            return null;
        }

        long finalTotalCost = totalCost;
        return new AnonymousSortedNumericDocValues(leaves, values, finalTotalCost);
    }

    private sealed class AnonymousSortedNumericDocValues : SortedNumericDocValues
    {
        private int nextLeaf;
        private SortedNumericDocValues currentValues;
        private LeafReaderContext currentLeaf;
        private int docID = -1;
        public override int NextDoc()
        {
            while (true)
            {
                if (currentValues == null)
                {
                    if (nextLeaf == leaves.Count)
                    {
                        docID = NoMoreDocs;
                        return docID;
                    }

                    currentLeaf = leaves[nextLeaf];
                    currentValues = values[nextLeaf];
                    nextLeaf++;
                }

                int newDocID = currentValues.NextDoc();
                if (newDocID == NoMoreDocs)
                {
                    currentValues = null;
                }
                else
                {
                    docID = currentLeaf.DocBase + newDocID;
                    return docID;
                }
            }
        }

        public override int DocID => docID;

        public override int Advance(int targetDocID)
        {
            if (targetDocID <= docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.GetSubIndex(targetDocID, leaves);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == leaves.Count)
                {
                    currentValues = null;
                    docID = NoMoreDocs;
                    return docID;
                }

                currentLeaf = leaves[readerIndex];
                currentValues = values[readerIndex];
                nextLeaf = readerIndex + 1;
            }

            int newDocID = currentValues.Advance(targetDocID - currentLeaf.DocBase);
            if (newDocID == NoMoreDocs)
            {
                currentValues = null;
                return NextDoc();
            }
            else
            {
                docID = currentLeaf.DocBase + newDocID;
                return docID;
            }
        }

        public override bool AdvanceExact(int targetDocID)
        {
            if (targetDocID < docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.GetSubIndex(targetDocID, leaves);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == leaves.Count)
                {
                    throw new ArgumentException("Out of range: " + targetDocID);
                }

                currentLeaf = leaves[readerIndex];
                currentValues = values[readerIndex];
                nextLeaf = readerIndex + 1;
            }

            docID = targetDocID;
            if (currentValues == null)
            {
                return false;
            }

            return currentValues.AdvanceExact(targetDocID - currentLeaf.DocBase);
        }

        public override long Cost => finalTotalCost;

        public override int DocValueCount => currentValues.DocValueCount;

        public override long NextValue()
        {
            return currentValues.NextValue();
        }

        private readonly IList<LeafReaderContext> leaves;
        private readonly SortedNumericDocValues[] values;
        private readonly long finalTotalCost;
        public AnonymousSortedNumericDocValues(IList<LeafReaderContext> leaves, SortedNumericDocValues[] values, long finalTotalCost)
        {
            this.leaves = leaves;
            this.values = values;
            this.finalTotalCost = finalTotalCost;
        }
    }

    /// <summary>
    /// <para>
    /// Returns a SortedDocValues for a reader's docvalues (potentially doing extremely slow things).
    /// </para>
    /// <para>
    /// This is an extremely slow way to access sorted values. Instead, access them per-segment with
    /// <see cref="LeafReader.GetSortedDocValues(string)"/>
    /// </para>
    /// </summary>
    public static SortedDocValues GetSortedValues(IndexReader r, string field)
    {
        IList<LeafReaderContext> leaves = r.Leaves;
        int size = leaves.Count;
        if (size == 0)
        {
            return null;
        }
        else if (size == 1)
        {
            return leaves[0].Reader.GetSortedDocValues(field);
        }

        bool anyReal = false;
        SortedDocValues[] values = new SortedDocValues[size];
        int[] starts = new int[size + 1];
        long totalCost = 0;
        for (int i = 0; i < size; i++)
        {
            LeafReaderContext context = leaves[i];
            SortedDocValues v = context.Reader.GetSortedDocValues(field);
            if (v == null)
            {
                v = DocValues.EmptySorted();
            }
            else
            {
                anyReal = true;
                totalCost += v.Cost;
            }

            values[i] = v;
            starts[i] = context.DocBase;
        }

        starts[size] = r.MaxDoc;
        if (anyReal == false)
        {
            return null;
        }
        else
        {
            IndexReader.ICacheHelper cacheHelper = r.ReaderCacheHelper;
            IndexReader.CacheKey owner = cacheHelper == null ? null : cacheHelper.Key;
            OrdinalMap mapping = OrdinalMap.Build(owner, values, PackedInts.Default);
            return new MultiSortedDocValues(values, starts, mapping, totalCost);
        }
    }

    /// <summary>
    /// <para>
    /// Returns a SortedSetDocValues for a reader's docvalues (potentially doing extremely slow
    /// things).
    /// </para>
    /// <para>
    /// This is an extremely slow way to access sorted values. Instead, access them per-segment with
    /// <see cref="LeafReader.GetSortedSetDocValues(string)"/>
    /// </para>
    /// </summary>
    public static SortedSetDocValues GetSortedSetValues(IndexReader r, string field)
    {
        IList<LeafReaderContext> leaves = r.Leaves;
        int size = leaves.Count;
        if (size == 0)
        {
            return null;
        }
        else if (size == 1)
        {
            return leaves[0].Reader.GetSortedSetDocValues(field);
        }

        bool anyReal = false;
        SortedSetDocValues[] values = new SortedSetDocValues[size];
        int[] starts = new int[size + 1];
        long totalCost = 0;
        for (int i = 0; i < size; i++)
        {
            LeafReaderContext context = leaves[i];
            SortedSetDocValues v = context.Reader.GetSortedSetDocValues(field);
            if (v == null)
            {
                v = DocValues.EmptySortedSet();
            }
            else
            {
                anyReal = true;
                totalCost += v.Cost;
            }

            values[i] = v;
            starts[i] = context.DocBase;
        }

        starts[size] = r.MaxDoc;
        if (anyReal == false)
        {
            return null;
        }
        else
        {
            IndexReader.ICacheHelper cacheHelper = r.ReaderCacheHelper;
            IndexReader.CacheKey owner = cacheHelper == null ? null : cacheHelper.Key;
            OrdinalMap mapping = OrdinalMap.Build(owner, values, PackedInts.Default);
            return new MultiSortedSetDocValues(values, starts, mapping, totalCost);
        }
    }

    /// <summary>
    /// Implements SortedDocValues over n subs, using an OrdinalMap
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public class MultiSortedDocValues : SortedDocValues
    {
        /// <summary>
        /// docbase for each leaf: parallel with <c>Values</c>
        /// </summary>
        public readonly int[] DocStarts;
        /// <summary>
        /// leaf values
        /// </summary>
        public readonly SortedDocValues[] Values;
        /// <summary>
        /// ordinal map mapping ords from <c>values</c> to global ord space
        /// </summary>
        public readonly OrdinalMap Mapping;
        private readonly long totalCost;
        private int nextLeaf;
        private SortedDocValues currentValues;
        private int currentDocStart;
        private int docID = -1;
        /// <summary>
        /// Creates a new MultiSortedDocValues over <c>values</c>
        /// </summary>
        public MultiSortedDocValues(SortedDocValues[] values, int[] docStarts, OrdinalMap mapping, long totalCost)
        {
            if (Asserts.Enabled && !(docStarts.Length == values.Length + 1))
                throw new InvalidOperationException("docStarts.length==values.length+1");
            this.Values = values;
            this.DocStarts = docStarts;
            this.Mapping = mapping;
            this.totalCost = totalCost;
        }

        public override int DocID => docID;

        public override int NextDoc()
        {
            while (true)
            {
                while (currentValues == null)
                {
                    if (nextLeaf == Values.Length)
                    {
                        docID = NoMoreDocs;
                        return docID;
                    }

                    currentDocStart = DocStarts[nextLeaf];
                    currentValues = Values[nextLeaf];
                    nextLeaf++;
                }

                int newDocID = currentValues.NextDoc();
                if (newDocID == NoMoreDocs)
                {
                    currentValues = null;
                }
                else
                {
                    docID = currentDocStart + newDocID;
                    return docID;
                }
            }
        }

        public override int Advance(int targetDocID)
        {
            if (targetDocID <= docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.GetSubIndex(targetDocID, DocStarts);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == Values.Length)
                {
                    currentValues = null;
                    docID = NoMoreDocs;
                    return docID;
                }

                currentDocStart = DocStarts[readerIndex];
                currentValues = Values[readerIndex];
                nextLeaf = readerIndex + 1;
            }

            int newDocID = currentValues.Advance(targetDocID - currentDocStart);
            if (newDocID == NoMoreDocs)
            {
                currentValues = null;
                return NextDoc();
            }
            else
            {
                docID = currentDocStart + newDocID;
                return docID;
            }
        }

        public override bool AdvanceExact(int targetDocID)
        {
            if (targetDocID < docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.GetSubIndex(targetDocID, DocStarts);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == Values.Length)
                {
                    throw new ArgumentException("Out of range: " + targetDocID);
                }

                currentDocStart = DocStarts[readerIndex];
                currentValues = Values[readerIndex];
                nextLeaf = readerIndex + 1;
            }

            docID = targetDocID;
            if (currentValues == null)
            {
                return false;
            }

            return currentValues.AdvanceExact(targetDocID - currentDocStart);
        }

        public override int OrdValue => (int)Mapping.GetGlobalOrds(nextLeaf - 1)[currentValues.OrdValue];

        public override BytesRef LookupOrd(int ord)
        {
            int subIndex = Mapping.GetFirstSegmentNumber(ord);
            int segmentOrd = (int)Mapping.GetFirstSegmentOrd(ord);
            return Values[subIndex].LookupOrd(segmentOrd);
        }

        public override int ValueCount => (int)Mapping.ValueCount;

        public override long Cost => totalCost;
    }

    /// <summary>
    /// Implements MultiSortedSetDocValues over n subs, using an OrdinalMap
    /// </summary>
    /// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
    public class MultiSortedSetDocValues : SortedSetDocValues
    {
        /// <summary>
        /// docbase for each leaf: parallel with <c>Values</c>
        /// </summary>
        public readonly int[] DocStarts;
        /// <summary>
        /// leaf values
        /// </summary>
        public readonly SortedSetDocValues[] Values;
        /// <summary>
        /// ordinal map mapping ords from <c>values</c> to global ord space
        /// </summary>
        public readonly OrdinalMap Mapping;
        private readonly long totalCost;
        private int nextLeaf;
        private SortedSetDocValues currentValues;
        private int currentDocStart;
        private int docID = -1;
        /// <summary>
        /// Creates a new MultiSortedSetDocValues over <c>values</c>
        /// </summary>
        public MultiSortedSetDocValues(SortedSetDocValues[] values, int[] docStarts, OrdinalMap mapping, long totalCost)
        {
            if (Asserts.Enabled && !(docStarts.Length == values.Length + 1))
                throw new InvalidOperationException("docStarts.length==values.length+1");
            this.Values = values;
            this.DocStarts = docStarts;
            this.Mapping = mapping;
            this.totalCost = totalCost;
        }

        public override int DocID => docID;

        public override int NextDoc()
        {
            while (true)
            {
                while (currentValues == null)
                {
                    if (nextLeaf == Values.Length)
                    {
                        docID = NoMoreDocs;
                        return docID;
                    }

                    currentDocStart = DocStarts[nextLeaf];
                    currentValues = Values[nextLeaf];
                    nextLeaf++;
                }

                int newDocID = currentValues.NextDoc();
                if (newDocID == NoMoreDocs)
                {
                    currentValues = null;
                }
                else
                {
                    docID = currentDocStart + newDocID;
                    return docID;
                }
            }
        }

        public override int Advance(int targetDocID)
        {
            if (targetDocID <= docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.GetSubIndex(targetDocID, DocStarts);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == Values.Length)
                {
                    currentValues = null;
                    docID = NoMoreDocs;
                    return docID;
                }

                currentDocStart = DocStarts[readerIndex];
                currentValues = Values[readerIndex];
                nextLeaf = readerIndex + 1;
            }

            int newDocID = currentValues.Advance(targetDocID - currentDocStart);
            if (newDocID == NoMoreDocs)
            {
                currentValues = null;
                return NextDoc();
            }
            else
            {
                docID = currentDocStart + newDocID;
                return docID;
            }
        }

        public override bool AdvanceExact(int targetDocID)
        {
            if (targetDocID < docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.GetSubIndex(targetDocID, DocStarts);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == Values.Length)
                {
                    throw new ArgumentException("Out of range: " + targetDocID);
                }

                currentDocStart = DocStarts[readerIndex];
                currentValues = Values[readerIndex];
                nextLeaf = readerIndex + 1;
            }

            docID = targetDocID;
            if (currentValues == null)
            {
                return false;
            }

            return currentValues.AdvanceExact(targetDocID - currentDocStart);
        }

        public override long NextOrd()
        {
            long segmentOrd = currentValues.NextOrd();
            return Mapping.GetGlobalOrds(nextLeaf - 1)[segmentOrd];
        }

        public override int DocValueCount => currentValues.DocValueCount;

        public override BytesRef LookupOrd(long ord)
        {
            int subIndex = Mapping.GetFirstSegmentNumber(ord);
            long segmentOrd = Mapping.GetFirstSegmentOrd(ord);
            return Values[subIndex].LookupOrd(segmentOrd);
        }

        public override long ValueCount => Mapping.ValueCount;

        public override long Cost => totalCost;
    }
}
