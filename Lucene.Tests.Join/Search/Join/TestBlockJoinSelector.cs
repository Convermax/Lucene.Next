using Lucene.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Search.DocIdSetIterator;
using static Lucene.Search.Join.BlockJoinSelector;

namespace Lucene.Search.Join;

public class TestBlockJoinSelector : LuceneTestCase
{
    public virtual void TestDocsWithValue()
    {
        BitSet parents = new FixedBitSet(20);
        parents.Set(0);
        parents.Set(5);
        parents.Set(6);
        parents.Set(10);
        parents.Set(15);
        parents.Set(19);
        BitSet children = new FixedBitSet(20);
        children.Set(2);
        children.Set(3);
        children.Set(4);
        children.Set(12);
        children.Set(17);
        BitSet childDocsWithValue = new FixedBitSet(20);
        childDocsWithValue.Set(2);
        childDocsWithValue.Set(3);
        childDocsWithValue.Set(4);
        childDocsWithValue.Set(8);
        childDocsWithValue.Set(16);
        IBits docsWithValue = BlockJoinSelector.Wrap(childDocsWithValue, parents, children);
        AssertFalse(docsWithValue.Get(0));
        AssertTrue(docsWithValue.Get(5));
        AssertFalse(docsWithValue.Get(6));
        AssertFalse(docsWithValue.Get(10));
        AssertFalse(docsWithValue.Get(15));
        AssertFalse(docsWithValue.Get(19));
    }

    internal static void AssertNoMoreDoc(DocIdSetIterator sdv, int maxDoc)
    {
        Random r = Random();
        if (r.NextBoolean())
        {
            AssertEquals(NoMoreDocs, sdv.NextDoc());
        }
        else
        {
            if (r.NextBoolean())
            {
                AssertEquals(NoMoreDocs, sdv.Advance(sdv.DocID + Random().NextInt(maxDoc - sdv.DocID)));
            }
            else
            {
                int noMatchDoc = sdv.DocID + Random().NextInt(maxDoc - sdv.DocID - 1) + 1;
                AssertFalse(AdvanceExact(sdv, noMatchDoc));
                AssertEquals(noMatchDoc, sdv.DocID);
                if (r.NextBoolean())
                {
                    AssertEquals(NoMoreDocs, sdv.NextDoc());
                }
            }
        }
    }

    internal static int NextDoc(DocIdSetIterator sdv, int docId)
    {
        Random r = Random();
        if (r.NextBoolean())
        {
            return sdv.NextDoc();
        }
        else
        {
            if (r.NextBoolean())
            {
                return sdv.Advance(sdv.DocID + Random().NextInt(docId - sdv.DocID - 1) + 1);
            }
            else
            {
                if (r.NextBoolean())
                {
                    int noMatchDoc = sdv.DocID + Random().NextInt(docId - sdv.DocID - 1) + 1;
                    AssertFalse(AdvanceExact(sdv, noMatchDoc));
                    AssertEquals(noMatchDoc, sdv.DocID);
                }

                AssertTrue(AdvanceExact(sdv, docId));
                return sdv.DocID;
            }
        }
    }

    private static bool AdvanceExact(DocIdSetIterator sdv, int target)
    {
        return sdv is SortedDocValues ? ((SortedDocValues)sdv).AdvanceExact(target) : ((NumericDocValues)sdv).AdvanceExact(target);
    }

