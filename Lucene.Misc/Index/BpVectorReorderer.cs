using static Lucene.Search.DocIdSetIterator;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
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
using System.Globalization;

namespace Lucene.Misc.Index;
public class BpVectorReorderer : AbstractBPReorderer
{
    /*
     * Note on using centroids (mean of vectors in a partition) to maximize scores of pairs of vectors within each partition:
     * The function used to compare the vectors must have higher values for vectors
     * that are more similar to each other, and must preserve inequalities over sums of vectors.
     *
     * <p>This property enables us to use the centroid of a collection of vectors to represent the
     * collection. For Euclidean and inner product score functions, the centroid is the point that
     * minimizes the sum of distances from all the points (thus maximizing the score).
     *
     * <p>sum((c0 - v)^2) = n * c0^2 - 2 * c0 * sum(v) + sum(v^2) taking derivative w.r.t. c0 and
     * setting to 0 we get sum(v) = n * c0; i.e. c0 (the centroid) is the place that minimizes the sum
     * of (l2) distances from the vectors (thus maximizing the euclidean score function).
     *
     * <p>to maximize dot-product over unit vectors, note that: sum(dot(c0, v)) = dot(c0, sum(v))
     * which is maximized, again, when c0 = sum(v) / n.  For max inner product score, vectors may not
     * be unit vectors. In this case there is no maximum, but since all collinear vectors of whatever
     * scale will generate the same partition for these angular scores, we are free to choose any
     * scale and ignore the normalization factor.
     */
    /// <summary>
    /// Minimum problem size that will result in tasks being split.
    /// </summary>
    private static readonly int FORK_THRESHOLD = 8192;
    /// <summary>
    /// Limits how many incremental updates we do before initiating a full recalculation. Some wasted
    /// work is done when this is exceeded, but more is saved when it is not. Setting this to zero
    /// prevents any incremental updates from being done, instead the centroids are fully recalculated
    /// for each iteration. We're not able to make it very big since too much numerical error
    /// accumulates, which seems to be around 50, thus resulting in suboptimal reordering. It's not
    /// clear how helpful this is though; measurements vary, so it is currently disabled (= 0).
    /// </summary>
    private static readonly int MAX_CENTROID_UPDATES = 0;
    private readonly string partitionField;
    /// <summary>
    /// Constructor.
    /// </summary>
    public BpVectorReorderer(string partitionField)
    {
        SetMinPartitionSize(DEFAULT_MIN_PARTITION_SIZE);
        SetMaxIters(DEFAULT_MAX_ITERS);
        // 10% of the available heap size by default
        SetRAMBudgetMB(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024D / 1024D / 10D);
        this.partitionField = partitionField;
    }

    private class PerThreadState
    {
        internal readonly FloatVectorValues vectors;
        internal readonly float[] leftCentroid;
        internal readonly float[] rightCentroid;
        internal readonly float[] scratch;
        internal PerThreadState(FloatVectorValues vectors)
        {
            try
            {
                this.vectors = vectors.Copy();
            }
            catch (System.IO.IOException e)
            {
                throw new System.IO.IOException(e.Message, e);
            }

            leftCentroid = new float[vectors.Dimension()];
            rightCentroid = new float[leftCentroid.Length];
            scratch = new float[leftCentroid.Length];
        }
    }

    private class DocMap : Lucene.Index.Sorter.DocMap
    {
        private readonly int[] newToOld;
        private readonly int[] oldToNew;
        public DocMap(int[] newToOld)
        {
            this.newToOld = newToOld;
            oldToNew = new int[newToOld.Length];
            for (int i = 0; i < newToOld.Length; ++i)
            {
                oldToNew[newToOld[i]] = i;
            }
        }

        public override int Size()
        {
            return newToOld.Length;
        }

        public override int OldToNew(int docID)
        {
            return oldToNew[docID];
        }

        public override int NewToOld(int docID)
        {
            return newToOld[docID];
        }
    }

    private abstract class BaseRecursiveAction : RecursiveAction
    {
        protected readonly TaskExecutor executor;
        protected readonly int depth;
        internal BaseRecursiveAction(TaskExecutor executor, int depth)
        {
            this.executor = executor;
            this.depth = depth;
        }

