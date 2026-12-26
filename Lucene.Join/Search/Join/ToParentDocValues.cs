using Lucene.Index;
using Lucene.Util;
using Type = Lucene.Search.Join.BlockJoinSelector.Type;

namespace Lucene.Search.Join;

internal class ToParentDocValues : DocIdSetIterator
{
    internal interface IAccumulator
    {
        /// <summary>
        /// Positions the underlying values on <c>childDoc</c> and returns whether it has a value.
        /// </summary>
        bool ChildHasValue(int childDoc);

        /// <summary>
        /// Starts a new parent with the value of the current child.
        /// </summary>
        void Reset();

        /// <summary>
        /// Accumulates the value of the current child.
        /// </summary>
        void Increment();
    }

    private sealed class SortedDVs : SortedDocValues, IAccumulator
    {
        private readonly SortedDocValues values;
        private readonly BlockJoinSelector.Type selection;
        // Whether a child without a value is selected over any child with a value. There is no ord for
        // a missing value, so in that case the parent is reported as having no value and the parent
        // level missing value decides where it sorts.
        private readonly bool missingWins;
        private int ord = -1;
        private readonly ToParentDocValues iter;

        internal SortedDVs(SortedDocValues values, BlockJoinSelector.Type selection, BitSet parents, DocIdSetIterator children, bool sortMissingLast)
        {
            this.values = values;
            this.selection = selection;
            this.missingWins = selection == Type.Max ? sortMissingLast : sortMissingLast == false;
            this.iter = new ToParentDocValues(parents, children, this);
        }

        public override int DocID => iter.DocID;

        public bool ChildHasValue(int childDoc)
        {
            return values.AdvanceExact(childDoc);
        }

        public void Reset()
        {
            ord = values.OrdValue;
        }

        public void Increment()
        {
            switch (selection)
            {
                case Type.Min:
                    ord = Math.Min(ord, values.OrdValue);
                    break;
                case Type.Max:
                    ord = Math.Max(ord, values.OrdValue);
                    break;
            }
        }

        private bool SelectedMissingValue()
        {
            return missingWins && iter.HasChildWithMissingValue();
        }

        public override int NextDoc()
        {
            int doc = iter.NextDoc();
            while (doc != NoMoreDocs && SelectedMissingValue())
            {
                doc = iter.NextDoc();
            }

            return doc;
        }

        public override int Advance(int target)
        {
            int doc = iter.Advance(target);
            return doc != NoMoreDocs && SelectedMissingValue() ? NextDoc() : doc;
        }

        public override bool AdvanceExact(int targetParentDocID)
        {
            return iter.AdvanceExact(targetParentDocID) && SelectedMissingValue() == false;
        }

        public override int OrdValue
        {
            get
            {
                if (Asserts.Enabled && !(SelectedMissingValue() == false))
                    throw new InvalidOperationException("SelectedMissingValue()==false");
                return ord;
            }
        }

        public override BytesRef LookupOrd(int ord)
        {
            return values.LookupOrd(ord);
        }

        public override int ValueCount => values.ValueCount;

        public override long Cost => values.Cost;
    }

    private sealed class NumDV : NumericDocValues, IAccumulator
    {
        private readonly NumericDocValues values;
        private long value;
        private readonly BlockJoinSelector.Type selection;
        private readonly long? missingValue;

        private readonly ToParentDocValues iter;

        internal NumDV(NumericDocValues values, BlockJoinSelector.Type selection, BitSet parents, DocIdSetIterator children) : this(values, selection, parents, children, null)
        {
        }

        internal NumDV(NumericDocValues values, BlockJoinSelector.Type selection, BitSet parents, DocIdSetIterator children, long? missingValue)
        {
            this.values = values;
            this.selection = selection;
            this.missingValue = missingValue;
            iter = new ToParentDocValues(parents, children, this);
        }

        public bool ChildHasValue(int childDoc)
        {
            return values.AdvanceExact(childDoc);
        }

        public void Reset()
        {
            value = values.LongValue;
        }

        public void Increment()
        {
            switch (selection)
            {
                case Type.Min:
                    value = Math.Min(value, values.LongValue);
                    break;
                case Type.Max:
                    value = Math.Max(value, values.LongValue);
                    break;
            }
        }

        public override int NextDoc()
        {
            return iter.NextDoc();
        }

