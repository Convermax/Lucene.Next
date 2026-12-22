using Lucene.Codecs.Lucene104;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Util;
using Lucene.Util;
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

namespace Lucene.Misc.Index;
public class TestBpVectorReorderer : LuceneTestCase
{
    public static readonly string FIELD_NAME = "knn";
    internal BpVectorReorderer reorderer;
    public override void SetUp()
    {
        base.SetUp();
        reorderer = new BpVectorReorderer(FIELD_NAME);
        reorderer.SetMinPartitionSize(1);
        reorderer.SetMaxIters(10);
    }

    private void CreateQuantizedIndex(Lucene.Store.Directory dir, IList<float[]> vectors)
    {
        Lucene.Index.IndexWriterConfig cfg = new Lucene.Index.IndexWriterConfig();
        cfg.SetCodec(TestUtil.AlwaysKnnVectorsFormat(new Lucene104HnswScalarQuantizedVectorsFormat(8, 32)));
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, cfg))
        {
            int i = 0;
            foreach (float[] vector in vectors)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new KnnFloatVectorField(FIELD_NAME, vector));
                doc.Add(new StoredField("id", i++));
                writer.AddDocument(doc);
            }
        }
    }

    public virtual void TestRandom()
    {
        IList<float[]> points = new List<float[]>();
        // This test may fail for small N; 100 seems big enough for the law of large numbers to make it
        // work w/very high probability
        for (int i = 0; i < 100; i++)
        {
            points.Add(new float[] { Random().NextFloat(), Random().NextFloat(), Random().NextFloat() });
        }

        double closestDistanceSum = SumClosestDistances(points);
        // run one iter so we can see what it did
        reorderer.SetMaxIters(1);
        Lucene.Index.Sorter.DocMap map = reorderer.ComputeValueMap(FloatVectorValues.FromFloats(points, 3), VectorSimilarityFunction.EUCLIDEAN, null);
        IList<float[]> reordered = new List<float[]>();
        for (int i = 0; i < points.Count; i++)
        {
            reordered.Add(points[map.NewToOld(i)]);
        }

        double reorderedClosestDistanceSum = SumClosestDistances(reordered);
        AssertTrue(reorderedClosestDistanceSum + ">" + closestDistanceSum, reorderedClosestDistanceSum <= closestDistanceSum);
    }

    // Compute the sum of (for each point, the absolute difference between its ordinal and the ordinal
    // of its closest neighbor in Euclidean space) as a measure of whether the reordering successfully
    // brought vector-space neighbors closer together in ordinal space.
    private static double SumClosestDistances(IList<float[]> points)
    {
        int sum = 0;
        for (int i = 0; i < points.Count; i++)
        {
            int closest = -1;
            double closeness = double.MaxValue;
            for (int j = 0; j < points.Count; j++)
            {
                if (j == i)
                {
                    continue;
                }

                double distance = VectorUtil.SquareDistance(points[i], points[j]);
                if (distance < closeness)
                {
                    closest = j;
                    closeness = distance;
                }
            }

            sum += Math.Abs(closest - i);
        }

        return sum;
    }

    public virtual void TestEuclideanLinear()
    {
        DoTestEuclideanLinear(null);
    }

    public virtual void TestQuantizedIndex()
    {
        DoTestQuantizedIndex(null);
    }

    public virtual void TestEuclideanLinearConcurrent()
    {
        int concurrency = Random().NextInt(7) + 1;
        // The default ForkJoinPool implementation uses a thread factory that removes all permissions on
        // threads, so we need to create our own to avoid tests failing with FS-based directories.
        ForkJoinPool pool = new ForkJoinPool(concurrency, ((p) => new ForkJoinWorkerThread(p)), null, Random().NextBoolean());
        try
        {
            DoTestEuclideanLinear(pool);
        }
        finally
        {
            pool.Shutdown();
        }
    }

    private void DoTestEuclideanLinear(Executor executor)
    {
        // a set of 2d points on a line
        IList<float[]> vectors = RandomLinearVectors();
        IList<float[]> shuffled = ShuffleVectors(vectors);
        TaskExecutor taskExecutor = GetTaskExecutor(executor);
        Lucene.Index.Sorter.DocMap map = reorderer.ComputeValueMap(FloatVectorValues.FromFloats(shuffled, 2), VectorSimilarityFunction.EUCLIDEAN, taskExecutor);
        VerifyEuclideanLinear(map, vectors, shuffled);
    }

    private static TaskExecutor GetTaskExecutor(Executor executor)
    {
        TaskExecutor taskExecutor;
        if (executor != null)
        {
            taskExecutor = new TaskExecutor(executor);
        }
        else
        {
            taskExecutor = null;
        }

        return taskExecutor;
    }

    private void DoTestQuantizedIndex(Executor executor)
    {
        // a set of 2d points on a line
        IList<float[]> vectors = RandomLinearVectors();
        IList<float[]> shuffled = ShuffleVectors(vectors);
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            CreateQuantizedIndex(dir, shuffled);
            reorderer.ReorderIndexDirectory(dir, executor);
            int[] newToOld = new int[vectors.Count];
            int[] oldToNew = new int[vectors.Count];
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                LeafReader leafReader = GetOnlyLeafReader(reader);
                for (int docid = 0; docid < reader.MaxDoc(); docid++)
                {
                    if (leafReader.GetLiveDocs() == null || leafReader.GetLiveDocs()[docid])
                    {
                        int oldid = int.Parse(leafReader.StoredFields().Document(docid)["id"]);
                        newToOld[docid] = oldid;
                        oldToNew[oldid] = docid;
                    }
                    else
                    {
                        newToOld[docid] = -1;
                    }
                }
            }

            VerifyEuclideanLinear(new AnonymousDocMap(oldToNew, newToOld), vectors, shuffled);
        }
    }

    private sealed class AnonymousDocMap : Lucene.Index.Sorter.DocMap
    {
        private readonly int[] oldToNew;
        private readonly int[] newToOld;
        public AnonymousDocMap(int[] oldToNew, int[] newToOld)
        {
            this.oldToNew = oldToNew;
            this.newToOld = newToOld;
        }

        public override int OldToNew(int docID)
        {
            return oldToNew[docID];
        }

        public override int NewToOld(int docID)
        {
            return newToOld[docID];
        }

        public override int Size()
        {
            return newToOld.Length;
        }
    }

    private static IList<float[]> ShuffleVectors(IList<float[]> vectors)
    {
        IList<float[]> shuffled = new List<float[]>(vectors);
        Collections.Shuffle(shuffled, Random());
        return shuffled;
    }

    private static IList<float[]> RandomLinearVectors()
    {
        int n = Random().NextInt(100) + 10;
        IList<float[]> vectors = new List<float[]>();
        float b = Random().NextFloat();
        float m = Random().NextFloat();
        float x = Random().NextFloat();
        for (int i = 0; i < n; i++)
        {
            vectors.Add(new float[] { x, m * x + b });
            x += Random().NextFloat();
        }

        return vectors;
    }

    private static void VerifyEuclideanLinear(Lucene.Index.Sorter.DocMap map, IList<float[]> vectors, IList<float[]> shuffled)
    {
        int count = shuffled.Count;
        AssertEquals(count, map.Size());
        float[] midPoint = vectors[count / 2];
        float[] first = shuffled[map.NewToOld(0)];
        bool lowFirst = first[0] < midPoint[0];
        for (int i = 0; i < count; i++)
        {
            int oldIndex = map.NewToOld(i);
            AssertEquals(i, map.OldToNew(oldIndex));
            // check the "new" order
            float[] v = shuffled[oldIndex];
            // first the low vectors, then the high ones, or the other way. Within any given block the
            // partitioning is kind of arbitrary -
            // we don't get a global ordering
            if (i < count / 2 == lowFirst)
            {
                AssertTrue("out of order at " + i, v[0] <= midPoint[0] && v[1] <= midPoint[1]);
            }
            else
            {
                AssertTrue("out of order at " + i, v[0] >= midPoint[0] && v[1] >= midPoint[1]);
            }
        }
    }

    public virtual void TestDotProductCircular()
    {
        DoTestDotProductCircular(null);
    }

    public virtual void TestDotProductConcurrent()
    {
        int concurrency = Random().NextInt(7) + 1;
        // The default ForkJoinPool implementation uses a thread factory that removes all permissions on
        // threads, so we need to create our own to avoid tests failing with FS-based directories.
        ForkJoinPool pool = new ForkJoinPool(concurrency, ((p) => new ForkJoinWorkerThread(p)), null, Random().NextBoolean());
        try
        {
            DoTestDotProductCircular(new TaskExecutor(pool));
        }
        finally
        {
            pool.Shutdown();
        }
    }

    public virtual void DoTestDotProductCircular(TaskExecutor executor)
    {
        // a set of 2d points on a line
        int n = Random().NextInt(100) + 10;
        IList<float[]> vectors = new List<float[]>();
        double t = Random().NextDouble();
        for (int i = 0; i < n; i++)
        {
            vectors.Add(new float[] { (float)(Math.Cos(t)), (float)(Math.Sin(t)) });
            t += Random().NextDouble();
        }

        Lucene.Index.Sorter.DocMap map = reorderer.ComputeValueMap(FloatVectorValues.FromFloats(vectors, 2), VectorSimilarityFunction.DOT_PRODUCT, executor);
        AssertEquals(n, map.Size());
        double t0min = 2 * Math.PI, t0max = 0;
        double t1min = 2 * Math.PI, t1max = 0;
        // find the range of the lower half and the range of the upper half
        // they should be non-overlapping
        for (int i = 0; i < n; i++)
        {
            int oldIndex = map.NewToOld(i);
            AssertEquals(i, map.OldToNew(oldIndex));
            // check the "new" order
            float[] v = vectors[oldIndex];
            t = Angle2pi(Math.Atan2(v[1], v[0]));
            if (i < n / 2)
            {
                t0min = Math.Min(t0min, t);
                t0max = Math.Max(t0max, t);
            }
            else
            {
                t1min = Math.Min(t1min, t);
                t1max = Math.Max(t1max, t);
            }
        }

        AssertTrue("ranges overlap", (AngularDifference(t0min, t0max) < AngularDifference(t0min, t1min) && AngularDifference(t0min, t0max) < AngularDifference(t0min, t1max)) || (AngularDifference(t1min, t1max) < AngularDifference(t1min, t0min) && AngularDifference(t1min, t1max) < AngularDifference(t1min, t0max)));
    }

    public virtual void TestIndexReorderDense()
    {
        IList<float[]> vectors = ShuffleVectors(RandomLinearVectors());
        System.IO.FileSystemInfo tmpdir = CreateTempDir();
        using (Lucene.Store.Directory dir = NewFSDirectory(tmpdir))
        {
            // create an index with a single leaf
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig()))
            {
                int id = 0;
                foreach (float[] vector in vectors)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    doc.Add(new KnnFloatVectorField("f", vector, VectorSimilarityFunction.EUCLIDEAN));
                    doc.Add(new StoredField("id", id++));
                    writer.AddDocument(doc);
                }

                writer.ForceMerge(1);
            }

            // The docId of the documents might have changed due to merging. Compute a mapping from
            // the stored id to the current docId and repopulate the vector list.
            int[] storedIdToDocId = new int[vectors.Count];
            vectors.Clear();
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                LeafReader leafReader = GetOnlyLeafReader(reader);
                FloatVectorValues values = leafReader.GetFloatVectorValues("f");
                StoredFields storedFields = reader.StoredFields();
                KnnVectorValues.DocIndexIterator it = values.GetEnumerator();
                while (it.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
                {
                    int storedId = int.Parse(storedFields.Document(it.DocID())["id"]);
                    vectors.Add((float[])values.VectorValue(it.Index()).Clone());
                    storedIdToDocId[storedId] = it.DocID();
                }
            }

            // compute the expected ordering
            Lucene.Index.Sorter.DocMap expected = reorderer.ComputeValueMap(FloatVectorValues.FromFloats(vectors, 2), VectorSimilarityFunction.EUCLIDEAN, null);
            int threadCount = Random().NextInt(4) + 1;
            threadCount = 1;
            // reorder using the index reordering tool
            BpVectorReorderer.Main(tmpdir.ToString(), "f", "--min-partition-size", "1", "--max-iters", "10", "--thread-count", Convert.ToString(threadCount));
            // verify the ordering is the same
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                LeafReader leafReader = GetOnlyLeafReader(reader);
                FloatVectorValues values = leafReader.GetFloatVectorValues("f");
                int newId = 0;
                StoredFields storedFields = reader.StoredFields();
                KnnVectorValues.DocIndexIterator it = values.GetEnumerator();
                while (it.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
                {
                    int oldDocId = storedIdToDocId[int.Parse(storedFields.Document(it.DocID())["id"])];
                    AssertEquals(expected.OldToNew(oldDocId), newId);
                    float[] expectedVector = vectors[expected.NewToOld(it.DocID())];
                    float[] actualVector = values.VectorValue(it.Index());
                    AssertArrayEquals("values differ at index " + oldDocId + "->" + newId + " docid=" + it.DocID(), expectedVector, actualVector, 0);
                    newId++;
                }
            }
        }
    }

    public virtual void TestIndexReorderSparse()
    {
        IList<float[]> vectors = ShuffleVectors(RandomLinearVectors());
        // compute the expected ordering
        Lucene.Index.Sorter.DocMap expected = reorderer.ComputeValueMap(FloatVectorValues.FromFloats(vectors, 2), VectorSimilarityFunction.EUCLIDEAN, null);
        System.IO.FileSystemInfo tmpdir = CreateTempDir();
        int maxDoc = 0;
        using (Lucene.Store.Directory dir = NewFSDirectory(tmpdir))
        {
            // create an index with a single leaf
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig()))
            {
                foreach (float[] vector in vectors)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    if (Random().NextBoolean())
                    {
                        for (int i = 0; i < Random().NextInt(3); i++)
                        {
                            // insert some gaps -- docs with no vectors
                            writer.AddDocument(doc);
                            maxDoc++;
                        }
                    }

                    doc.Add(new KnnFloatVectorField("f", vector, VectorSimilarityFunction.EUCLIDEAN));
                    writer.AddDocument(doc);
                    maxDoc++;
                }
            }

            // reorder using the index reordering tool
            BpVectorReorderer.Main(tmpdir.ToString(), "f", "--min-partition-size", "1", "--max-iters", "10");
            // verify the ordering is the same
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                LeafReader leafReader = GetOnlyLeafReader(reader);
                AssertEquals(maxDoc, leafReader.MaxDoc());
                FloatVectorValues values = leafReader.GetFloatVectorValues("f");
                int lastDocID = 0;
                KnnVectorValues.DocIndexIterator it = values.GetEnumerator();
                while (it.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
                {
                    lastDocID = it.DocID();
                    float[] expectedVector = vectors[expected.NewToOld(lastDocID)];
                    float[] actualVector = values.VectorValue(it.Index());
                    AssertArrayEquals(expectedVector, actualVector, 0);
                }

                // docs with no vectors sort at the end
                AssertEquals(vectors.Count - 1, lastDocID);
            }
        }
    }

    internal static double AngularDifference(double a, double b)
    {
        return Angle2pi(b - a);
    }

    internal static double Angle2pi(double a)
    {
        while (a > 2 * Math.PI)
        {
            a -= 2 * Math.PI;
        }

        while (a < 0)
        {
            a += 2 * Math.PI;
        }

        return a;
    }
}