        protected internal abstract void Compute();
        protected void InvokeAll(BaseRecursiveAction first, BaseRecursiveAction second)
        {
            RecursiveAction.InvokeAll(first.Compute, second.Compute);
        }

        protected bool ShouldFork(int problemSize, int totalProblemSize)
        {
            if (executor == null)
            {
                return false;
            }

            if (GetSurplusQueuedTaskCount() > 3)
            {
                // Fork tasks if this worker doesn't have more queued work than other workers
                // See javadocs of #getSurplusQueuedTaskCount for more details
                return false;
            }

            if (problemSize == totalProblemSize)
            {
                // Sometimes fork regardless of the problem size to make sure that unit tests also exercise
                // forking
                return true;
            }

            return problemSize > FORK_THRESHOLD;
        }
    }

    private class ReorderTask : BaseRecursiveAction
    {
        private readonly VectorSimilarityFunction vectorScore;
        // the ids assigned to this task, a sub-range of all the ids
        private readonly IntsRef ids;
        // the biases for the ids - a number < 0 when the doc goes left and > 0 for right
        private readonly float[] biases;
        private readonly CloseableThreadLocal<PerThreadState> threadLocal;
        internal ReorderTask(BpVectorReorderer pclass, IntsRef ids, float[] biases, CloseableThreadLocal<PerThreadState> threadLocal, TaskExecutor executor, int depth, VectorSimilarityFunction vectorScore) : base(executor, depth)
        {
            this.pclass = pclass;
            this.ids = ids;
            this.biases = biases;
            this.threadLocal = threadLocal;
            this.vectorScore = vectorScore;
        }

        protected internal override void Compute()
        {
            if (depth > 0)
            {
                DummyArrays.Sort(ids.ints, ids.offset, ids.offset + ids.length);
            }
            else
            {
                if (Asserts.Enabled && !(Sorted(ids)))
                    throw new InvalidOperationException("Sorted(ids)");
            }

            int halfLength = ids.length >>> 1;
            if (halfLength < this.pclass.minPartitionSize)
            {
                return;
            }

            // split the ids in half
            IntsRef left = new IntsRef(ids.ints, ids.offset, halfLength);
            IntsRef right = new IntsRef(ids.ints, ids.offset + halfLength, ids.length - halfLength);
            PerThreadState state = threadLocal.Get();
            FloatVectorValues vectors = state.vectors;
            float[] leftCentroid = state.leftCentroid;
            float[] rightCentroid = state.rightCentroid;
            float[] scratch = state.scratch;
            try
            {
                ComputeCentroid(left, vectors, leftCentroid, vectorScore);
                ComputeCentroid(right, vectors, rightCentroid, vectorScore);
            }
            catch (System.IO.IOException e)
            {
                throw new System.IO.IOException(e.Message, e);
            }

            for (int iter = 0; iter < this.pclass.maxIters; ++iter)
            {
                int moved;
                try
                {
                    moved = Shuffle(vectors, ids, right.offset, leftCentroid, rightCentroid, scratch, biases);
                }
                catch (System.IO.IOException e)
                {
                    throw new System.IO.IOException(e.Message, e);
                }

                if (moved == 0)
                {
                    break;
                }

                if (moved > MAX_CENTROID_UPDATES)
                {
                    // if we swapped too many times we don't use the relative calculation because it
                    // introduces too much error
                    try
                    {
                        ComputeCentroid(left, vectors, leftCentroid, vectorScore);
                        ComputeCentroid(right, vectors, rightCentroid, vectorScore);
                    }
                    catch (System.IO.IOException e)
                    {
                        throw new System.IO.IOException(e.Message, e);
                    }
                }
            }

            // It is fine for all tasks to share the same docs / biases array since they all work on
            // different slices of the array at a given point in time.
            ReorderTask leftTask = new ReorderTask(this.pclass, left, biases, threadLocal, executor, depth + 1, vectorScore);
            ReorderTask rightTask = new ReorderTask(this.pclass, right, biases, threadLocal, executor, depth + 1, vectorScore);
            if (ShouldFork(ids.length, ids.ints.Length))
            {
                InvokeAll(leftTask, rightTask);
            }
            else
            {
                leftTask.Compute();
                rightTask.Compute();
            }
        }