    public virtual void TestSortedSelector()
    {
        BitSet parents = new FixedBitSet(20);
        parents.Set(0);
        parents.Set(5);
        parents.Set(6);
        parents.Set(10);
        parents.Set(15);
        parents.Set(18);
        BitSet children = new FixedBitSet(20);
        children.Set(2);
        children.Set(3);
        children.Set(4);
        children.Set(12);
        children.Set(16);
        children.Set(17);
        int[] ords = new int[20];
        Arrays.Fill(ords, -1);
        ords[2] = 5;
        ords[3] = 7;
        ords[4] = 3;
        ords[12] = 10;
        ords[16] = 9;
        ords[17] = 10;
        ords[18] = 11;
        ords[19] = 12;
        SortedDocValues mins = BlockJoinSelector.Wrap(DocValues.Singleton(new CannedSortedDocValues(ords)), BlockJoinSelector.Type.Min, parents, ToIter(children), true);
        AssertEquals(5, NextDoc(mins, 5));
        AssertEquals(3, mins.OrdValue);
        AssertEquals(15, NextDoc(mins, 15));
        AssertEquals(10, mins.OrdValue);
        AssertEquals(18, NextDoc(mins, 18));
        AssertNoMoreDoc(mins, 20);
        SortedDocValues maxs = BlockJoinSelector.Wrap(DocValues.Singleton(new CannedSortedDocValues(ords)), BlockJoinSelector.Type.Max, parents, ToIter(children), false);
        AssertEquals(5, NextDoc(maxs, 5));
        AssertEquals(7, maxs.OrdValue);
        AssertEquals(15, NextDoc(maxs, 15));
        AssertEquals(10, maxs.OrdValue);
        AssertEquals(18, NextDoc(maxs, 18));
        AssertNoMoreDoc(maxs, 20);

        SortedDocValues withMissingValues = BlockJoinSelector.Wrap(DocValues.Singleton(new CannedSortedDocValues(ords)), BlockJoinSelector.Type.Min, parents, ToIter(children), false);
        // docs in a block that do not match the child filter are not children with missing values
        AssertEquals(5, NextDoc(withMissingValues, 5));
        AssertEquals(3, withMissingValues.OrdValue);
        AssertEquals(15, NextDoc(withMissingValues, 15));
        AssertEquals(10, withMissingValues.OrdValue);
        AssertEquals(18, NextDoc(withMissingValues, 18));
        AssertEquals(9, withMissingValues.OrdValue);
        AssertNoMoreDoc(withMissingValues, 20);

        withMissingValues = BlockJoinSelector.Wrap(DocValues.Singleton(new CannedSortedDocValues(ords)), BlockJoinSelector.Type.Min, parents, ToIter(children), true);
        AssertEquals(5, NextDoc(withMissingValues, 5));
        AssertEquals(3, withMissingValues.OrdValue);
        AssertEquals(15, NextDoc(withMissingValues, 15));
        AssertEquals(10, withMissingValues.OrdValue);
        AssertEquals(18, NextDoc(withMissingValues, 18));
        AssertEquals(9, withMissingValues.OrdValue);
        AssertNoMoreDoc(withMissingValues, 20);

        withMissingValues = BlockJoinSelector.Wrap(DocValues.Singleton(new CannedSortedDocValues(ords)), BlockJoinSelector.Type.Max, parents, ToIter(children), false);
        AssertEquals(5, NextDoc(withMissingValues, 5));
        AssertEquals(7, withMissingValues.OrdValue);
        AssertEquals(15, NextDoc(withMissingValues, 15));
        AssertEquals(10, withMissingValues.OrdValue);
        AssertEquals(18, NextDoc(withMissingValues, 18));
        AssertEquals(10, withMissingValues.OrdValue);
        AssertNoMoreDoc(withMissingValues, 20);

        withMissingValues = BlockJoinSelector.Wrap(DocValues.Singleton(new CannedSortedDocValues(ords)), BlockJoinSelector.Type.Max, parents, ToIter(children), true);
        AssertEquals(5, NextDoc(withMissingValues, 5));
        AssertEquals(7, withMissingValues.OrdValue);
        AssertEquals(15, NextDoc(withMissingValues, 15));
        AssertEquals(10, withMissingValues.OrdValue);
        AssertEquals(18, NextDoc(withMissingValues, 18));
        AssertEquals(10, withMissingValues.OrdValue);
        AssertNoMoreDoc(withMissingValues, 20);
    }

    public virtual void TestNextDocWithSkippedParents()
    {
        BitSet parents = new FixedBitSet(20);
        BitSet children = new FixedBitSet(20);
        parents.Set(0);

        children.Set(1);
        children.Set(2);
        parents.Set(3);

        children.Set(4);
        parents.Set(5);

        children.Set(6);
        children.Set(7);
        children.Set(8);
        children.Set(9);
        parents.Set(10);
        int[] ords = new int[20];
        Arrays.Fill(ords, -1);
        ords[1] = 5;
        ords[4] = 7;
        ords[5] = 3;
        ords[8] = 10;
        SortedDocValues naturalOrder = BlockJoinSelector.Wrap(DocValues.Singleton(new CannedSortedDocValues(ords)), BlockJoinSelector.Type.Min, parents, ToIter(children), false);
        // parents whose selected value is a missing child value have no value
        AssertEquals(5, naturalOrder.NextDoc());
        AssertEquals(7, naturalOrder.OrdValue);
        AssertEquals(NoMoreDocs, naturalOrder.NextDoc());
        SortedDocValues reverseOrder = BlockJoinSelector.Wrap(DocValues.Singleton(new CannedSortedDocValues(ords)), BlockJoinSelector.Type.Max, parents, ToIter(children), true);
        AssertEquals(5, reverseOrder.NextDoc());
        AssertEquals(7, reverseOrder.OrdValue);
        AssertEquals(NoMoreDocs, reverseOrder.NextDoc());
        SortedDocValues missingNotSelected = BlockJoinSelector.Wrap(DocValues.Singleton(new CannedSortedDocValues(ords)), BlockJoinSelector.Type.Min, parents, ToIter(children), true);
        AssertFalse(missingNotSelected.AdvanceExact(0));
        AssertTrue(missingNotSelected.AdvanceExact(3));
        AssertEquals(5, missingNotSelected.OrdValue);
        AssertTrue(missingNotSelected.AdvanceExact(10));
        AssertEquals(10, missingNotSelected.OrdValue);
    }

