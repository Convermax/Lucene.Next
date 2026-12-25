using Lucene.Util;
using Lucene.Util.Packed;

namespace Lucene.Index;

/// <summary>
/// <para>
/// A wrapper for CompositeIndexReader providing access to DocValues.
/// </para>
/// <para>
/// <b>NOTE</b>: for multi readers, you'll get better performance by gathering the sub readers
/// using <see cref="IndexReader.GetContext()"/> to get the atomic leaves and then operate per-LeafReader,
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
        IList<LeafReaderContext> leaves = r.Leaves();
        int size = leaves.Count;
        if (size == 0)
        {
            return null;
        }
        else if (size == 1)
        {
            return leaves[0].Reader().GetNormValues(field);
        }

        // Check if any of the leaf reader which has this field has norms.
        bool normFound = false;
        foreach (LeafReaderContext leaf in leaves)
        {
            LeafReader reader = leaf.Reader();
            FieldInfo info = reader.GetFieldInfos().FieldInfo(field);
            if (info != null && info.HasNorms())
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
                        docID = NO_MORE_DOCS;
                        return docID;
                    }

                    currentLeaf = leaves[nextLeaf];
                    currentValues = currentLeaf.Reader().GetNormValues(field);
                    nextLeaf++;
                    continue;
                }

                int newDocID = currentValues.NextDoc();
                if (newDocID == NO_MORE_DOCS)
                {
                    currentValues = null;
                }
                else
                {
                    docID = currentLeaf.docBase + newDocID;
                    return docID;
                }
            }
        }

        public override int DocID()
        {
            return docID;
        }

        public override int Advance(int targetDocID)
        {
            if (targetDocID <= docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.SubIndex(targetDocID, leaves);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == leaves.Count)
                {
                    currentValues = null;
                    docID = NO_MORE_DOCS;
                    return docID;
                }

                currentLeaf = leaves[readerIndex];
                currentValues = currentLeaf.Reader().GetNormValues(field);
                if (currentValues == null)
                {
                    return NextDoc();
                }

                nextLeaf = readerIndex + 1;
            }

            int newDocID = currentValues.Advance(targetDocID - currentLeaf.docBase);
            if (newDocID == NO_MORE_DOCS)
            {
                currentValues = null;
                return NextDoc();
            }
            else
            {
                docID = currentLeaf.docBase + newDocID;
                return docID;
            }
        }

        public override bool AdvanceExact(int targetDocID)
        {
            if (targetDocID < docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.SubIndex(targetDocID, leaves);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == leaves.Count)
                {
                    throw new ArgumentException("Out of range: " + targetDocID);
                }

                currentLeaf = leaves[readerIndex];
                currentValues = currentLeaf.Reader().GetNormValues(field);
                nextLeaf = readerIndex + 1;
            }

            docID = targetDocID;
            if (currentValues == null)
            {
                return false;
            }

            return currentValues.AdvanceExact(targetDocID - currentLeaf.docBase);
        }

        public override long LongValue()
        {
            return currentValues.LongValue();
        }

        public override long Cost()
        {
            // TODO
            return 0;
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
        IList<LeafReaderContext> leaves = r.Leaves();
        int size = leaves.Count;
        if (size == 0)
        {
            return null;
        }
        else if (size == 1)
        {
            return leaves[0].Reader().GetNumericDocValues(field);
        }

        bool anyReal = false;
        foreach (LeafReaderContext leaf in leaves)
        {
            FieldInfo fieldInfo = leaf.Reader().GetFieldInfos().FieldInfo(field);
            if (fieldInfo != null)
            {
                DocValuesType dvType = fieldInfo.GetDocValuesType();
                if (dvType == DocValuesType.NUMERIC)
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
        public override int DocID()
        {
            return docID;
        }

        public override int NextDoc()
        {
            while (true)
            {
                while (currentValues == null)
                {
                    if (nextLeaf == leaves.Count)
                    {
                        docID = NO_MORE_DOCS;
                        return docID;
                    }

                    currentLeaf = leaves[nextLeaf];
                    currentValues = currentLeaf.Reader().GetNumericDocValues(field);
                    nextLeaf++;
                }

                int newDocID = currentValues.NextDoc();
                if (newDocID == NO_MORE_DOCS)
                {
                    currentValues = null;
                }
                else
                {
                    docID = currentLeaf.docBase + newDocID;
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

            int readerIndex = ReaderUtil.SubIndex(targetDocID, leaves);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == leaves.Count)
                {
                    currentValues = null;
                    docID = NO_MORE_DOCS;
                    return docID;
                }

                currentLeaf = leaves[readerIndex];
                currentValues = currentLeaf.Reader().GetNumericDocValues(field);
                nextLeaf = readerIndex + 1;
                if (currentValues == null)
                {
                    return NextDoc();
                }
            }

            int newDocID = currentValues.Advance(targetDocID - currentLeaf.docBase);
            if (newDocID == NO_MORE_DOCS)
            {
                currentValues = null;
                return NextDoc();
            }
            else
            {
                docID = currentLeaf.docBase + newDocID;
                return docID;
            }
        }

        public override bool AdvanceExact(int targetDocID)
        {
            if (targetDocID < docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.SubIndex(targetDocID, leaves);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == leaves.Count)
                {
                    throw new ArgumentException("Out of range: " + targetDocID);
                }

                currentLeaf = leaves[readerIndex];
                currentValues = currentLeaf.Reader().GetNumericDocValues(field);
                nextLeaf = readerIndex + 1;
            }

            docID = targetDocID;
            if (currentValues == null)
            {
                return false;
            }

            return currentValues.AdvanceExact(targetDocID - currentLeaf.docBase);
        }

        public override long LongValue()
        {
            return currentValues.LongValue();
        }

        public override long Cost()
        {
            // TODO
            return 0;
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
        IList<LeafReaderContext> leaves = r.Leaves();
        int size = leaves.Count;
        if (size == 0)
        {
            return null;
        }
        else if (size == 1)
        {
            return leaves[0].Reader().GetBinaryDocValues(field);
        }

        bool anyReal = false;
        foreach (LeafReaderContext leaf in leaves)
        {
            FieldInfo fieldInfo = leaf.Reader().GetFieldInfos().FieldInfo(field);
            if (fieldInfo != null)
            {
                DocValuesType dvType = fieldInfo.GetDocValuesType();
                if (dvType == DocValuesType.BINARY)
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
                        docID = NO_MORE_DOCS;
                        return docID;
                    }

                    currentLeaf = leaves[nextLeaf];
                    currentValues = currentLeaf.Reader().GetBinaryDocValues(field);
                    nextLeaf++;
                }

                int newDocID = currentValues.NextDoc();
                if (newDocID == NO_MORE_DOCS)
                {
                    currentValues = null;
                }
                else
                {
                    docID = currentLeaf.docBase + newDocID;
                    return docID;
                }
            }
        }

        public override int DocID()
        {
            return docID;
        }

        public override int Advance(int targetDocID)
        {
            if (targetDocID <= docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.SubIndex(targetDocID, leaves);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == leaves.Count)
                {
                    currentValues = null;
                    docID = NO_MORE_DOCS;
                    return docID;
                }

                currentLeaf = leaves[readerIndex];
                currentValues = currentLeaf.Reader().GetBinaryDocValues(field);
                nextLeaf = readerIndex + 1;
                if (currentValues == null)
                {
                    return NextDoc();
                }
            }

            int newDocID = currentValues.Advance(targetDocID - currentLeaf.docBase);
            if (newDocID == NO_MORE_DOCS)
            {
                currentValues = null;
                return NextDoc();
            }
            else
            {
                docID = currentLeaf.docBase + newDocID;
                return docID;
            }
        }

        public override bool AdvanceExact(int targetDocID)
        {
            if (targetDocID < docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.SubIndex(targetDocID, leaves);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == leaves.Count)
                {
                    throw new ArgumentException("Out of range: " + targetDocID);
                }

                currentLeaf = leaves[readerIndex];
                currentValues = currentLeaf.Reader().GetBinaryDocValues(field);
                nextLeaf = readerIndex + 1;
            }

            docID = targetDocID;
            if (currentValues == null)
            {
                return false;
            }

            return currentValues.AdvanceExact(targetDocID - currentLeaf.docBase);
        }

        public override BytesRef BinaryValue()
        {
            return currentValues.BinaryValue();
        }

        public override long Cost()
        {
            // TODO
            return 0;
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
        IList<LeafReaderContext> leaves = r.Leaves();
        int size = leaves.Count;
        if (size == 0)
        {
            return null;
        }
        else if (size == 1)
        {
            return leaves[0].Reader().GetSortedNumericDocValues(field);
        }

        bool anyReal = false;
        SortedNumericDocValues[] values = new SortedNumericDocValues[size];
        long totalCost = 0;
        for (int i = 0; i < size; i++)
        {
            LeafReaderContext context = leaves[i];
            SortedNumericDocValues v = context.Reader().GetSortedNumericDocValues(field);
            if (v == null)
            {
                v = DocValues.EmptySortedNumeric();
            }
            else
            {
                anyReal = true;
            }

            values[i] = v;
            totalCost += v.Cost();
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
                        docID = NO_MORE_DOCS;
                        return docID;
                    }

                    currentLeaf = leaves[nextLeaf];
                    currentValues = values[nextLeaf];
                    nextLeaf++;
                }

                int newDocID = currentValues.NextDoc();
                if (newDocID == NO_MORE_DOCS)
                {
                    currentValues = null;
                }
                else
                {
                    docID = currentLeaf.docBase + newDocID;
                    return docID;
                }
            }
        }

        public override int DocID()
        {
            return docID;
        }

        public override int Advance(int targetDocID)
        {
            if (targetDocID <= docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.SubIndex(targetDocID, leaves);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == leaves.Count)
                {
                    currentValues = null;
                    docID = NO_MORE_DOCS;
                    return docID;
                }

                currentLeaf = leaves[readerIndex];
                currentValues = values[readerIndex];
                nextLeaf = readerIndex + 1;
            }

            int newDocID = currentValues.Advance(targetDocID - currentLeaf.docBase);
            if (newDocID == NO_MORE_DOCS)
            {
                currentValues = null;
                return NextDoc();
            }
            else
            {
                docID = currentLeaf.docBase + newDocID;
                return docID;
            }
        }

        public override bool AdvanceExact(int targetDocID)
        {
            if (targetDocID < docID)
            {
                throw new ArgumentException("can only advance beyond current document: on docID=" + docID + " but targetDocID=" + targetDocID);
            }

            int readerIndex = ReaderUtil.SubIndex(targetDocID, leaves);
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

            return currentValues.AdvanceExact(targetDocID - currentLeaf.docBase);
        }

        public override long Cost()
        {
            return finalTotalCost;
        }

        public override int DocValueCount()
        {
            return currentValues.DocValueCount();
        }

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
        IList<LeafReaderContext> leaves = r.Leaves();
        int size = leaves.Count;
        if (size == 0)
        {
            return null;
        }
        else if (size == 1)
        {
            return leaves[0].Reader().GetSortedDocValues(field);
        }

        bool anyReal = false;
        SortedDocValues[] values = new SortedDocValues[size];
        int[] starts = new int[size + 1];
        long totalCost = 0;
        for (int i = 0; i < size; i++)
        {
            LeafReaderContext context = leaves[i];
            SortedDocValues v = context.Reader().GetSortedDocValues(field);
            if (v == null)
            {
                v = DocValues.EmptySorted();
            }
            else
            {
                anyReal = true;
                totalCost += v.Cost();
            }

            values[i] = v;
            starts[i] = context.docBase;
        }

        starts[size] = r.MaxDoc();
        if (anyReal == false)
        {
            return null;
        }
        else
        {
            IndexReader.ICacheHelper cacheHelper = r.GetReaderCacheHelper();
            IndexReader.CacheKey owner = cacheHelper == null ? null : cacheHelper.GetKey();
            OrdinalMap mapping = OrdinalMap.Build(owner, values, PackedInts.DEFAULT);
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
        IList<LeafReaderContext> leaves = r.Leaves();
        int size = leaves.Count;
        if (size == 0)
        {
            return null;
        }
        else if (size == 1)
        {
            return leaves[0].Reader().GetSortedSetDocValues(field);
        }

        bool anyReal = false;
        SortedSetDocValues[] values = new SortedSetDocValues[size];
        int[] starts = new int[size + 1];
        long totalCost = 0;
        for (int i = 0; i < size; i++)
        {
            LeafReaderContext context = leaves[i];
            SortedSetDocValues v = context.Reader().GetSortedSetDocValues(field);
            if (v == null)
            {
                v = DocValues.EmptySortedSet();
            }
            else
            {
                anyReal = true;
                totalCost += v.Cost();
            }

            values[i] = v;
            starts[i] = context.docBase;
        }

        starts[size] = r.MaxDoc();
        if (anyReal == false)
        {
            return null;
        }
        else
        {
            IndexReader.ICacheHelper cacheHelper = r.GetReaderCacheHelper();
            IndexReader.CacheKey owner = cacheHelper == null ? null : cacheHelper.GetKey();
            OrdinalMap mapping = OrdinalMap.Build(owner, values, PackedInts.DEFAULT);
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
        public readonly int[] docStarts;
        /// <summary>
        /// leaf values
        /// </summary>
        public readonly SortedDocValues[] values;
        /// <summary>
        /// ordinal map mapping ords from <c>values</c> to global ord space
        /// </summary>
        public readonly OrdinalMap mapping;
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
            this.values = values;
            this.docStarts = docStarts;
            this.mapping = mapping;
            this.totalCost = totalCost;
        }

        public override int DocID()
        {
            return docID;
        }

        public override int NextDoc()
        {
            while (true)
            {
                while (currentValues == null)
                {
                    if (nextLeaf == values.Length)
                    {
                        docID = NO_MORE_DOCS;
                        return docID;
                    }

                    currentDocStart = docStarts[nextLeaf];
                    currentValues = values[nextLeaf];
                    nextLeaf++;
                }

                int newDocID = currentValues.NextDoc();
                if (newDocID == NO_MORE_DOCS)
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

            int readerIndex = ReaderUtil.SubIndex(targetDocID, docStarts);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == values.Length)
                {
                    currentValues = null;
                    docID = NO_MORE_DOCS;
                    return docID;
                }

                currentDocStart = docStarts[readerIndex];
                currentValues = values[readerIndex];
                nextLeaf = readerIndex + 1;
            }

            int newDocID = currentValues.Advance(targetDocID - currentDocStart);
            if (newDocID == NO_MORE_DOCS)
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

            int readerIndex = ReaderUtil.SubIndex(targetDocID, docStarts);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == values.Length)
                {
                    throw new ArgumentException("Out of range: " + targetDocID);
                }

                currentDocStart = docStarts[readerIndex];
                currentValues = values[readerIndex];
                nextLeaf = readerIndex + 1;
            }

            docID = targetDocID;
            if (currentValues == null)
            {
                return false;
            }

            return currentValues.AdvanceExact(targetDocID - currentDocStart);
        }

        public override int OrdValue()
        {
            return (int)mapping.GetGlobalOrds(nextLeaf - 1)[currentValues.OrdValue()];
        }

        public override BytesRef LookupOrd(int ord)
        {
            int subIndex = mapping.GetFirstSegmentNumber(ord);
            int segmentOrd = (int)mapping.GetFirstSegmentOrd(ord);
            return values[subIndex].LookupOrd(segmentOrd);
        }

        public override int GetValueCount()
        {
            return (int)mapping.GetValueCount();
        }

        public override long Cost()
        {
            return totalCost;
        }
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
        public readonly int[] docStarts;
        /// <summary>
        /// leaf values
        /// </summary>
        public readonly SortedSetDocValues[] values;
        /// <summary>
        /// ordinal map mapping ords from <c>values</c> to global ord space
        /// </summary>
        public readonly OrdinalMap mapping;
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
            this.values = values;
            this.docStarts = docStarts;
            this.mapping = mapping;
            this.totalCost = totalCost;
        }

        public override int DocID()
        {
            return docID;
        }

        public override int NextDoc()
        {
            while (true)
            {
                while (currentValues == null)
                {
                    if (nextLeaf == values.Length)
                    {
                        docID = NO_MORE_DOCS;
                        return docID;
                    }

                    currentDocStart = docStarts[nextLeaf];
                    currentValues = values[nextLeaf];
                    nextLeaf++;
                }

                int newDocID = currentValues.NextDoc();
                if (newDocID == NO_MORE_DOCS)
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

            int readerIndex = ReaderUtil.SubIndex(targetDocID, docStarts);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == values.Length)
                {
                    currentValues = null;
                    docID = NO_MORE_DOCS;
                    return docID;
                }

                currentDocStart = docStarts[readerIndex];
                currentValues = values[readerIndex];
                nextLeaf = readerIndex + 1;
            }

            int newDocID = currentValues.Advance(targetDocID - currentDocStart);
            if (newDocID == NO_MORE_DOCS)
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

            int readerIndex = ReaderUtil.SubIndex(targetDocID, docStarts);
            if (readerIndex >= nextLeaf)
            {
                if (readerIndex == values.Length)
                {
                    throw new ArgumentException("Out of range: " + targetDocID);
                }

                currentDocStart = docStarts[readerIndex];
                currentValues = values[readerIndex];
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
            return mapping.GetGlobalOrds(nextLeaf - 1)[segmentOrd];
        }

        public override int DocValueCount()
        {
            return currentValues.DocValueCount();
        }

        public override BytesRef LookupOrd(long ord)
        {
            int subIndex = mapping.GetFirstSegmentNumber(ord);
            long segmentOrd = mapping.GetFirstSegmentOrd(ord);
            return values[subIndex].LookupOrd(segmentOrd);
        }

        public override long GetValueCount()
        {
            return mapping.GetValueCount();
        }

        public override long Cost()
        {
            return totalCost;
        }
    }
}
