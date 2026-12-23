using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Util;
using Lucene.Search;
using static Lucene.Search.DocIdSetIterator;
using Lucene.Tests.Index;
using static Lucene.Tests.Index.AssertingLeafReader;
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
public class TestOverlaySortedNumericDocValues : LuceneTestCase
{
    private static readonly int MAX_DOC = 10;

    /// <summary>
    /// Position of an array-backed layer over ascending docs.
    /// </summary>
    private sealed class DocCursor
    {
        private readonly int[] docs;
        internal int index; // index of the first doc >= docID
        internal int docID = -1;

        internal DocCursor(int[] docs)
        {
            this.docs = docs;
        }

        internal int Advance(int target)
        {
            Seek(target);
            docID = index < docs.Length ? docs[index] : NO_MORE_DOCS;
            return docID;
        }

        internal bool AdvanceExact(int target)
        {
            Seek(target);
            docID = target;
            return index < docs.Length && docs[index] == target;
        }

        private void Seek(int target)
        {
            while (index < docs.Length && docs[index] < target)
            {
                index++;
            }
        }
    }

    /// <summary>
    /// Array-backed multi-valued layer. Like a codec's doc values, a doc's value cursor is restarted
    /// only by positioning the iterator. Wrapped with asserts, which fail on a value read past the
    /// doc's value count and on calls that break the iterator contract.
    /// </summary>
    private static SortedNumericDocValues MultiValued(int[] docs, long[][] values)
    {
        DocCursor cursor = new DocCursor(docs);
        SortedNumericDocValues layer = new AnonymousSortedNumericDocValues(cursor, values, docs);
        return AssertingSortedNumericDocValues.Create(layer, MAX_DOC);
    }

    private sealed class AnonymousSortedNumericDocValues(DocCursor cursor, long[][] values, int[] docs) : SortedNumericDocValues
    {
        internal int valueUpto;

        public override int DocID()
        {
            return cursor.docID;
        }

        public override int NextDoc()
        {
            return Advance(cursor.docID + 1);
        }

        public override int Advance(int target)
        {
            valueUpto = 0;
            return cursor.Advance(target);
        }

        public override bool AdvanceExact(int target)
        {
            valueUpto = 0;
            return cursor.AdvanceExact(target);
        }

        public override int DocValueCount()
        {
            return values[cursor.index].Length;
        }

        public override long NextValue()
        {
            return values[cursor.index][valueUpto++];
        }

        public override long Cost()
        {
            return docs.Length;
        }
    }

    /// <summary>
    /// Single-valued layer, the shape of an update delta: a numeric column wrapped with {@link
    /// DocValues#singleton}, with asserts.
    /// </summary>
    private static SortedNumericDocValues SingleValued(int[] docs, long[] values)
    {
        DocCursor cursor = new DocCursor(docs);
        NumericDocValues numeric = new AnonymousNumericDocValues(values, cursor, docs);
        return AssertingSortedNumericDocValues.Create(DocValues.Singleton(numeric), MAX_DOC);
    }

    private sealed class AnonymousNumericDocValues(long[] values, DocCursor cursor, int[] docs) : NumericDocValues
    {
        public override long LongValue()
        {
            return values[cursor.index];
        }

        public override int DocID()
        {
            return cursor.docID;
        }

        public override int NextDoc()
        {
            return Advance(cursor.docID + 1);
        }

        public override int Advance(int target)
        {
            return cursor.Advance(target);
        }

        public override bool AdvanceExact(int target)
        {
            return cursor.AdvanceExact(target);
        }

        public override long Cost()
        {
            return docs.Length;
        }
    }

    /// <summary>
    /// A multi-valued base on every doc with a single-valued update delta on docs 2 and 5. See {@link
    /// #expected} for its values.
    /// </summary>
    private static SortedNumericDocValues Overlay()
    {
        int[] docs = new int[MAX_DOC];
        long[][] values = new long[MAX_DOC][];
        for (int d = 0; d < MAX_DOC; d++)
        {
            docs[d] = d;
            values[d] = new long[] { 100 + d, 200 + d, 300 + d };
        }

        SortedNumericDocValues @base = MultiValued(docs, values);
        SortedNumericDocValues delta = SingleValued(new int[] { 2, 5 }, new long[] { 7, 9 });
        return new OverlaySortedNumericDocValues(new SortedNumericDocValues[] { delta, @base });
    }

    /// <summary>
    /// Values of {@link #overlay()} on the given doc.
    /// </summary>
    private static long[] Expected(int doc)
    {
        return doc switch
        {
            2 => new long[] { 7 },
            5 => new long[] { 9 },
            _ => new long[] { 100 + doc, 200 + doc, 300 + doc }
        };
    }

    private static long[] ReadValues(SortedNumericDocValues dv, int count)
    {
        long[] values = new long[count];
        for (int i = 0; i < count; i++)
        {
            values[i] = dv.NextValue();
        }

        return values;
    }