        internal static void ComputeCentroid(IntsRef ids, FloatVectorValues vectors, float[] centroid, VectorSimilarityFunction vectorSimilarity)
        {
            DummyArrays.Fill(centroid, 0);
            for (int i = ids.offset; i < ids.offset + ids.length; i++)
            {
                VectorUtil.Add(centroid, vectors.VectorValue(ids.ints[i]));
            }

            switch (vectorSimilarity)
            {
                case VectorSimilarityFunction.EUCLIDEAN:
                case VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT:
                    VectorScalarMul(1 / (float)(ids.length), centroid);
                    break;
                case VectorSimilarityFunction.DOT_PRODUCT:
                case VectorSimilarityFunction.COSINE:
                    VectorScalarMul(1 / (float)(Math.Sqrt(VectorUtil.DotProduct(centroid, centroid))), centroid);
                    break;
            }
        }

        /// <summary>
        /// Shuffle IDs across both partitions so that each partition is closer to its centroid.
        /// </summary>
        private int Shuffle(FloatVectorValues vectors, IntsRef ids, int midPoint, float[] leftCentroid, float[] rightCentroid, float[] scratch, float[] biases)
        {
            /* Computing biases requires a distance calculation for each vector (document) which can be
             * costly, especially as the vector dimension increases, so we try to parallelize it.  We also
             * have the option of performing incremental updates based on the difference of the previous and
             * the new centroid, which can be less costly, but introduces incremental numeric error, and
             * needs tuning to be usable. It is disabled by default (see MAX_CENTROID_UPDATES).
             */
            new ComputeBiasTask(ids.ints, biases, ids.offset, ids.offset + ids.length, leftCentroid, rightCentroid, threadLocal, executor, depth, vectorScore).Compute();
            VectorSubtract(leftCentroid, rightCentroid, scratch);
            float scale = (float)(Math.Sqrt(VectorUtil.DotProduct(scratch, scratch)));
            float maxLeftBias = float.NegativeInfinity;
            for (int i = ids.offset; i < midPoint; ++i)
            {
                maxLeftBias = Math.Max(maxLeftBias, biases[i]);
            }

            float minRightBias = float.PositiveInfinity;
            for (int i = midPoint, end = ids.offset + ids.length; i < end; ++i)
            {
                minRightBias = Math.Min(minRightBias, biases[i]);
            }

            float gain = maxLeftBias - minRightBias;
            /* This compares the gain of swapping the doc from the left side that is most attracted to the
             * right and the doc from the right side that is most attracted to the left against the
             * average vector length (/500) rather than zero.  500 is an arbitrary heuristic value
             * determined empirically - basically we stop iterating once the centroids move less than
             * 1/500 the sum of their lengths.
             *
             * TODO We could try incorporating simulated annealing by including the iteration number in the
             * formula? eg { 1000 * gain <= scale * iter }.
             */
            // System.out.printf("at depth=%d, midPoint=%d, gain=%f\n", depth, midPoint, gain);
            if (500 * gain <= scale)
            {
                return 0;
            }

            Selector selector = new Selector(this, vectors, midPoint, leftCentroid, rightCentroid, scratch);
            selector.Select(ids.offset, ids.offset + ids.length, midPoint);
            // System.out.printf("swapped %d / %d\n", selector.count, ids.length);
            return selector.count;
        }

        internal class Selector : IntroSelector
        {
            internal int count = 0;
            internal int pivotDoc;
            internal float pivotBias;
            private readonly ReorderTask pclass;
            private readonly FloatVectorValues vectors;
            private readonly int midPoint;
            private readonly float[] leftCentroid;
            private readonly float[] rightCentroid;
            private readonly float[] scratch;
            public Selector(ReorderTask pclass, FloatVectorValues vectors, int midPoint, float[] leftCentroid, float[] rightCentroid, float[] scratch)
            {
                this.pclass = pclass;
                this.vectors = vectors;
                this.midPoint = midPoint;
                this.leftCentroid = leftCentroid;
                this.rightCentroid = rightCentroid;
                this.scratch = scratch;
            }

