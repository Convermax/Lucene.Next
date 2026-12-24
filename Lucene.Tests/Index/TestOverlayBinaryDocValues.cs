using J2N;
using Lucene.Search;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestOverlayBinaryDocValues : LuceneTestCase
{
    private static BinaryDocValues Sparse(int[] docs, string[] values)
    {
        return new AnonymousBinaryDocValues(values, docs);
    }

    private sealed class AnonymousBinaryDocValues(string[] values, int[] docs) : BinaryDocValues
    {
        internal int i = -1;
        internal int doc = -1;

        public override BytesRef BinaryValue()
        {
            return new BytesRef(values[i]);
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

    public virtual void TestAdvanceExactNewestWins()
    {
        BinaryDocValues @base = Sparse(new int[] { 0, 1, 2, 3 }, new string[] { "a0", "a1", "a2", "a3" });
        BinaryDocValues d1 = Sparse(new int[] { 1, 2 }, new string[] { "b1", "b2" });
        BinaryDocValues d2 = Sparse(new int[] { 2 }, new string[] { "c2" });
        string[] expected = new string[] { "a0", "b1", "c2", "a3" };

        OverlayBinaryDocValues overlay = new OverlayBinaryDocValues(new BinaryDocValues[] { d2, d1, @base });
        for (int doc = 0; doc < 4; doc++)
        {
            AssertTrue("doc " + doc, overlay.AdvanceExact(doc));
            AssertEquals("doc " + doc, new BytesRef(expected[doc]), overlay.BinaryValue());
        }
    }

    public virtual void TestNextDocUnionMerge()
    {
        BinaryDocValues @base = Sparse(new int[] { 0, 4 }, new string[] { "a0", "a4" });
        BinaryDocValues d1 = Sparse(new int[] { 4, 6 }, new string[] { "b4", "b6" }); // newest wins on doc 4
        OverlayBinaryDocValues overlay = new OverlayBinaryDocValues(new BinaryDocValues[] { d1, @base });

        IList<int> seen = new List<int>();
        IList<string> vals = new List<string>();
        for (int doc = overlay.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = overlay.NextDoc())
        {
            seen.Add(doc);
            vals.Add(overlay.BinaryValue().Utf8ToString());
        }

        AssertEquals(ListUtils.Of(0, 4, 6), seen);
        AssertEquals(ListUtils.Of("a0", "b4", "b6"), vals);
    }
}