    /// <summary>
    /// Checks that the current doc has exactly the expected values.
    /// </summary>
    private static void AssertValues(SortedNumericDocValues dv, params long[] expected)
    {
        AssertEquals("doc " + dv.DocID(), expected.Length, dv.DocValueCount());
        AssertArrayEquals("doc " + dv.DocID(), expected, ReadValues(dv, expected.Length));
    }

    /// <summary>
    /// Checks that advanceExact finds the doc and that the doc has exactly the expected values.
    /// </summary>
    private static void AssertAdvanceExact(SortedNumericDocValues dv, int doc, params long[] expected)
    {
        AssertTrue("doc " + doc, dv.AdvanceExact(doc));
        AssertValues(dv, expected);
    }

    public virtual void TestNextDoc()
    {
        SortedNumericDocValues overlay = Overlay();
        IList<int> seen = new List<int>();
        for (int doc = overlay.NextDoc(); doc != NO_MORE_DOCS; doc = overlay.NextDoc())
        {
            seen.Add(doc);
            AssertValues(overlay, Expected(doc));
        }

        AssertEquals(ListUtils.Of(0, 1, 2, 3, 4, 5, 6, 7, 8, 9), seen);
    }

    /// <summary>
    /// advanceExact on the current doc reads its values again, whether the base layer (multi-valued)
    /// or the update delta (docs 2 and 5) supplies them.
    /// </summary>
    public virtual void TestAdvanceExactSameDoc()
    {
        SortedNumericDocValues overlay = Overlay();
        for (int doc = 0; doc < MAX_DOC; doc++)
        {
            for (int pass = 0; pass < 3; pass++)
            {
                AssertAdvanceExact(overlay, doc, Expected(doc));
            }
        }
    }

    /// <summary>
    /// Restarting must work whether none, some or all of the values were read before.
    /// </summary>
    public virtual void TestAdvanceExactSameDocAfterPartialRead()
    {
        foreach (int doc in new int[] { 4, 5 })
        { // the base's doc and the delta's doc
            for (int consumed = 0; consumed <= Expected(doc).Length; consumed++)
            {
                SortedNumericDocValues overlay = Overlay();
                AssertTrue(overlay.AdvanceExact(doc));
                AssertArrayEquals(DummyArrays.CopyOf(Expected(doc), consumed), ReadValues(overlay, consumed));
                AssertAdvanceExact(overlay, doc, Expected(doc));
            }
        }
    }

    /// <summary>
    /// advanceExact on the doc that nextDoc or advance landed on reads its values again.
    /// </summary>
    public virtual void TestAdvanceExactSameDocInterleavedWithIteration()
    {
        SortedNumericDocValues overlay = Overlay();
        AssertEquals(0, overlay.NextDoc());
        AssertValues(overlay, Expected(0));
        AssertAdvanceExact(overlay, 0, Expected(0));

        // iteration continues normally after a layer was re-positioned on the current doc
        AssertEquals(1, overlay.NextDoc());
        AssertValues(overlay, Expected(1));

        AssertEquals(4, overlay.Advance(4));
        ReadValues(overlay, 2);
        AssertAdvanceExact(overlay, 4, Expected(4));

        AssertEquals(5, overlay.NextDoc()); // the delta's doc
        AssertValues(overlay, Expected(5));
        AssertAdvanceExact(overlay, 5, Expected(5));

        AssertEquals(9, overlay.Advance(9));
        AssertValues(overlay, Expected(9));
        AssertAdvanceExact(overlay, 9, Expected(9));
        AssertEquals(NO_MORE_DOCS, overlay.NextDoc());
    }

    /// <summary>
    /// Sparse layers: repeated advanceExact on a doc without a value keeps returning false.
    /// </summary>
    public virtual void TestAdvanceExactSameDocWithoutValue()
    {
        SortedNumericDocValues @base = MultiValued(new int[] { 0, 4, 8 }, new long[][] { new long[] { 1, 2 }, new long[] { 3, 4, 5 }, new long[] { 6 } });
        SortedNumericDocValues delta = SingleValued(new int[] { 6 }, new long[] { 60 });
        SortedNumericDocValues overlay = new OverlaySortedNumericDocValues(new SortedNumericDocValues[] { delta, @base });

        for (int pass = 0; pass < 2; pass++)
        {
            AssertFalse(overlay.AdvanceExact(1));
        }

        for (int pass = 0; pass < 2; pass++)
        {
            AssertAdvanceExact(overlay, 4, 3, 4, 5);
        }

        for (int pass = 0; pass < 2; pass++)
        {
            AssertFalse(overlay.AdvanceExact(5));
        }

        for (int pass = 0; pass < 2; pass++)
        {
            AssertAdvanceExact(overlay, 6, 60);
        }

        AssertEquals(8, overlay.NextDoc());
        AssertValues(overlay, 6);
        AssertEquals(NO_MORE_DOCS, overlay.NextDoc());
    }

