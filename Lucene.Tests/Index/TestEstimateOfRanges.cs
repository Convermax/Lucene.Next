using Lucene.Documents;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

/// <summary>
/// Our own: for a range in one dimension the number of points is estimated in a way that Java does not have. It has to say what the general way says.
/// </summary>
public class TestEstimateOfRanges : LuceneTestCase
{
    private class Range(byte[] lower, byte[] upper) : PointValues.IntersectVisitor
    {
        public override void Visit(int docID) => throw new InvalidOperationException();

        public override void Visit(int docID, byte[] packedValue) => throw new InvalidOperationException();

        public override PointValues.Relation Compare(byte[] minPackedValue, byte[] maxPackedValue)
        {
            if (minPackedValue.AsSpan().SequenceCompareTo(upper) > 0 || maxPackedValue.AsSpan().SequenceCompareTo(lower) < 0)
                return PointValues.Relation.CellOutsideQuery;
            return minPackedValue.AsSpan().SequenceCompareTo(lower) < 0 || maxPackedValue.AsSpan().SequenceCompareTo(upper) > 0 ? PointValues.Relation.CellCrossesQuery : PointValues.Relation.CellInsideQuery;
        }
    }

    private sealed class KnownRange(byte[] lower, byte[] upper) : Range(lower, upper)
    {
        private readonly byte[] lower = lower, upper = upper;

        internal override bool IsRange(out byte[] from, out byte[] to, out bool outside)
        {
            from = lower;
            to = upper;
            outside = false;
            return true;
        }
    }

    public virtual void TestRandomRanges()
    {
        int distinct = 1 << TestUtil.NextInt(Random(), 1, 30), count = AtLeast(20_000);
        using Directory dir = NewDirectory();
        using (IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())) { Codec = TestUtil.GetDefaultCodec() }))
        {
            for (int i = 0; i < count; i++)
                writer.AddDocument(new Document { new IntPoint("number", Number()) });
            writer.ForceMerge(1);
        }

        using DirectoryReader reader = DirectoryReader.Open(dir);
        PointValues points = GetOnlyLeafReader(reader).GetPointValues("number");
        // the one that stays remembers where it was
        PointValues.IPointTree tree = points.GetPointTree();
        for (int round = 0; round < 2000; round++)
        {
            int a = Number(), b = Number();
            byte[] lower = Bytes(Random().NextInt(4) == 0 ? int.MinValue : Math.Min(a, b)), upper = Bytes(Random().NextInt(4) == 0 ? int.MaxValue : Math.Max(a, b));
            if (Random().NextInt(20) == 0)
                (lower, upper) = (upper, lower);
            PointValues.IntersectVisitor plain = new Range(lower, upper), known = new KnownRange(lower, upper);
            long expected = points.EstimatePointCount(plain);
            AssertEquals(expected, points.EstimatePointCount(known));
            foreach (long bound in new[] { 0, 1, expected / 2, expected - 1, expected, expected + 1, long.MaxValue })
                AssertEquals(PointValues.IsEstimatedPointCountGreaterThanOrEqualTo(plain, points.GetPointTree(), bound), PointValues.IsEstimatedPointCountGreaterThanOrEqualTo(known, tree, bound));
            AssertFalse(tree.MoveToParent());
            // whoever walks over the tree after that finds what is there
            if (Random().NextInt(50) == 0)
                AssertEquals(points.EstimatePointCount(plain), Walk(tree, plain));
        }

        int Number() => Random().NextInt(distinct) - distinct / 3;
    }

    private static byte[] Bytes(int number)
    {
        byte[] bytes = new byte[sizeof(int)];
        NumericUtils.IntToSortableBytes(number, bytes, 0);
        return bytes;
    }

    private static long Walk(PointValues.IPointTree tree, PointValues.IntersectVisitor visitor)
    {
        switch (visitor.Compare(tree.MinPackedValue, tree.MaxPackedValue))
        {
            case PointValues.Relation.CellOutsideQuery:
                return 0;
            case PointValues.Relation.CellInsideQuery:
                return tree.Count;
            default:
                if (!tree.MoveToChild())
                    return (tree.Count + 1) / 2;
                long sum = 0;
                do
                    sum += Walk(tree, visitor);
                while (tree.MoveToSibling());
                tree.MoveToParent();
                return sum;
        }
    }
}
