using Lucene.Document;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using static Lucene.Tests.Util.LuceneTestCase;
using Lucene.Util;
using Lucene.Search;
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
public class TestOverlayNumericDocValues : LuceneTestCase
{
    /// <summary>
    /// Sparse array-backed {@link NumericDocValues} over ascending docs; used in one access mode per
    /// instance.
    /// </summary>
    private static NumericDocValues Sparse(int[] docs, long[] values)
    {
        return new AnonymousNumericDocValues(values, docs);
    }

    private sealed class AnonymousNumericDocValues(long[] values, int[] docs) : NumericDocValues
    {
        internal int i = -1;
        internal int doc = -1;

        public override long LongValue()
        {
            return values[i];
        }

        public override int DocID()
        {
            return doc;
        }

        public override int Advance(int target)
        {
            i++;
            while (i < docs.Length && docs[i] < target)
            {
                i++;
            }

            doc = i < docs.Length ? docs[i] : DocIdSetIterator.NO_MORE_DOCS;
            return doc;
        }

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override bool AdvanceExact(int target)
        {
            int j = Math.Max(i, 0);
            while (j < docs.Length && docs[j] < target)
            {
                j++;
            }

            i = j;
            doc = target;
            return i < docs.Length && docs[i] == target;
        }

        public override long Cost()
        {
            return docs.Length;
        }
    }

    /// <summary>
    /// base dense 0..9, an older delta on {2,5}, a newest delta on {5,7}: newest wins on doc 5.
    /// </summary>
    public virtual void TestAdvanceExactNewestWins()
    {
        NumericDocValues @base = Sparse(new int[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 }, new long[] { 100, 101, 102, 103, 104, 105, 106, 107, 108, 109 });
        NumericDocValues d1 = Sparse(new int[] { 2, 5 }, new long[] { 201, 205 });
        NumericDocValues d2 = Sparse(new int[] { 5, 7 }, new long[] { 305, 307 });
        long[] expected = new long[] { 100, 101, 201, 103, 104, 305, 106, 307, 108, 109 };

        OverlayNumericDocValues overlay = new OverlayNumericDocValues(new NumericDocValues[] { d2, d1, @base });
        for (int doc = 0; doc < 10; doc++)
        {
            AssertTrue("doc " + doc, overlay.AdvanceExact(doc));
            AssertEquals("doc " + doc, expected[doc], overlay.LongValue());
        }
    }

    public virtual void TestNextDocUnionMerge()
    {
        NumericDocValues @base = Sparse(new int[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 }, new long[] { 100, 101, 102, 103, 104, 105, 106, 107, 108, 109 });
        NumericDocValues d1 = Sparse(new int[] { 2, 5 }, new long[] { 201, 205 });
        NumericDocValues d2 = Sparse(new int[] { 5, 7 }, new long[] { 305, 307 });
        long[] expected = new long[] { 100, 101, 201, 103, 104, 305, 106, 307, 108, 109 };

        OverlayNumericDocValues overlay = new OverlayNumericDocValues(new NumericDocValues[] { d2, d1, @base });
        IList<int> seen = new List<int>();
        for (int doc = overlay.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = overlay.NextDoc())
        {
            seen.Add(doc);
            AssertEquals("doc " + doc, expected[doc], overlay.LongValue());
        }

        AssertEquals(ListUtils.Of(0, 1, 2, 3, 4, 5, 6, 7, 8, 9), seen);
    }

