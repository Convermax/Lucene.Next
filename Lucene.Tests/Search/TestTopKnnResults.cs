using Lucene.Tests.Util;

namespace Lucene.Search;

public class TestTopKnnResults : LuceneTestCase
{
    public virtual void TestCollectAndProvideResults()
    {
        TopKnnCollector results = new TopKnnCollector(5, int.MaxValue);
        int[] nodes = new int[]
        {
            4,
            1,
            5,
            7,
            8,
            10,
            2
        };
        float[] scores = new float[]
        {
            1F,
            0.5F,
            0.6F,
            2F,
            2F,
            1.2F,
            4F
        };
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

        AssertArrayEquals(new int[] { 2, 7, 8, 10, 4 }, sortedNodes);
        AssertArrayEquals(new float[] { 4F, 2F, 2F, 1.2F, 1F }, sortedScores, 0F);
    }
}