            public override void SetPivot(int i)
            {
                pivotDoc = this.pclass.ids.ints[i];
                pivotBias = this.pclass.biases[i];
            }

            public override int ComparePivot(int j)
            {
                int cmp = FloatUtils.Compare(pivotBias, this.pclass.biases[j]);
                if (cmp == 0)
                {
                    // Tie break on the ID to preserve ID ordering as much as possible
                    cmp = pivotDoc - this.pclass.ids.ints[j];
                }

                return cmp;
            }

            public override void Swap(int i, int j)
            {
                float tmpBias = this.pclass.biases[i];
                this.pclass.biases[i] = this.pclass.biases[j];
                this.pclass.biases[j] = tmpBias;
                if (i < midPoint == j < midPoint)
                {
                    int tmpDoc = this.pclass.ids.ints[i];
                    this.pclass.ids.ints[i] = this.pclass.ids.ints[j];
                    this.pclass.ids.ints[j] = tmpDoc;
                }
                else
                {
                    // If we're swapping across the left and right sides, we need to keep centroids
                    // up-to-date.
                    count++;
                    int from = Math.Min(i, j);
                    int to = Math.Max(i, j);
                    try
                    {
                        SwapIdsAndCentroids(this.pclass.ids, from, to, midPoint, vectors, leftCentroid, rightCentroid, scratch, count, this.pclass.vectorScore);
                    }
                    catch (System.IO.IOException e)
                    {
                        throw new System.IO.IOException(e.Message, e);
                    }
                }
            }
        }

        private static bool CentroidValid(float[] centroid, FloatVectorValues vectors, IntsRef ids, int count)
        {
            // recompute centroid to check the incremental calculation
            float[] check = new float[centroid.Length];
            ComputeCentroid(ids, vectors, check, VectorSimilarityFunction.EUCLIDEAN);
            for (int i = 0; i < check.Length; ++i)
            {
                float diff = Math.Abs(check[i] - centroid[i]);
                if (diff > 1E-4)
                {
                    return false;
                }
            }

            return true;
        }

        private static void SwapIdsAndCentroids(IntsRef ids, int from, int to, int midPoint, FloatVectorValues vectors, float[] leftCentroid, float[] rightCentroid, float[] scratch, int count, VectorSimilarityFunction vectorScore)
        {
            if (Asserts.Enabled && !(from < to))
                throw new InvalidOperationException("from<to");
            int[] idArr = ids.ints;
            int fromId = idArr[from];
            int toId = idArr[to];
            // Now update the centroids, this makes things much faster than invalidating it and having to
            // recompute on the next iteration.  Should be faster than full recalculation if the number of
            // swaps is reasonable.
            // We want the net effect to be moving "from" left->right and "to" right->left
            // (1) scratch = to - from
            if (count <= MAX_CENTROID_UPDATES && vectorScore == VectorSimilarityFunction.EUCLIDEAN)
            {
                int relativeMidpoint = midPoint - ids.offset;
                VectorSubtract(vectors.VectorValue(toId), vectors.VectorValue(fromId), scratch);
                // we must normalize to the proper scale by accounting for the number of points contributing
                // to each centroid
                // left += scratch / size(left)
                VectorScalarMul(1 / (float)(relativeMidpoint), scratch);
                VectorUtil.Add(leftCentroid, scratch);
                // right -= scratch / size(right)
                VectorScalarMul(-relativeMidpoint / (float)((ids.length - relativeMidpoint)), scratch);
                VectorUtil.Add(rightCentroid, scratch);
            }

            idArr[from] = toId;
            idArr[to] = fromId;
            if (count <= MAX_CENTROID_UPDATES)
            {
                if (Asserts.Enabled && !(CentroidValid(leftCentroid, vectors, new IntsRef(idArr, ids.offset, midPoint - ids.offset), count)))
                    throw new InvalidOperationException("CentroidValid(leftCentroid,vectors,newIntsRef(idArr,ids.offset,midPoint-ids.offset),count)");
                if (Asserts.Enabled && !(CentroidValid(rightCentroid, vectors, new IntsRef(ids.ints, midPoint, ids.length - midPoint + ids.offset), count)))
                    throw new InvalidOperationException("CentroidValid(rightCentroid,vectors,newIntsRef(ids.ints,midPoint,ids.length-midPoint+ids.offset),count)");
            }
        }

