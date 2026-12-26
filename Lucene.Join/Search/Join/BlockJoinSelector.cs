using Lucene.Index;
using Lucene.Util;

namespace Lucene.Search.Join;

/// <summary>
/// Select a value from a block of documents.
/// </summary>
/// <remarks>This API is for internal purposes only and might change in incompatible ways in the next release.</remarks>
public class BlockJoinSelector
{
    private BlockJoinSelector()
    {
    }

    /// <summary>
    /// Type of selection to perform. If none of the documents in the block have a value then no value
    /// will be selected.
    /// </summary>
    public enum Type
    {
        /// <summary>
        /// Only consider the minimum value from the block when sorting.
        /// </summary>
        Min,
        /// <summary>
        /// Only consider the maximum value from the block when sorting.
        /// </summary>
        Max
    }

    /// <summary>
    /// Return a <see cref="IBits"/> instance that returns true if, and only if, any of the children of the
    /// given parent document has a value.
    /// </summary>
    public static IBits Wrap(IBits docsWithValue, BitSet parents, BitSet children)
    {
        return new AnonymousBits(parents, children, docsWithValue);
    }

    private sealed class AnonymousBits(BitSet parents, BitSet children, IBits docsWithValue) : IBits
    {
        public bool Get(int docID)
        {
            if (Asserts.Enabled && !parents.Get(docID))
                throw new InvalidOperationException("this selector may only be used on parent documents");

            if (docID == 0)
            {
                // no children
                return false;
            }

            int firstPotentialChild = parents.PrevSetBit(docID - 1) + 1;
            if (Asserts.Enabled && !(firstPotentialChild <= docID))
                throw new InvalidOperationException("firstPotentialChild<=docID");
            if (firstPotentialChild == docID)
            {
                // no children
                return false;
            }

            for (int child = children.NextSetBit(firstPotentialChild, docID); child != DocIdSetIterator.NoMoreDocs; child = children.NextSetBit(child + 1, docID))
            {
                if (docsWithValue.Get(child))
                {
                    return true;
                }
            }

            return false;
        }

        public int Length => docsWithValue.Length;
    }

    /// <summary>
    /// Wraps the provided <see cref="SortedSetDocValues"/> in order to only select one value per parent
    /// among its <c>children</c> using the configured <c>selection</c> type. When a parent has
    /// children with missing values, we sort missing values according to <c>sortMissingLast</c>. If a
    /// missing value is selected, the parent is reported as having no value.
    /// </summary>
    public static SortedDocValues Wrap(SortedSetDocValues sortedSet, Type selection, BitSet parents, DocIdSetIterator children, bool sortMissingLast)
    {
        SortedDocValues values;
        switch (selection)
        {
            case Type.Min:
                values = SortedSetSelector.Wrap(sortedSet, SortedSetSelector.Type.Min);
                break;
            case Type.Max:
                values = SortedSetSelector.Wrap(sortedSet, SortedSetSelector.Type.Max);
                break;
            default:
                throw new InvalidOperationException();
        }

        return Wrap(values, selection, parents, children, sortMissingLast);
    }

    /// <summary>
    /// Wraps the provided <see cref="SortedDocValues"/> in order to only select one value per parent among
    /// its <c>children</c> using the configured <c>selection</c> type. When a parent has children
    /// with missing values, we sort missing values according to <c>sortMissingLast</c>. If a missing
    /// value is selected, the parent is reported as having no value.
    /// </summary>
    public static SortedDocValues Wrap(SortedDocValues values, Type selection, BitSet parents, DocIdSetIterator children, bool sortMissingLast)
    {
        if (values.DocID != -1)
        {
            throw new ArgumentException("values iterator was already consumed: values.docID=" + values.DocID);
        }

        return ToParentDocValues.Wrap(values, selection, parents, children, sortMissingLast);
    }

    /// <summary>
    /// creates an iterator for the given bitset
    /// </summary>
    internal static BitSetIterator ToIter(BitSet children)
    {
        return new BitSetIterator(children, 0);
    }

    /// <summary>
    /// Wraps the provided <see cref="SortedNumericDocValues"/> in order to only select one value per parent
    /// among its <c>children</c> using the configured <c>selection</c> type. When a parent has
    /// children with missing values, <c>childMissingValue</c> participates in the min/max selection.
    /// </summary>
    public static NumericDocValues Wrap(SortedNumericDocValues sortedNumerics, Type selection, BitSet parents, DocIdSetIterator children, long? childMissingValue)
    {
        NumericDocValues values;
        switch (selection)
        {
            case Type.Min:
                values = SortedNumericSelector.Wrap(sortedNumerics, SortedNumericSelector.Type.Min, SortFieldType.Long);
                break;
            case Type.Max:
                values = SortedNumericSelector.Wrap(sortedNumerics, SortedNumericSelector.Type.Max, SortFieldType.Long);
                break;
            default:
                throw new InvalidOperationException();
        }

        return Wrap(values, selection, parents, children, childMissingValue);
    }

    /// <summary>
    /// Wraps the provided <see cref="NumericDocValues"/>, iterating over only child documents, in order to
    /// only select one value per parent among its <c>children</c> using the configured <c>selection</c> type.
    /// </summary>
    public static NumericDocValues Wrap(NumericDocValues values, Type selection, BitSet parents, DocIdSetIterator children)
    {
        if (values.DocID != -1)
        {
            throw new ArgumentException("values iterator was already consumed: values.docID=" + values.DocID);
        }

        return ToParentDocValues.Wrap(values, selection, parents, children);
    }

    /// <summary>
    /// Wraps the provided <see cref="NumericDocValues"/>, iterating over only child documents, in order to
    /// only select one value per parent among its <c>children</c> using the configured <c>selection</c> type. When a parent has children with missing values, <c>missingValue</c>
    /// participates in the min/max selection.
    /// </summary>
    public static NumericDocValues Wrap(NumericDocValues values, Type selection, BitSet parents, DocIdSetIterator children, long? missingValue)
    {
        if (values.DocID != -1)
        {
            throw new ArgumentException("values iterator was already consumed: values.docID=" + values.DocID);
        }

        return ToParentDocValues.Wrap(values, selection, parents, children, missingValue);
    }
}
