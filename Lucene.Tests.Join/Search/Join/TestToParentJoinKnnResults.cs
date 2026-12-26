using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search.Join;

public class TestToParentJoinKnnResults : LuceneTestCase
{
    public virtual void TestNeighborsProduct()
    {
        // make sure we have the sign correct
        BitSet parentBitSet = BitSet.Of(new IntArrayDocIdSetIterator(new int[] { 1, 3, 5 }, 3), 6);
        DiversifyingNearestChildrenKnnCollector nn = new DiversifyingNearestChildrenKnnCollector(2, int.MaxValue, parentBitSet);
        AssertTrue(nn.Collect(2, 0.5F));
        AssertTrue(nn.Collect(0, 0.2F));
        AssertTrue(nn.Collect(4, 1F));
        AssertEquals(0.5F, nn.MinCompetitiveSimilarity, 0);
        TopDocs topDocs = nn.GetTopDocs();
        AssertEquals(topDocs.ScoreDocs[0].Score, 1F, 0);
        AssertEquals(topDocs.ScoreDocs[1].Score, 0.5F, 0);
    }

    public virtual void TestInsertions()
    {
        int[] nodes = new int[] { 4, 1, 5, 7, 8, 10, 2 };
        float[] scores = new float[] { 1F, 0.5F, 0.6F, 2F, 2F, 1.2F, 4F };
        BitSet parentBitSet = BitSet.Of(new IntArrayDocIdSetIterator(new int[] { 3, 6, 9, 12 }, 4), 13);
        DiversifyingNearestChildrenKnnCollector results = new DiversifyingNearestChildrenKnnCollector(7, int.MaxValue, parentBitSet);
        for (int i = 0; i < nodes.Length; i++)
        {
            results.Collect(nodes[i], scores[i]);
        }

        TopDocs topDocs = results.GetTopDocs();
        int[] sortedNodes = new int[topDocs.ScoreDocs.Length];
        float[] sortedScores = new float[topDocs.ScoreDocs.Length];
        for (int i = 0; i < topDocs.ScoreDocs.Length; i++)
        {
            sortedNodes[i] = topDocs.ScoreDocs[i].Doc;
            sortedScores[i] = topDocs.ScoreDocs[i].Score;
        }

        AssertArrayEquals(new int[] { 2, 7, 10, 4 }, sortedNodes);
        AssertArrayEquals(new float[] { 4F, 2F, 1.2F, 1F }, sortedScores, 0F);
    }

    public virtual void TestInsertionWithOverflow()
    {
        int[] nodes = new int[] { 4, 1, 5, 7, 8, 10, 2, 12, 14 };
        float[] scores = new float[] { 1F, 0.5F, 0.6F, 2F, 2F, 3F, 4F, 1F, 0.2F };
        BitSet parentBitSet = BitSet.Of(new IntArrayDocIdSetIterator(new int[] { 3, 6, 9, 11, 13, 15 }, 6), 16);
        DiversifyingNearestChildrenKnnCollector results = new DiversifyingNearestChildrenKnnCollector(5, int.MaxValue, parentBitSet);
        for (int i = 0; i < nodes.Length - 1; i++)
        {
            results.Collect(nodes[i], scores[i]);
        }

        AssertFalse(results.Collect(nodes[nodes.Length - 1], scores[nodes.Length - 1]));
        int[] sortedNodes = new int[5];
        float[] sortedScores = new float[5];
        TopDocs topDocs = results.GetTopDocs();
        for (int i = 0; i < topDocs.ScoreDocs.Length; i++)
        {
            sortedNodes[i] = topDocs.ScoreDocs[i].Doc;
            sortedScores[i] = topDocs.ScoreDocs[i].Score;
        }

        AssertArrayEquals(new int[] { 2, 10, 7, 4, 12 }, sortedNodes);
        AssertArrayEquals(new float[] { 4F, 3F, 2F, 1F, 1F }, sortedScores, 0F);
    }

    public virtual void TestRandomInsertionsWithOverflow()
    {
        int[] parents = new int[100];
        IList<int> children = new List<int>();
        IList<float> childrenScores = new List<float>();
        int previousParent = -1;
        int nextParent = Random().NextInt(50) + 2;
        for (int i = 0; i < 100; i++)
        {
            for (int j = previousParent + 1; j < nextParent; j++)
            {
                children.Add(j);
                childrenScores.Add(Random().NextFloat());
            }

            parents[i] = nextParent;
            previousParent = nextParent;
            nextParent = Random().NextInt(50) + 2 + previousParent;
        }

        Collections.Shuffle(children, Random());
        BitSet parentBitSet = BitSet.Of(new IntArrayDocIdSetIterator(parents, parents.Length), nextParent + 1);
        DiversifyingNearestChildrenKnnCollector results = new DiversifyingNearestChildrenKnnCollector(20, int.MaxValue, parentBitSet);
        for (int i = 0; i < children.Count; i++)
        {
            results.Collect(children[i], childrenScores[i]);
        }
    }

    internal class IntArrayDocIdSetIterator : AbstractDocIdSetIterator
    {
        private readonly int[] docs;
        private readonly int length;
        private int i = 0;

        internal IntArrayDocIdSetIterator(int[] docs, int length)
        {
            this.docs = docs;
            this.length = length;
        }

        public override int NextDoc()
        {
            if (i >= length)
            {
                return NoMoreDocs;
            }

            return doc = docs[i++];
        }

        public override int Advance(int target)
        {
            int bound = 1;
            // given that we use this for small arrays only, this is very unlikely to overflow
            while (i + bound < length && docs[i + bound] < target)
            {
                bound *= 2;
            }

            i = Arrays.BinarySearch(docs, i + bound / 2, Math.Min(i + bound + 1, length), target);
            if (i < 0)
            {
                i = -1 - i;
            }

            return doc = docs[i++];
        }

        public override long Cost => length;
    }
}
