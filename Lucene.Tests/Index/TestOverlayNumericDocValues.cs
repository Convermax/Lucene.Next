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
}
