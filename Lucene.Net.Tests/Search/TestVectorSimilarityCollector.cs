using Org.Apache.Lucene.Tests.Util;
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

namespace Org.Apache.Lucene.Search;
public class TestVectorSimilarityCollector : LuceneTestCase
{
    public virtual void TestResultCollection()
    {
        float traversalSimilarity = 0.3F, resultSimilarity = 0.5F;
        VectorSimilarityCollector collector = new VectorSimilarityCollector(traversalSimilarity, resultSimilarity, int.MaxValue);
        int[] nodes = new[]
        {
            1,
            5,
            10,
            4,
            8,
            3,
            2,
            6,
            7,
            9
        };
        float[] scores = new[]
        {
            0.1F,
            0.2F,
            0.3F,
            0.5F,
            0.2F,
            0.6F,
            0.9F,
            0.3F,
            0.7F,
            0.8F
        };
        float[] minCompetitiveSimilarities = new float[nodes.Length];
        for (int i = 0; i < nodes.Length; i++)
        {
            collector.Collect(nodes[i], scores[i]);
            minCompetitiveSimilarities[i] = collector.MinCompetitiveSimilarity();
        }

        ScoreDoc[] scoreDocs = collector.TopDocs().scoreDocs;
        int[] resultNodes = new int[scoreDocs.Length];
        float[] resultScores = new float[scoreDocs.Length];
        for (int i = 0; i < scoreDocs.Length; i++)
        {
            resultNodes[i] = scoreDocs[i].doc;
            resultScores[i] = scoreDocs[i].score;
        }

        // All nodes above resultSimilarity appear in order of collection
        AssertArrayEquals(new int[] { 4, 3, 2, 7, 9 }, resultNodes);
        AssertArrayEquals(new float[] { 0.5F, 0.6F, 0.9F, 0.7F, 0.8F }, resultScores, 0.001F);
        // Min competitive similarity is minimum of traversalSimilarity or best result encountered
        AssertArrayEquals(new float[] { 0.1F, 0.2F, 0.3F, 0.3F, 0.3F, 0.3F, 0.3F, 0.3F, 0.3F, 0.3F }, minCompetitiveSimilarities, 0.001F);
    }
}