    /// <summary>
    /// Sparse base: docs not covered by any layer have no value; the union still merges correctly.
    /// </summary>
    public virtual void TestSparseBaseNextDocAndAdvanceExact()
    {
        NumericDocValues @base = Sparse(new int[] { 0, 4 }, new long[] { 100, 104 });
        NumericDocValues d1 = Sparse(new int[] { 4, 6 }, new long[] { 204, 206 }); // newest wins on doc 4
        OverlayNumericDocValues overlay = new OverlayNumericDocValues(new NumericDocValues[] { d1, @base });

        IList<int> seen = new List<int>();
        for (int doc = overlay.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = overlay.NextDoc())
        {
            seen.Add(doc);
        }

        AssertEquals(ListUtils.Of(0, 4, 6), seen);

        OverlayNumericDocValues ra = new OverlayNumericDocValues(new NumericDocValues[] { Sparse(new int[] { 4, 6 }, new long[] { 204, 206 }), Sparse(new int[] { 0, 4 }, new long[] { 100, 104 }) });
        AssertTrue(ra.AdvanceExact(0));
        AssertEquals(100, ra.LongValue());
        AssertFalse("doc 1 has no value", ra.AdvanceExact(1));
        AssertTrue(ra.AdvanceExact(4));
        AssertEquals(204, ra.LongValue()); // newest layer wins
        AssertFalse("doc 5 has no value", ra.AdvanceExact(5));
        AssertTrue(ra.AdvanceExact(6));
        AssertEquals(206, ra.LongValue());
    }