        private readonly BpVectorReorderer pclass;
    }

    /// <summary>
    /// Adds the second argument to the first
    /// </summary>
    /// <param name = "u">the destination</param>
    /// <param name = "v">the vector to add to the destination</param>
    internal static void VectorSubtract(float[] u, float[] v, float[] result)
    {
        for (int i = 0; i < u.Length; i++)
        {
            result[i] = u[i] - v[i];
        }
    }

    internal static void VectorScalarMul(float x, float[] v)
    {
        for (int i = 0; i < v.Length; i++)
        {
            v[i] *= x;
        }
    }

    private class ComputeBiasTask : BaseRecursiveAction
    {
        private readonly int[] ids;
        private readonly float[] biases;
        private readonly int start;
        private readonly int end;
        private readonly float[] leftCentroid;
        private readonly float[] rightCentroid;
        private readonly CloseableThreadLocal<PerThreadState> threadLocal;
        private readonly VectorSimilarityFunction vectorScore;
        internal ComputeBiasTask(int[] ids, float[] biases, int start, int end, float[] leftCentroid, float[] rightCentroid, CloseableThreadLocal<PerThreadState> threadLocal, TaskExecutor executor, int depth, VectorSimilarityFunction vectorScore) : base(executor, depth)
        {
            this.ids = ids;
            this.biases = biases;
            this.start = start;
            this.end = end;
            this.leftCentroid = leftCentroid;
            this.rightCentroid = rightCentroid;
            this.threadLocal = threadLocal;
            this.vectorScore = vectorScore;
        }

        protected internal override void Compute()
        {
            int problemSize = end - start;
            if (problemSize > 1 && ShouldFork(problemSize, ids.Length))
            {
                int mid = (start + end) >>> 1;
                InvokeAll(new ComputeBiasTask(ids, biases, start, mid, leftCentroid, rightCentroid, threadLocal, executor, depth, vectorScore), new ComputeBiasTask(ids, biases, mid, end, leftCentroid, rightCentroid, threadLocal, executor, depth, vectorScore));
            }
            else
            {
                FloatVectorValues vectors = threadLocal.Get().vectors;
                try
                {
                    for (int i = start; i < end; ++i)
                    {
                        biases[i] = ComputeBias(vectors.VectorValue(ids[i]), leftCentroid, rightCentroid);
                    }
                }
                catch (System.IO.IOException e)
                {
                    throw new System.IO.IOException(e.Message, e);
                }
            }
        }

        /// <summary>
        /// Compute a float that is negative when a vector is attracted to the left and positive
        /// otherwise.
        /// </summary>
        private float ComputeBias(float[] vector, float[] leftCentroid, float[] rightCentroid)
        {
            return vectorScore switch
            {
                VectorSimilarityFunction.EUCLIDEAN => VectorUtil.SquareDistance(vector, leftCentroid) - VectorUtil.SquareDistance(vector, rightCentroid),
                VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT or VectorSimilarityFunction.COSINE or VectorSimilarityFunction.DOT_PRODUCT => VectorUtil.DotProduct(vector, rightCentroid) - VectorUtil.DotProduct(vector, leftCentroid),
                _ => throw new InvalidOperationException("unsupported vector score: " + vectorScore)};
        }
    }

    public override Lucene.Index.Sorter.DocMap ComputeDocMap(CodecReader reader, Lucene.Store.Directory tempDir, Executor executor)
    {
        TaskExecutor taskExecutor;
        if (executor == null)
        {
            taskExecutor = null;
        }
        else
        {
            taskExecutor = new TaskExecutor(executor);
        }

        VectorSimilarityFunction? vectorScore = CheckField(reader, partitionField);
        if (vectorScore == null)
        {
            return null;
        }

        FloatVectorValues floats = reader.GetFloatVectorValues(partitionField);
        Lucene.Index.Sorter.DocMap valueMap = ComputeValueMap(floats, vectorScore.Value, taskExecutor);
        return ValueMapToDocMap(valueMap, floats, reader.MaxDoc());
    }