    /// <summary>
    /// Sorting reads a doc through a {@link SortedNumericSelector} twice: once to compare it with the
    /// bottom of the queue and once more to copy it into the queue.
    /// </summary>
    public virtual void TestSelectorReadsSameDocTwice()
    {
        foreach (SortedNumericSelector.Type type in Enum.GetValues<SortedNumericSelector.Type>())
        {
            NumericDocValues selected = SortedNumericSelector.Wrap(Overlay(), type, SortField.Type.LONG);
            for (int doc = 0; doc < MAX_DOC; doc++)
            {
                long[] values = Expected(doc);
                long expected = type switch
                {
                    SortedNumericSelector.Type.MIN => values[0],
                    SortedNumericSelector.Type.MAX => values[values.Length - 1]
                };
                for (int pass = 0; pass < 2; pass++)
                {
                    AssertTrue(selected.AdvanceExact(doc));
                    AssertEquals(type + " doc " + doc + " pass " + pass, expected, selected.LongValue());
                }
            }
        }
    }

    /// <summary>
    /// Random layers, random interleavings of nextDoc, advance and advanceExact (often on the current
    /// doc), and random partial reads, all checked against a model of the merged column.
    /// </summary>
    public virtual void TestRandom()
    {
        int iters = AtLeast(100);
        for (int iter = 0; iter < iters; iter++)
        {
            int numLayers = TestUtil.NextInt(Random(), 1, 5);
            SortedNumericDocValues[] layers = new SortedNumericDocValues[numLayers]; // newest first
            long[][] model = new long[MAX_DOC][]; // merged values per doc, null if no value
            for (int l = numLayers - 1; l >= 0; l--)
            { // oldest first, so newer layers overwrite model
                // update deltas are single-valued; also cover multi-valued newer layers
                bool single = l != numLayers - 1 && Random().NextInt(4) != 0;
                IList<int> docs = new List<int>();
                IList<long[]> values = new List<long[]>();
                int density = Random().NextInt(MAX_DOC + 1);
                for (int d = 0; d < MAX_DOC; d++)
                {
                    if (Random().NextInt(MAX_DOC) < density)
                    {
                        long[] v = new long[single ? 1 : TestUtil.NextInt(Random(), 1, 4)];
                        for (int j = 0; j < v.Length; j++)
                        {
                            v[j] = Random().NextInt(1000);
                        }

                        DummyArrays.Sort(v);
                        docs.Add(d);
                        values.Add(v);
                        model[d] = v;
                    }
                }

                int[] docArray = docs.ToArray();
                layers[l] = single ? SingleValued(docArray, values.Select(v => v[0]).ToArray()) : MultiValued(docArray, values.ToArray());
            }

            // assert that the test itself calls the overlay legally
            SortedNumericDocValues overlay = AssertingSortedNumericDocValues.Create(new OverlaySortedNumericDocValues(layers), MAX_DOC);
            int doc = -1;
            bool hasValue = false;
            for (int step = 0; step < 4 * MAX_DOC && doc != NO_MORE_DOCS; step++)
            {
                switch (Random().NextInt(4))
                {
                    case 0:
                        {
                            int expected = NextDocWithValue(model, doc + 1);
                            doc = overlay.NextDoc();
                            AssertEquals(expected, doc);
                            hasValue = doc != NO_MORE_DOCS;
                        }

                        break;
                    case 1:
                        {
                            int target = TestUtil.NextInt(Random(), doc + 1, MAX_DOC);
                            int expected = NextDocWithValue(model, target);
                            doc = overlay.Advance(target);
                            AssertEquals(expected, doc);
                            hasValue = doc != NO_MORE_DOCS;
                        }

                        break;
                    default:
                        {
                            // advanceExact, half the time on the doc the iterator is already on
                            int target = doc >= 0 && Random().NextBoolean() ? doc : TestUtil.NextInt(Random(), Math.Max(doc, 0), MAX_DOC - 1);
                            hasValue = overlay.AdvanceExact(target);
                            doc = target;
                            AssertEquals("doc " + doc, model[doc] != null, hasValue);
                        }

                        break;
                }

                if (hasValue)
                {
                    AssertEquals(model[doc].Length, overlay.DocValueCount());
                    int count = Random().NextInt(model[doc].Length + 1);
                    AssertArrayEquals("doc " + doc, DummyArrays.CopyOf(model[doc], count), ReadValues(overlay, count));
                }
            }
        }
    }

    /// <summary>
    /// The first doc >= target that has a value in the model, or NO_MORE_DOCS.
    /// </summary>
    private static int NextDocWithValue(long[][] model, int target)
    {
        for (int d = Math.Max(target, 0); d < MAX_DOC; d++)
        {
            if (model[d] != null)
            {
                return d;
            }
        }

        return NO_MORE_DOCS;
    }
}