    public virtual void TestAdvanceSkips()
    {
        NumericDocValues @base = Sparse(new int[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 }, new long[] { 100, 101, 102, 103, 104, 105, 106, 107, 108, 109 });
        NumericDocValues d1 = Sparse(new int[] { 5 }, new long[] { 205 });
        OverlayNumericDocValues overlay = new OverlayNumericDocValues(new NumericDocValues[] { d1, @base });
        AssertEquals(5, overlay.Advance(5));
        AssertEquals(205, overlay.LongValue());
        AssertEquals(6, overlay.NextDoc());
        AssertEquals(106, overlay.LongValue());
        AssertEquals(9, overlay.Advance(9));
        AssertEquals(109, overlay.LongValue());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, overlay.NextDoc());
    }

    /// <summary>
    /// Array-backed {@link NumericDocValues} that, unlike {@link #sparse}, supports every access
    /// pattern on one instance, and fails on a call the iterator contract does not allow.
    /// </summary>
    private static NumericDocValues Strict(int[] docs, long[] values)
    {
        return new AnonymousNumericDocValues1(docs, values);
    }

    private sealed class AnonymousNumericDocValues1(int[] docs, long[] values) : NumericDocValues
    {
        internal int doc = -1;
        internal int idx = -1; // index of the first doc >= doc
        internal bool onValue;

        private int LowerBound(int target)
        {
            int i = Array.BinarySearch(docs, target);
            return i >= 0 ? i : -i - 1;
        }

        public override long LongValue()
        {
            if (onValue == false)
            {
                throw new InvalidOperationException("longValue() without a value on doc " + doc);
            }

            return values[idx];
        }

        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            return Advance(doc + 1);
        }

        public override int Advance(int target)
        {
            if (target <= doc)
            {
                throw new InvalidOperationException("advance(" + target + ") from doc " + doc);
            }

            idx = LowerBound(target);
            doc = idx < docs.Length ? docs[idx] : DocIdSetIterator.NO_MORE_DOCS;
            onValue = idx < docs.Length;
            return doc;
        }

        public override bool AdvanceExact(int target)
        {
            if (target < doc)
            {
                throw new InvalidOperationException("advanceExact(" + target + ") from doc " + doc);
            }

            idx = LowerBound(target);
            doc = target;
            onValue = idx < docs.Length && docs[idx] == target;
            return onValue;
        }

        public override int DocIDRunEnd()
        {
            if (onValue == false)
            {
                throw new InvalidOperationException("docIDRunEnd() without a value on doc " + doc);
            }

            int i = idx;
            while (i + 1 < docs.Length && docs[i + 1] == docs[i] + 1)
            {
                i++;
            }

            return docs[i] + 1;
        }

        public override long Cost()
        {
            return docs.Length;
        }
    }

    /// <summary>
    /// Random layers read through a random mix of advanceExact, advance, nextDoc, longValues and
    /// docIDRunEnd on one instance, against the newest-wins model.
    /// </summary>
    public virtual void TestRandomInterleavedAccess()
    {
        for (int iter = 0; iter < AtLeast(200); iter++)
        {
            int maxDoc = TestUtil.NextInt(Random(), 1, 500);
            int numLayers = TestUtil.NextInt(Random(), 1, 5);
            int[][] layerDocs = new int[numLayers][];
            long[][] layerValues = new long[numLayers][];
            long?[] expected = new long?[maxDoc];
            // oldest (the base) first, so newer layers overwrite the model
            for (int l = numLayers - 1; l >= 0; l--)
            {
                bool isBase = l == numLayers - 1;
                double density = isBase && Random().NextBoolean() ? 1.0 : Random().NextDouble() * (isBase ? 1 : 0.2);
                IList<int> docs = new List<int>();
                for (int d = 0; d < maxDoc; d++)
                {
                    if (Random().NextDouble() < density)
                    {
                        docs.Add(d);
                    }
                }

                layerDocs[l] = docs.ToArray();
                layerValues[l] = new long[docs.Count];
                for (int i = 0; i < docs.Count; i++)
                {
                    layerValues[l][i] = Random().NextLong();
                    expected[docs[i]] = layerValues[l][i];
                }
            }

            NumericDocValues[] layers = new NumericDocValues[numLayers];
            for (int l = 0; l < numLayers; l++)
            {
                layers[l] = Strict(layerDocs[l], layerValues[l]);
            }

            OverlayNumericDocValues overlay = new OverlayNumericDocValues(layers);

            int doc = -1;
            while (true)
            {
                int op = Random().NextInt(5);
                if (op == 0)
                { // advanceExact
                    int target = TestUtil.NextInt(Random(), Math.Max(doc, 0), maxDoc - 1);
                    bool has = overlay.AdvanceExact(target);
                    doc = target;
                    AssertEquals(target, overlay.DocID());
                    AssertEquals("doc " + target, expected[target] != null, has);
                    if (has)
                    {
                        AssertEquals("doc " + target, (long)expected[target], overlay.LongValue());
                    }
                }
                else if (op == 1 || op == 2)
                { // advance or nextDoc
                    int target = op == 2 ? doc + 1 : TestUtil.NextInt(Random(), doc + 1, maxDoc + 2);
                    int got = op == 2 ? overlay.NextDoc() : overlay.Advance(target);
                    int want = DocIdSetIterator.NO_MORE_DOCS;
                    for (int d = target; d < maxDoc; d++)
                    {
                        if (expected[d] != null)
                        {
                            want = d;
                            break;
                        }
                    }

                    AssertEquals("advance to " + target, want, got);
                    if (got == DocIdSetIterator.NO_MORE_DOCS)
                    {
                        break;
                    }

                    doc = got;
                    AssertEquals("doc " + got, (long)expected[got], overlay.LongValue());
                }
                else if (op == 3)
                { // longValues over a sorted random sample from the current doc on
                    int from = Math.Max(doc, 0);
                    IList<int> sample = new List<int>();
                    for (int d = from; d < maxDoc; d++)
                    {
                        if (Random().NextInt(4) == 0)
                        {
                            sample.Add(d);
                        }
                    }

                    if (sample.IsEmpty())
                    {
                        continue;
                    }

                    int offset = Random().NextInt(3);
                    int[] docs = new int[offset + sample.Count];
                    for (int i = 0; i < sample.Count; i++)
                    {
                        docs[offset + i] = sample[i];
                    }

                    long[] values = new long[offset + sample.Count];
                    long missing = Random().NextLong();
                    overlay.LongValues(sample.Count, docs, offset, values, offset, missing);
                    for (int i = 0; i < sample.Count; i++)
                    {
                        long? want = expected[sample[i]];
                        AssertEquals("doc " + sample[i], want == null ? missing : want, values[offset + i]);
                    }

                    doc = sample[sample.Count - 1];
                    AssertEquals(doc, overlay.DocID());
                }
                else if (doc >= 0 && expected[doc] != null && overlay.AdvanceExact(doc))
                { // run end
                    int runEnd = overlay.DocIDRunEnd();
                    AssertTrue("run end " + runEnd + " on doc " + doc, runEnd > doc && runEnd <= maxDoc);
                    for (int d = doc; d < runEnd; d++)
                    {
                        AssertNotNull("doc " + d + " in the run of " + doc, expected[d]);
                    }

                    AssertEquals((long)expected[doc], overlay.LongValue());
                }

                if (doc >= maxDoc - 1 && Random().NextInt(4) == 0)
                {
                    break;
                }
            }
        }
    }
}