    /// <summary>
    /// Expert: Compute the {@link DocMap} that holds the new vector ordinal numbering.
    /// </summary>
    internal virtual Lucene.Index.Sorter.DocMap ComputeValueMap(FloatVectorValues vectors, VectorSimilarityFunction vectorScore, TaskExecutor executor)
    {
        if (DocRAMRequirements(vectors.Size()) >= ramBudgetMB * 1024 * 1024)
        {
            throw new NotEnoughRAMException("At least " + Math.Ceiling(DocRAMRequirements(vectors.Size()) / 1024.0 / 1024.0) + "MB of RAM are required to hold metadata about documents in RAM, but current RAM budget is " + ramBudgetMB + "MB");
        }

        return new DocMap(ComputePermutation(vectors, vectorScore, executor));
    }

    /// <summary>
    /// Compute a permutation of the ID space that maximizes vector score between consecutive postings.
    /// </summary>
    private int[] ComputePermutation(FloatVectorValues vectors, VectorSimilarityFunction vectorScore, TaskExecutor executor)
    {
        int size = vectors.Size();
        int[] sortedIds = new int[size];
        for (int i = 0; i < size; ++i)
        {
            sortedIds[i] = i;
        }

        using (CloseableThreadLocal<PerThreadState> threadLocal = new AnonymousCloseableThreadLocal(vectors))
        {
            IntsRef ids = new IntsRef(sortedIds, 0, sortedIds.Length);
            new ReorderTask(this, ids, new float[size], threadLocal, executor, 0, vectorScore).Compute();
        }

        return sortedIds;
    }

    private sealed class AnonymousCloseableThreadLocal : CloseableThreadLocal<PerThreadState>
    {
        protected override PerThreadState InitialValue()
        {
            return new PerThreadState(vectors);
        }

        private readonly FloatVectorValues vectors;
        public AnonymousCloseableThreadLocal(FloatVectorValues vectors)
        {
            this.vectors = vectors;
        }
    }

    /// <summary>
    /// Returns true if, and only if, the given {@link IntsRef} is sorted.
    /// </summary>
    private static bool Sorted(IntsRef intsRef)
    {
        for (int i = 1; i < intsRef.length; ++i)
        {
            if (intsRef.ints[intsRef.offset + i - 1] > intsRef.ints[intsRef.offset + i])
            {
                return false;
            }
        }

        return true;
    }

    private static long DocRAMRequirements(int maxDoc)
    {
        // We need one int per vector for the doc map, plus one float to store the bias associated with
        // this vector.
        return 2L * sizeof(int) * maxDoc;
    }

    /// <summary>
    /// </summary>
    /// <param name = "args">two args: a path containing an index to reorder. the name of the field the contents
    ///     of which to use for reordering</param>
    public static void Main(params string[] args)
    {
        if (args.Length < 2 || args.Length > 8)
        {
            Usage();
        }

        string directory = args[0];
        string field = args[1];
        BpVectorReorderer reorderer = new BpVectorReorderer(field);
        int threadCount = Runtime.GetRuntime().AvailableProcessors();
        try
        {
            for (int i = 2; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--max-iters":
                        reorderer.SetMaxIters(int.Parse(args[++i], CultureInfo.InvariantCulture));
                        break;
                    case "--min-partition-size":
                        reorderer.SetMinPartitionSize(int.Parse(args[++i], CultureInfo.InvariantCulture));
                        break;
                    case "--thread-count":
                        threadCount = int.Parse(args[++i], CultureInfo.InvariantCulture);
                        break;
                    default:
                        throw new ArgumentException("unknown argument: " + args[i]);
                }
            }
        }
        catch (Exception e) when (e is FormatException or OverflowException)
        {
            Usage();
        }
        catch (IndexOutOfRangeException e)
        {
            Usage();
        }

        Executor executor;
        if (threadCount != 1)
        {
            executor = new ForkJoinPool(threadCount, ((p) => new ForkJoinWorkerThread(p)), null, false);
        }
        else
        {
            executor = null;
        }