    private class CannedSortedDocValues : SortedDocValues
    {
        private readonly int[] ords;
        internal int docID = -1;

        public CannedSortedDocValues(int[] ords)
        {
            this.ords = ords;
        }

        public override int DocID => docID;

        public override int NextDoc()
        {
            while (true)
            {
                docID++;
                if (docID == ords.Length)
                {
                    docID = NoMoreDocs;
                    break;
                }

                if (ords[docID] != -1)
                {
                    break;
                }
            }

            return docID;
        }

        public override int Advance(int target)
        {
            if (target >= ords.Length)
            {
                docID = NoMoreDocs;
            }
            else
            {
                docID = target;
                if (ords[docID] == -1)
                {
                    NextDoc();
                }
            }

            return docID;
        }

        public override bool AdvanceExact(int target)
        {
            docID = target;
            return ords[docID] != -1;
        }

        public override int OrdValue
        {
            get
            {
                if (Asserts.Enabled && !(ords[docID] != -1))
                    throw new InvalidOperationException("ords[docID]!=-1");
                return ords[docID];
            }
        }

        public override long Cost => 5;

        public override BytesRef LookupOrd(int ord)
        {
            throw new NotSupportedException();
        }

        public override int ValueCount => 11;
    }

    public virtual void TestNumericSelector()
    {
        BitSet parents = new FixedBitSet(20);
        parents.Set(0);
        parents.Set(5);
        parents.Set(6);
        parents.Set(10);
        parents.Set(15);
        parents.Set(19);
        BitSet children = new FixedBitSet(20);
        children.Set(2);
        children.Set(3);
        children.Set(4);
        children.Set(12);
        children.Set(17);
        long[] longs = new long[20];
        BitSet docsWithValue = new FixedBitSet(20);
        docsWithValue.Set(2);
        longs[2] = 5;
        docsWithValue.Set(3);
        longs[3] = 7;
        docsWithValue.Set(4);
        longs[4] = 3;
        docsWithValue.Set(12);
        longs[12] = 10;
        docsWithValue.Set(18);
        longs[18] = 10;
        NumericDocValues mins = BlockJoinSelector.Wrap(DocValues.Singleton(new CannedNumericDocValues(longs, docsWithValue)), BlockJoinSelector.Type.Min, parents, ToIter(children), null);
        AssertEquals(5, NextDoc(mins, 5));
        AssertEquals(3, mins.LongValue);
        AssertEquals(15, NextDoc(mins, 15));
        AssertEquals(10, mins.LongValue);
        AssertNoMoreDoc(mins, 20);
        NumericDocValues maxs = BlockJoinSelector.Wrap(DocValues.Singleton(new CannedNumericDocValues(longs, docsWithValue)), BlockJoinSelector.Type.Max, parents, ToIter(children), null);
        AssertEquals(5, NextDoc(maxs, 5));
        AssertEquals(7, maxs.LongValue);
        AssertEquals(15, NextDoc(maxs, 15));
        AssertEquals(10, maxs.LongValue);
        AssertNoMoreDoc(maxs, 20);
    }

    private class CannedNumericDocValues : NumericDocValues
    {
        internal readonly IBits docsWithValue;
        internal readonly long[] values;
        internal int docID = -1;

        public CannedNumericDocValues(long[] values, IBits docsWithValue)
        {
            this.values = values;
            this.docsWithValue = docsWithValue;
        }

        public override int DocID => docID;

        public override int NextDoc()
        {
            while (true)
            {
                docID++;
                if (docID == values.Length)
                {
                    docID = NoMoreDocs;
                    break;
                }

                if (docsWithValue.Get(docID))
                {
                    break;
                }
            }

            return docID;
        }

        public override int Advance(int target)
        {
            if (target >= values.Length)
            {
                docID = NoMoreDocs;
                return docID;
            }
            else
            {
                docID = target - 1;
                return NextDoc();
            }
        }

        public override bool AdvanceExact(int target)
        {
            docID = target;
            return docsWithValue.Get(docID);
        }

        public override long LongValue => values[docID];

        public override long Cost => 5;
    }
}