        public override int Advance(int targetParentDocID)
        {
            return iter.Advance(targetParentDocID);
        }

        public override bool AdvanceExact(int targetParentDocID)
        {
            return iter.AdvanceExact(targetParentDocID);
        }

        public override long LongValue
        {
            get
            {
                if (missingValue != null && iter.HasChildWithMissingValue())
                {
                    return selection switch
                    {
                        Type.Min => Math.Min(value, missingValue.Value),
                        Type.Max => Math.Max(value, missingValue.Value),
                        _ => throw new InvalidOperationException()
                    };
                }

                return value;
            }
        }

        public override int DocID => iter.DocID;

        public override long Cost => values.Cost;
    }

    private ToParentDocValues(BitSet parents, DocIdSetIterator children, IAccumulator collector)
    {
        this.parents = parents;
        this.children = children;
        this.collector = collector;
    }

    private readonly BitSet parents;
    private readonly DocIdSetIterator children;
    private readonly IAccumulator collector;
    private int docID = -1;
    // whether the current parent has at least one child with a value
    private bool seen = false;
    // whether the current parent has at least one child (matching the child filter) without a value
    private bool hasChildWithMissingValue = false;

    public override int DocID => docID;

    internal virtual bool HasChildWithMissingValue()
    {
        return hasChildWithMissingValue;
    }

    public override int NextDoc()
    {
        if (Asserts.Enabled && !(docID != NoMoreDocs))
            throw new InvalidOperationException("docID!=NoMoreDocs");
        return Advance(docID + 1);
    }

    public override int Advance(int target)
    {
        if (target >= parents.Length)
        {
            return docID = NoMoreDocs;
        }

        int firstChild = target == 0 ? 0 : parents.PrevSetBit(target - 1) + 1;
        int child = children.DocID;
        if (child < firstChild)
        {
            child = children.Advance(firstChild);
        }
        while (child != NoMoreDocs)
        {
            if (Asserts.Enabled && !(parents.Get(child) == false))
                throw new InvalidOperationException("parents.Get(child)==false");
            docID = parents.NextSetBit(child);
            CollectChildren();
            if (seen)
            {
                return docID;
            }

            child = children.DocID;
        }

        return docID = NoMoreDocs;
    }

    public virtual bool AdvanceExact(int targetParentDocID)
    {
        if (targetParentDocID < docID)
        {
            throw new ArgumentException("target must be after the current document: current=" + docID + " target=" + targetParentDocID);
        }

        if (targetParentDocID == docID)
        {
            return seen;
        }

        docID = targetParentDocID;
        seen = false;
        hasChildWithMissingValue = false;
        if (parents.Get(targetParentDocID) == false)
        {
            return false;
        }

        int firstChild = targetParentDocID == 0 ? 0 : parents.PrevSetBit(targetParentDocID - 1) + 1;
        if (children.DocID < firstChild)
        {
            children.Advance(firstChild);
        }

        CollectChildren();
        return seen;
    }

    /// <summary>
    /// Collects the children of the current parent, leaving <c>children</c> positioned after it.
    /// Only children matching the child filter are considered, so siblings excluded by the filter
    /// never count as children with a missing value.
    /// </summary>
    private void CollectChildren()
    {
        seen = false;
        hasChildWithMissingValue = false;
        for (int child = children.DocID; child < docID; child = children.NextDoc())
        {
            if (collector.ChildHasValue(child))
            {
                if (seen)
                {
                    collector.Increment();
                }
                else
                {
                    collector.Reset();
                    seen = true;
                }
            }
            else
            {
                hasChildWithMissingValue = true;
            }
        }
    }

    public override long Cost => 0;

    internal static NumericDocValues Wrap(NumericDocValues values, Type selection, BitSet parents2, DocIdSetIterator children)
    {
        return new ToParentDocValues.NumDV(values, selection, parents2, children);
    }

    internal static NumericDocValues Wrap(NumericDocValues values, Type selection, BitSet parents, DocIdSetIterator children, long? missingValue)
    {
        return new ToParentDocValues.NumDV(values, selection, parents, children, missingValue);
    }

    internal static SortedDocValues Wrap(SortedDocValues values, Type selection, BitSet parents, DocIdSetIterator children, bool sortMissingLast)
    {
        return new ToParentDocValues.SortedDVs(values, selection, parents, children, sortMissingLast);
    }
}