        using (Lucene.Store.Directory dir = FSDirectory.Open(new System.IO.DirectoryInfo(directory)))
        {
            reorderer.ReorderIndexDirectory(dir, executor);
        }
    }

    internal virtual void ReorderIndexDirectory(Lucene.Store.Directory directory, Executor executor)
    {
        using (IndexReader reader = DirectoryReader.Open(directory))
        {
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
            iwc.SetOpenMode(IndexWriterConfig.OpenMode.CREATE);
            using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, iwc))
            {
                foreach (LeafReaderContext ctx in reader.Leaves())
                {
                    CodecReader codecReader = (CodecReader)(ctx.Reader());
                    writer.AddIndexes(SortingCodecReader.Wrap(codecReader, ComputeDocMap(codecReader, null, executor), null));
                }
            }
        }
    }

    private static VectorSimilarityFunction? CheckField(CodecReader reader, string field)
    {
        FieldInfo finfo = reader.GetFieldInfos().FieldInfo(field);
        if (finfo == null)
        {
            return null; /*
      throw new IllegalStateException(
          "field not found: " + field + " in leaf " + reader.getContext().ord);
      */
        }

        if (finfo.HasVectorValues() == false)
        {
            return null; /*
      throw new IllegalStateException(
          "field not a vector field: " + field + " in leaf " + reader.getContext().ord);
      */
        }

        if (finfo.GetVectorEncoding() != VectorEncoding.FLOAT32)
        {
            return null; /*
      throw new IllegalStateException(
          "vector field not encoded as float32: " + field + " in leaf " + reader.getContext().ord);
      */
        }

        return finfo.GetVectorSimilarityFunction();
    }

    private static void Usage()
    {
        throw new ArgumentException("usage: reorder <directory> <field>\n  [--max-iters N]\n  [--min-partition-size P]\n  [--thread-count T]");
    }

    private static Lucene.Index.Sorter.DocMap ValueMapToDocMap(Lucene.Index.Sorter.DocMap valueMap, FloatVectorValues values, int maxDoc)
    {
        if (maxDoc == values.Size())
        {
            return valueMap;
        }

        // valueMap maps old/new ords
        // values maps old docs/old ords
        // we want old docs/new docs map
        // sort docs with no value at the end
        int[] newToOld = new int[maxDoc];
        int[] oldToNew = new int[newToOld.Length];
        int docid = 0;
        int ord = 0;
        int nextNullDoc = values.Size();
        DocIdSetIterator it = values.GetEnumerator();
        for (int nextDoc = it.NextDoc(); nextDoc != NO_MORE_DOCS; nextDoc = it.NextDoc())
        {
            while (docid < nextDoc)
            {
                oldToNew[docid] = nextNullDoc;
                newToOld[nextNullDoc] = docid;
                ++docid;
                ++nextNullDoc;
            }

            // check me
            if (Asserts.Enabled && !(docid == nextDoc))
                throw new InvalidOperationException("docid==nextDoc");
            int newOrd = valueMap.OldToNew(ord);
            oldToNew[docid] = newOrd;
            newToOld[newOrd] = docid;
            ++ord;
            ++docid;
        }

        while (docid < maxDoc)
        {
            oldToNew[docid] = nextNullDoc;
            newToOld[nextNullDoc] = docid;
            ++docid;
            ++nextNullDoc;
        }

        return new AnonymousDocMap(newToOld, oldToNew);
    }

    private sealed class AnonymousDocMap : Lucene.Index.Sorter.DocMap
    {
        public override int Size()
        {
            return newToOld.Length;
        }

        public override int OldToNew(int docID)
        {
            return oldToNew[docID];
        }

        public override int NewToOld(int docID)
        {
            return newToOld[docID];
        }

        private readonly // valueMap maps old/new ords
        // values maps old docs/old ords
        // we want old docs/new docs map
        // sort docs with no value at the end
        int[] newToOld;
        private readonly int[] oldToNew;
        public AnonymousDocMap(// valueMap maps old/new ords
        // values maps old docs/old ords
        // we want old docs/new docs map
        // sort docs with no value at the end
        int[] newToOld, int[] oldToNew)
        {
            this.newToOld = newToOld;
            this.oldToNew = oldToNew;
        }
    }
}
