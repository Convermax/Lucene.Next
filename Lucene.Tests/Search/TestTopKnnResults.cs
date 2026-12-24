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

        TopDocs topDocs = results.TopDocs();
        int[] sortedNodes = new int[topDocs.scoreDocs.Length];
        float[] sortedScores = new float[topDocs.scoreDocs.Length];
        for (int i = 0; i < topDocs.scoreDocs.Length; i++)
        {
            sortedNodes[i] = topDocs.scoreDocs[i].doc;
            sortedScores[i] = topDocs.scoreDocs[i].score;
        }

        AssertArrayEquals(new int[] { 2, 7, 8, 10, 4 }, sortedNodes);
        AssertArrayEquals(new float[] { 4F, 2F, 2F, 1.2F, 1F }, sortedScores, 0F);
    }
}
