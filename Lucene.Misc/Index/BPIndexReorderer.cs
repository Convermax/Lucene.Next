using Lucene.Codecs;
using Lucene.Index;
using static Lucene.Index.Sorter;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Packed;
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
public sealed class BPIndexReorderer
{
    /// <summary>
    /// Exception that is thrown when not enough RAM is available.
    /// </summary>
    public class NotEnoughRAMException : Exception
    {
        private NotEnoughRAMException(string message) : base(message)
        {
        }
    }

    /// <summary>
    /// Block size for terms in the forward index
    /// </summary>
    private static readonly int TERM_IDS_BLOCK_SIZE = 17;
    /// <summary>
    /// Minimum problem size that will result in tasks being splitted.
    /// </summary>
    private static readonly int FORK_THRESHOLD = 8192;
    /// <summary>
    /// Minimum required document frequency for terms to be considered: 4,096.
    /// </summary>
    public static readonly int DEFAULT_MIN_DOC_FREQ = 4096;
    /// <summary>
    /// Minimum size of partitions. The algorithm will stop recursing when reaching partitions below
    /// this number of documents: 32.
    /// </summary>
    public static readonly int DEFAULT_MIN_PARTITION_SIZE = 32;
    /// <summary>
    /// Default maximum number of iterations per recursion level: 20. Higher numbers of iterations
    /// typically don't help significantly.
    /// </summary>
    public static readonly int DEFAULT_MAX_ITERS = 20;
    private int minDocFreq;
    private float maxDocFreq;
    private int minPartitionSize;
    private int maxIters;
    private double ramBudgetMB;
    private HashSet<string> fields;
    /// <summary>
    /// Constructor.
    /// </summary>
    public BPIndexReorderer()
    {
        SetMinDocFreq(DEFAULT_MIN_DOC_FREQ);
        SetMaxDocFreq(1F);
        SetMinPartitionSize(DEFAULT_MIN_PARTITION_SIZE);
        SetMaxIters(DEFAULT_MAX_ITERS);
        // 10% of the available heap size by default
        SetRAMBudgetMB(Runtime.GetRuntime().TotalMemory() / 1024D / 1024D / 10D);
        SetFields(null);
    }

    /// <summary>
    /// Set the minimum document frequency for terms to be considered, 4096 by default.
    /// </summary>
    public void SetMinDocFreq(int minDocFreq)
    {
        if (minDocFreq < 1)
        {
            throw new ArgumentException("minDocFreq must be at least 1, got " + minDocFreq);
        }

        this.minDocFreq = minDocFreq;
    }

    /// <summary>
    /// Set the maximum document frequency for terms to be considered, as a ratio of {@code maxDoc}.
    /// This is useful because very frequent terms (stop words) add significant overhead to the
    /// reordering logic while not being very relevant for ordering. This value must be in (0, 1].
    /// Default value is 1.
    /// </summary>
    public void SetMaxDocFreq(float maxDocFreq)
    {
        if (maxDocFreq > 0 == false || maxDocFreq <= 1 == false)
        {
            throw new ArgumentException("maxDocFreq must be in (0, 1], got " + maxDocFreq);
        }

        this.maxDocFreq = maxDocFreq;
    }

    /// <summary>
    /// Set the minimum partition size, when the algorithm stops recursing, 32 by default.
    /// </summary>
    public void SetMinPartitionSize(int minPartitionSize)
    {
        if (minPartitionSize < 1)
        {
            throw new ArgumentException("minPartitionSize must be at least 1, got " + minPartitionSize);
        }

        this.minPartitionSize = minPartitionSize;
    }

    /// <summary>
    /// Set the maximum number of iterations on each recursion level, 20 by default. Experiments
    /// suggests that values above 20 do not help much. However, values below 20 can be used to trade
    /// effectiveness for faster reordering.
    /// </summary>
    public void SetMaxIters(int maxIters)
    {
        if (maxIters < 1)
        {
            throw new ArgumentException("maxIters must be at least 1, got " + maxIters);
        }

        this.maxIters = maxIters;
    }

    /// <summary>
    /// Set the amount of RAM that graph partitioning is allowed to use. More RAM allows running
    /// faster. If not enough RAM is provided, a {@link NotEnoughRAMException} will be thrown. This is
    /// 10% of the total heap size by default.
    /// </summary>
    public void SetRAMBudgetMB(double ramBudgetMB)
    {
        this.ramBudgetMB = ramBudgetMB;
    }

    /// <summary>
    /// Sets the fields to use to perform partitioning. A {@code null} value indicates that all indexed
    /// fields should be used.
    /// </summary>
    public void SetFields(HashSet<string> fields)
    {
        this.fields = fields == null ? null : Set.CopyOf(fields);
    }

    private class PerThreadState
    {
        internal readonly ForwardIndex forwardIndex;
        internal readonly int[] leftDocFreqs;
        internal readonly int[] rightDocFreqs;
        internal PerThreadState(int numTerms, ForwardIndex forwardIndex)
        {
            this.forwardIndex = forwardIndex;
            this.leftDocFreqs = new int[numTerms];
            this.rightDocFreqs = new int[numTerms];
        }
    }

    private abstract class BaseRecursiveAction : Callable<DummyVoid>
    {
        protected readonly TaskExecutor executor;
        protected readonly int depth;
        internal BaseRecursiveAction(TaskExecutor executor, int depth)
        {
            this.executor = executor;
            this.depth = depth;
        }

        protected bool ShouldFork(int problemSize, int totalProblemSize)
        {
            if (executor == null)
            {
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

        public abstract DummyVoid Call();
        protected void InvokeAll(params BaseRecursiveAction[] actions)
        {
            if (!(executor != null))
                Debug.Fail("Only call invokeAll if shouldFork returned true");
            try
            {
                executor.InvokeAll(DummyArrays.AsList(actions));
            }
            catch (System.IO.IOException e)
            {
                throw new System.IO.IOException(e);
            }
        }
    }

    private class IndexReorderingTask : BaseRecursiveAction
    {
        private readonly IntsRef docIDs;
        private readonly float[] biases;
        private readonly CloseableThreadLocal<PerThreadState> threadLocal;
        private readonly Lucene.Util.BitSet parents;
        internal IndexReorderingTask(IntsRef docIDs, float[] biases, CloseableThreadLocal<PerThreadState> threadLocal, Lucene.Util.BitSet parents, TaskExecutor executor, int depth) : base(executor, depth)
        {
            this.docIDs = docIDs;
            this.biases = biases;
            this.threadLocal = threadLocal;
            this.parents = parents;
        }

        private static void ComputeDocFreqs(IntsRef docs, ForwardIndex forwardIndex, int[] docFreqs)
        {
            try
            {
                DummyArrays.Fill(docFreqs, 0);
                for (int i = docs.offset, end = docs.offset + docs.length; i < end; ++i)
                {
                    int doc = docs.ints[i];
                    forwardIndex.Seek(doc);
                    for (IntsRef terms = forwardIndex.NextTerms(); terms.length != 0; terms = forwardIndex.NextTerms())
                    {
                        for (int j = 0; j < terms.length; ++j)
                        {
                            int termID = terms.ints[terms.offset + j];
                            ++docFreqs[termID];
                        }
                    }
                }
            }
            catch (System.IO.IOException e)
            {
                throw new System.IO.IOException(e);
            }
        }

        public override DummyVoid Call()
        {
            if (depth > 0)
            {
                DummyArrays.Sort(docIDs.ints, docIDs.offset, docIDs.offset + docIDs.length);
            }
            else
            {
                if (!(Sorted(docIDs)))
                    Debug.Fail("Sorted(docIDs)");
            }

            if (!(AssertParentStructure()))
                Debug.Fail("AssertParentStructure()");
            int halfLength = docIDs.length / 2;
            if (halfLength < this.pclass.minPartitionSize)
            {
                return null;
            }

            IntsRef left = new IntsRef(docIDs.ints, docIDs.offset, halfLength);
            IntsRef right = new IntsRef(docIDs.ints, docIDs.offset + halfLength, docIDs.length - halfLength);
            PerThreadState state = threadLocal.Get();
            ForwardIndex forwardIndex = state.forwardIndex;
            int[] leftDocFreqs = state.leftDocFreqs;
            int[] rightDocFreqs = state.rightDocFreqs;
            ComputeDocFreqs(left, forwardIndex, leftDocFreqs);
            ComputeDocFreqs(right, forwardIndex, rightDocFreqs);
            for (int iter = 0; iter < this.pclass.maxIters; ++iter)
            {
                bool moved;
                try
                {
                    moved = Shuffle(forwardIndex, docIDs, right.offset, leftDocFreqs, rightDocFreqs, biases, parents, iter);
                }
                catch (System.IO.IOException e)
                {
                    throw new System.IO.IOException(e);
                }

                if (moved == false)
                {
                    break;
                }
            }

            if (parents != null)
            {
                // Make sure we split just after a parent doc
                int lastLeftDocID = docIDs.ints[right.offset - 1];
                int split = right.offset + parents.NextSetBit(lastLeftDocID) - lastLeftDocID;
                if (split == docIDs.offset + docIDs.length)
                {
                    // No good split on the right side, look on the left side then.
                    split = right.offset - (lastLeftDocID - parents.PrevSetBit(lastLeftDocID));
                    if (split == docIDs.offset)
                    {
                        // No good split on the left side either: this slice has a single parent document, no
                        // reordering is possible. Stop recursing.
                        return null;
                    }
                }

                if (!(parents[docIDs.ints[split - 1]]))
                    Debug.Fail("parents[docIDs.ints[split-1]]");
                left = new IntsRef(docIDs.ints, docIDs.offset, split - docIDs.offset);
                right = new IntsRef(docIDs.ints, split, docIDs.offset + docIDs.length - split);
            }

            // It is fine for all tasks to share the same docs / biases array since they all work on
            // different slices of the array at a given point in time.
            IndexReorderingTask leftTask = new IndexReorderingTask(left, biases, threadLocal, parents, executor, depth + 1);
            IndexReorderingTask rightTask = new IndexReorderingTask(right, biases, threadLocal, parents, executor, depth + 1);
            if (ShouldFork(docIDs.length, docIDs.ints.Length))
            {
                InvokeAll(leftTask, rightTask);
            }
            else
            {
                leftTask.Call();
                rightTask.Call();
            }

            return null;
        }

        // used for asserts
        private bool AssertParentStructure()
        {
            if (parents == null)
            {
                return true;
            }

            int i = docIDs.offset;
            int end = docIDs.offset + docIDs.length;
            while (i < end)
            {
                int firstChild = docIDs.ints[i];
                int parent = parents.NextSetBit(firstChild);
                int numChildren = parent - firstChild;
                if (!(i + numChildren < end))
                    Debug.Fail("i+numChildren<end");
                for (int j = 1; j <= numChildren; ++j)
                {
                    if (!(docIDs.ints[i + j] == firstChild + j))
                        Debug.Fail("Parent structure has not been preserved");
                }

                i += numChildren + 1;
            }

            if (!(i == end))
                Debug.Fail("Last doc ID must be a parent doc");
            return true;
        }

        /// <summary>
        /// Shuffle doc IDs across both partitions so that each partition has lower gaps between
        /// consecutive postings.
        /// </summary>
        private bool Shuffle(ForwardIndex forwardIndex, IntsRef docIDs, int midPoint, int[] leftDocFreqs, int[] rightDocFreqs, float[] biases, Lucene.Util.BitSet parents, int iter)
        {
            // Computing biases is typically a bottleneck, because each iteration needs to iterate over
            // all postings to recompute biases, and the total number of postings is usually one order of
            // magnitude or more larger than the number of docs. So we try to parallelize it.
            new ComputeBiasTask(docIDs.ints, biases, docIDs.offset, docIDs.offset + docIDs.length, leftDocFreqs, rightDocFreqs, threadLocal, executor, depth).Call();
            if (parents != null)
            {
                for (int i = docIDs.offset, end = docIDs.offset + docIDs.length; i < end;)
                {
                    int firstChild = docIDs.ints[i];
                    int numChildren = parents.NextSetBit(firstChild) - firstChild;
                    if (!(parents[docIDs.ints[i + numChildren]]))
                        Debug.Fail("parents[docIDs.ints[i+numChildren]]");
                    double cumulativeBias = 0;
                    for (int j = 0; j <= numChildren; ++j)
                    {
                        cumulativeBias += biases[i + j];
                    }

                    // Give all docs from the same block the same bias, which is the sum of biases of all
                    // documents in the block. This helps ensure that the follow-up sort() call preserves the
                    // block structure.
                    DummyArrays.Fill(biases, i, i + numChildren + 1, (float)(cumulativeBias));
                    i += numChildren + 1;
                }
            }

            float maxLeftBias = Float.NEGATIVE_INFINITY;
            for (int i = docIDs.offset; i < midPoint; ++i)
            {
                maxLeftBias = Math.Max(maxLeftBias, biases[i]);
            }

            float minRightBias = Float.POSITIVE_INFINITY;
            for (int i = midPoint, end = docIDs.offset + docIDs.length; i < end; ++i)
            {
                minRightBias = Math.Min(minRightBias, biases[i]);
            }

            float gain = maxLeftBias - minRightBias;
            // This uses the simulated annealing proposed by Mackenzie et al in "Tradeoff Options for
            // Bipartite Graph Partitioning" by comparing the gain of swapping the doc from the left side
            // that is most attracted to the right and the doc from the right side that is most attracted
            // to the left against `iter` rather than zero.
            if (gain <= iter)
            {
                return false;
            }

            Selector selector = new Selector();
            if (parents == null)
            {
                selector.Select(docIDs.offset, docIDs.offset + docIDs.length, midPoint);
            }
            else
            {
                // When we have parents, we need to do a full sort to make sure we're not breaking the
                // parent structure.
                new AnonymousIntroSorter(selector).Sort(docIDs.offset, docIDs.offset + docIDs.length);
            }

            return true;
        }

        internal class Selector : IntroSelector
        {
            internal int pivotDoc;
            internal float pivotBias;
            public override void SetPivot(int i)
            {
                pivotDoc = this.pclass.docIDs.ints[i];
                pivotBias = this.pclass.biases[i];
            }

            public override int ComparePivot(int j)
            {
                int cmp = Float.Compare(pivotBias, this.pclass.biases[j]);
                if (cmp == 0)
                {
                    // Tie break on the doc ID to preserve doc ID ordering as much as possible
                    cmp = pivotDoc - this.pclass.docIDs.ints[j];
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
                    int tmpDoc = this.pclass.docIDs.ints[i];
                    this.pclass.docIDs.ints[i] = this.pclass.docIDs.ints[j];
                    this.pclass.docIDs.ints[j] = tmpDoc;
                }
                else
                {
                    // If we're swapping docs across the left and right sides, we need to keep doc freqs
                    // up-to-date.
                    int left = Math.Min(i, j);
                    int right = Math.Max(i, j);
                    try
                    {
                        SwapDocsAndFreqs(this.pclass.docIDs.ints, left, right, forwardIndex, leftDocFreqs, rightDocFreqs);
                    }
                    catch (System.IO.IOException e)
                    {
                        throw new System.IO.IOException(e);
                    }
                }
            }

            private readonly IndexReorderingTask pclass;
        }

        private sealed class AnonymousIntroSorter : IntroSorter
        {
            protected override void SetPivot(int i)
            {
                selector.SetPivot(i);
            }

            protected override int ComparePivot(int j)
            {
                return selector.ComparePivot(j);
            }

            protected void Swap(int i, int j)
            {
                selector.Swap(i, j);
            }

            private readonly Selector selector;
            public AnonymousIntroSorter(Selector selector)
            {
                this.selector = selector;
            }
        }

        private static void SwapDocsAndFreqs(int[] docs, int left, int right, ForwardIndex forwardIndex, int[] leftDocFreqs, int[] rightDocFreqs)
        {
            if (!(left < right))
                Debug.Fail("left<right");
            int leftDoc = docs[left];
            int rightDoc = docs[right];
            // Now update the cache, this makes things much faster than invalidating it and having to
            // recompute doc freqs on the next iteration.
            forwardIndex.Seek(leftDoc);
            for (IntsRef terms = forwardIndex.NextTerms(); terms.length != 0; terms = forwardIndex.NextTerms())
            {
                for (int i = 0; i < terms.length; ++i)
                {
                    int termID = terms.ints[terms.offset + i];
                    --leftDocFreqs[termID];
                    ++rightDocFreqs[termID];
                }
            }

            forwardIndex.Seek(rightDoc);
            for (IntsRef terms = forwardIndex.NextTerms(); terms.length != 0; terms = forwardIndex.NextTerms())
            {
                for (int i = 0; i < terms.length; ++i)
                {
                    int termID = terms.ints[terms.offset + i];
                    ++leftDocFreqs[termID];
                    --rightDocFreqs[termID];
                }
            }

            docs[left] = rightDoc;
            docs[right] = leftDoc;
        }

        private readonly BPIndexReorderer pclass;
    }

    private class ComputeBiasTask : BaseRecursiveAction
    {
        private readonly int[] docs;
        private readonly float[] biases;
        private readonly int from;
        private readonly int to;
        private readonly int[] fromDocFreqs;
        private readonly int[] toDocFreqs;
        private readonly CloseableThreadLocal<PerThreadState> threadLocal;
        internal ComputeBiasTask(int[] docs, float[] biases, int from, int to, int[] fromDocFreqs, int[] toDocFreqs, CloseableThreadLocal<PerThreadState> threadLocal, TaskExecutor executor, int depth) : base(executor, depth)
        {
            this.docs = docs;
            this.biases = biases;
            this.from = from;
            this.to = to;
            this.fromDocFreqs = fromDocFreqs;
            this.toDocFreqs = toDocFreqs;
            this.threadLocal = threadLocal;
        }

        public override DummyVoid Call()
        {
            int problemSize = to - from;
            if (problemSize > 1 && ShouldFork(problemSize, docs.Length))
            {
                int mid = (from + to) >>> 1;
                InvokeAll(new ComputeBiasTask(docs, biases, from, mid, fromDocFreqs, toDocFreqs, threadLocal, executor, depth), new ComputeBiasTask(docs, biases, mid, to, fromDocFreqs, toDocFreqs, threadLocal, executor, depth));
            }
            else
            {
                ForwardIndex forwardIndex = threadLocal.Get().forwardIndex;
                try
                {
                    for (int i = from; i < to; ++i)
                    {
                        biases[i] = ComputeBias(docs[i], forwardIndex, fromDocFreqs, toDocFreqs);
                    }
                }
                catch (System.IO.IOException e)
                {
                    throw new System.IO.IOException(e);
                }
            }

            return null;
        }

        /// <summary>
        /// Compute a float that is negative when a document is attracted to the left and positive
        /// otherwise.
        /// </summary>
        private static float ComputeBias(int docID, ForwardIndex forwardIndex, int[] fromDocFreqs, int[] toDocFreqs)
        {
            forwardIndex.Seek(docID);
            double bias = 0;
            for (IntsRef terms = forwardIndex.NextTerms(); terms.length != 0; terms = forwardIndex.NextTerms())
            {
                for (int i = 0; i < terms.length; ++i)
                {
                    int termID = terms.ints[terms.offset + i];
                    int fromDocFreq = fromDocFreqs[termID];
                    int toDocFreq = toDocFreqs[termID];
                    if (!(fromDocFreq >= 0))
                        Debug.Fail("fromDocFreq>=0");
                    if (!(toDocFreq >= 0))
                        Debug.Fail("toDocFreq>=0");
                    bias += (toDocFreq == 0 ? 0 : FastLog2(toDocFreq)) - (fromDocFreq == 0 ? 0 : FastLog2(fromDocFreq));
                }
            }

            return (float)(bias);
        }
    }

    /// <summary>
    /// A forward index. Like term vectors, but only for a subset of terms, and it produces term IDs
    /// instead of whole terms.
    /// </summary>
    private sealed class ForwardIndex : ICloneable, IDisposable
    {
        private readonly RandomAccessInput startOffsets;
        private readonly IndexInput startOffsetsInput, terms;
        private readonly int maxTerm;
        private long endOffset = -1;
        private readonly int[] buffer = new int[TERM_IDS_BLOCK_SIZE];
        private readonly IntsRef bufferRef = new IntsRef(buffer, 0, 0);
        internal ForwardIndex(IndexInput startOffsetsInput, IndexInput terms, int maxTerm)
        {
            this.startOffsetsInput = startOffsetsInput;
            try
            {
                this.startOffsets = startOffsetsInput.RandomAccessSlice(0, startOffsetsInput.Length() - CodecUtil.FooterLength());
            }
            catch (System.IO.IOException e)
            {
                throw new System.IO.IOException(e);
            }

            this.terms = terms;
            this.maxTerm = maxTerm;
        }

        internal void Seek(int docID)
        {
            long startOffset = startOffsets.ReadLong((long)(docID) * sizeof(long));
            endOffset = startOffsets.ReadLong((docID + 1L) * sizeof(long));
            terms.Seek(startOffset);
        }

        internal IntsRef NextTerms()
        {
            if (terms.GetFilePointer() >= endOffset)
            {
                if (!(terms.GetFilePointer() == endOffset))
                    Debug.Fail("terms.GetFilePointer()==endOffset");
                bufferRef.length = 0;
            }
            else
            {
                bufferRef.length = ReadMonotonicInts(terms, buffer);
            }

            return bufferRef;
        }

        public ForwardIndex Clone()
        {
            return new ForwardIndex(startOffsetsInput.Clone(), terms.Clone(), maxTerm);
        }

        public void Dispose()
        {
            IOUtils.Dispose(startOffsetsInput, terms);
        }

        object System.ICloneable.Clone()
        {
            return Clone();
        }
    }

    private int WritePostings(CodecReader reader, HashSet<string> fields, Lucene.Store.Directory tempDir, Lucene.Store.DataOutput postingsOut, int parallelism)
    {
        int maxNumTerms = (int)(((ramBudgetMB * 1024 * 1024 - DocRAMRequirements(reader.MaxDoc())) / parallelism / TermRAMRequirementsPerThreadPerTerm()));
        int maxDocFreq = (int)(((double)(this.maxDocFreq) * reader.MaxDoc()));
        int numTerms = 0;
        foreach (string field in fields)
        {
            Terms terms = reader.Terms(field);
            if (terms == null)
            {
                continue;
            }

            if (terms.Count() != -1)
            {
                // Skip ID-like fields that have many terms where none is of interest
                long maxPossibleDocFreq = 1 + terms.GetSumDocFreq() - terms.Count();
                if (maxPossibleDocFreq < minDocFreq)
                {
                    continue;
                }
            }

            Lucene.Index.TermsEnum iterator = terms.GetEnumerator();
            PostingsEnum postings = null;
            for (BytesRef term = iterator.Next(); term != null; term = iterator.Next())
            {
                int docFreq = iterator.DocFreq();
                if (docFreq < minDocFreq || docFreq > maxDocFreq)
                {
                    continue;
                }

                if (numTerms >= ArrayUtil.MAX_ARRAY_LENGTH)
                {
                    throw new ArgumentException("Cannot perform recursive graph bisection on more than " + ArrayUtil.MAX_ARRAY_LENGTH + " terms, the maximum array length");
                }
                else if (numTerms >= maxNumTerms)
                {
                    throw new NotEnoughRAMException("Too many terms are matching given the RAM budget of " + ramBudgetMB + "MB. Consider raising the RAM budget, raising the minimum doc frequency, or decreasing concurrency");
                }

                int termID = numTerms++;
                postings = iterator.Postings(postings, PostingsEnum.NONE);
                for (int doc = postings.NextDoc(); doc != DocIdSetIterator.NO_MORE_DOCS; doc = postings.NextDoc())
                {
                    postingsOut.WriteLong(Integer.ToUnsignedLong(termID) << 32 | Integer.ToUnsignedLong(doc));
                }
            }
        }

        return numTerms;
    }

    private ForwardIndex BuildForwardIndex(Lucene.Store.Directory tempDir, string postingsFileName, int maxDoc, int maxTerm)
    {
        string termIDsFileName;
        string startOffsetsFileName;
        using (Lucene.Store.IndexOutput termIDs = tempDir.CreateTempOutput("term-ids", "", IOContext.DEFAULT))
        using (Lucene.Store.IndexOutput startOffsets = tempDir.CreateTempOutput("start-offsets", "", IOContext.DEFAULT))
        {
            termIDsFileName = termIDs.GetName();
            startOffsetsFileName = startOffsets.GetName();
            int[] buffer = new int[TERM_IDS_BLOCK_SIZE];
            new ForwardIndexSorter(tempDir).SortAndConsume(postingsFileName, maxDoc, new AnonymousLongConsumer());
        }

        IndexInput termIDsInput = tempDir.OpenInput(termIDsFileName, IOContext.DEFAULT);
        IndexInput startOffsets = tempDir.OpenInput(startOffsetsFileName, IOContext.DEFAULT);
        return new ForwardIndex(startOffsets, termIDsInput, maxTerm);
    }

    private sealed class AnonymousLongConsumer : LongConsumer
    {
        internal int prevDoc = -1;
        internal int bufferLen = 0;
        public void Accept(long value)
        {
            int doc = (int)(value);
            int termID = (int)((value >>> 32));
            if (doc != prevDoc)
            {
                if (bufferLen != 0)
                {
                    WriteMonotonicInts(buffer, bufferLen, termIDs);
                    bufferLen = 0;
                }

                if (!(doc > prevDoc))
                    Debug.Fail("doc>prevDoc");
                for (int d = prevDoc + 1; d <= doc; ++d)
                {
                    startOffsets.WriteLong(termIDs.GetFilePointer());
                }

                prevDoc = doc;
            }

            if (!(termID < maxTerm))
                Debug.Fail(termID + " " + maxTerm);
            if (bufferLen == buffer.length)
            {
                WriteMonotonicInts(buffer, bufferLen, termIDs);
                bufferLen = 0;
            }

            buffer[bufferLen++] = termID;
        }

        public void OnFinish()
        {
            if (bufferLen != 0)
            {
                WriteMonotonicInts(buffer, bufferLen, termIDs);
            }

            for (int d = prevDoc + 1; d <= maxDoc; ++d)
            {
                startOffsets.WriteLong(termIDs.GetFilePointer());
            }

            CodecUtil.WriteFooter(termIDs);
            CodecUtil.WriteFooter(startOffsets);
        }
    }

    /// <summary>
    /// Expert: Compute the {@link DocMap} that holds the new doc ID numbering. This is exposed to
    /// enable integration into {@link BPReorderingMergePolicy}, {@link #reorder(CodecReader,
    /// Directory, Executor)} should be preferred in general.
    /// </summary>
    public Lucene.Index.Sorter.DocMap ComputeDocMap(CodecReader reader, Lucene.Store.Directory tempDir, Executor executor)
    {
        if (DocRAMRequirements(reader.MaxDoc()) >= ramBudgetMB * 1024 * 1024)
        {
            throw new NotEnoughRAMException("At least " + Math.Ceil(DocRAMRequirements(reader.MaxDoc()) / 1024. / 1024.) + "MB of RAM are required to hold metadata about documents in RAM, but current RAM budget is " + ramBudgetMB + "MB");
        }

        HashSet<string> fields = this.fields;
        if (fields == null)
        {
            fields = new HashSet();
            foreach (FieldInfo fi in reader.GetFieldInfos())
            {
                if (fi.GetIndexOptions() != IndexOptions.NONE)
                {
                    fields.Add(fi.name);
                }
            }
        }

        TaskExecutor taskExecutor = executor == null ? null : new TaskExecutor(executor);
        int[] newToOld = ComputePermutation(reader, fields, tempDir, taskExecutor);
        int[] oldToNew = new int[newToOld.Length];
        for (int i = 0; i < newToOld.Length; ++i)
        {
            oldToNew[newToOld[i]] = i;
        }

        return new AnonymousDocMap(newToOld, oldToNew);
    }

    private sealed class AnonymousDocMap : Lucene.Index.Sorter.DocMap
    {
        public override int Size()
        {
            return newToOld.length;
        }

        public override int OldToNew(int docID)
        {
            return oldToNew[docID];
        }

        public override int NewToOld(int docID)
        {
            return newToOld[docID];
        }

        private readonly int[] newToOld;
        private readonly int[] oldToNew;
        public AnonymousDocMap(int[] newToOld, int[] oldToNew)
        {
            this.newToOld = newToOld;
            this.oldToNew = oldToNew;
        }
    }

    /// <summary>
    /// Reorder the given {@link CodecReader} into a reader that tries to minimize the log gap between
    /// consecutive documents in postings, which usually helps improve space efficiency and query
    /// evaluation efficiency. Note that the returned {@link CodecReader} is slow and should typically
    /// be used in a call to {@link IndexWriter#addIndexes(CodecReader...)}.
    /// 
    /// <p>The provided {@link Executor} can be used to perform reordering concurrently. A value of
    /// {@code null} indicates that reordering should be performed in the current thread.
    /// 
    /// <p><b>NOTE</b>: The provided {@link Executor} must not reject tasks.
    /// </summary>
    /// <exception cref = "NotEnoughRAMException">if not enough RAM is provided</exception>
    public CodecReader Reorder(CodecReader reader, Lucene.Store.Directory tempDir, Executor executor)
    {
        Lucene.Index.Sorter.DocMap docMap = ComputeDocMap(reader, tempDir, executor);
        return SortingCodecReader.Wrap(reader, docMap, null);
    }

    /// <summary>
    /// Compute a permutation of the doc ID space that reduces log gaps between consecutive postings.
    /// </summary>
    private int[] ComputePermutation(CodecReader reader, HashSet<string> fields, Lucene.Store.Directory dir, TaskExecutor executor)
    {
        TrackingDirectoryWrapper trackingDir = new TrackingDirectoryWrapper(dir);
        int parallelism;
        if (executor == null)
        {
            parallelism = 1;
        }
        else
        {
            // Assume as many threads as processors
            parallelism = Runtime.GetRuntime().AvailableProcessors();
        }

        int maxDoc = reader.MaxDoc();
        ForwardIndex forwardIndex = null;
        Lucene.Store.IndexOutput postingsOutput = null;
        bool success = false;
        try
        {
            postingsOutput = trackingDir.CreateTempOutput("postings", "", IOContext.DEFAULT);
            int numTerms = WritePostings(reader, fields, trackingDir, postingsOutput, parallelism);
            CodecUtil.WriteFooter(postingsOutput);
            postingsOutput.Dispose();
            ForwardIndex finalForwardIndex = forwardIndex = BuildForwardIndex(trackingDir, postingsOutput.GetName(), maxDoc, numTerms);
            trackingDir.DeleteFile(postingsOutput.GetName());
            postingsOutput = null;
            int[] sortedDocs = new int[maxDoc];
            for (int i = 0; i < maxDoc; ++i)
            {
                sortedDocs[i] = i;
            }

            Lucene.Util.BitSet parents = null;
            string parentField = reader.GetFieldInfos().GetParentField();
            if (parentField != null)
            {
                parents = BitSet.Of(DocValues.GetNumeric(reader, parentField), maxDoc);
            }

            using (CloseableThreadLocal<PerThreadState> threadLocal = new AnonymousCloseableThreadLocal(numTerms, finalForwardIndex))
            {
                IntsRef docs = new IntsRef(sortedDocs, 0, sortedDocs.Length);
                new IndexReorderingTask(docs, new float[maxDoc], threadLocal, parents, executor, 0).Call();
            }

            success = true;
            return sortedDocs;
        }
        finally
        {
            if (success)
            {
                IOUtils.Dispose(forwardIndex);
                IOUtils.DeleteFiles(trackingDir, trackingDir.GetCreatedFiles());
            }
            else
            {
                IOUtils.CloseWhileHandlingException(postingsOutput, forwardIndex);
                IOUtils.DeleteFilesIgnoringExceptions(trackingDir, trackingDir.GetCreatedFiles());
            }
        }
    }

    private sealed class AnonymousCloseableThreadLocal : CloseableThreadLocal
    {
        protected PerThreadState InitialValue()
        {
            return new PerThreadState(numTerms, finalForwardIndex.Clone());
        }

        private readonly int numTerms;
        private readonly ForwardIndex finalForwardIndex;
        public AnonymousCloseableThreadLocal(int numTerms, ForwardIndex finalForwardIndex)
        {
            this.numTerms = numTerms;
            this.finalForwardIndex = finalForwardIndex;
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
        // We need one int per doc for the doc map, plus one float to store the bias associated with
        // this doc.
        return 2L * sizeof(int) * maxDoc;
    }

    private static long TermRAMRequirementsPerThreadPerTerm()
    {
        // Each thread needs two ints per term, one for left document frequencies, and one for right
        // document frequencies
        return 2L * sizeof(int);
    }

    private static readonly float[] LOG2_TABLE = new float[256];
    static BPIndexReorderer()
    {
        LOG2_TABLE[0] = 1F;
        // float that has the biased exponent of 1f and zeros for sign and mantissa bits
        int one = Float.FloatToIntBits(1F);
        for (int i = 0; i < 256; ++i)
        {
            float f = Float.IntBitsToFloat(one | (i << (23 - 8)));
            LOG2_TABLE[i] = (float)((Math.Log(f) / Math.Log(2)));
        }
    }

    /// <summary>
    /// An approximate log() function in base 2 which trades accuracy for much better performance.
    /// </summary>
    internal static float FastLog2(int i)
    {
        if (!(i > 0))
            Debug.Fail("Cannot compute log of i=" + i);
        // floorLog2 would be the exponent in the float representation of i
        int floorLog2 = 31 - Integer.NumberOfLeadingZeros(i);
        // tableIndex would be the first 8 mantissa bits in the float representation of i, excluding
        // the implicit bit
        // the left shift clears the high bit, which is implicit in the float representation
        // the right shift moves the 8 higher mantissa bits to the lower 8 bits
        int tableIndex = i << (32 - floorLog2) >>> (32 - 8);
        // i = 1.tableIndex * 2 ^ floorLog2
        // log(i) = log2(1.tableIndex) + floorLog2
        return floorLog2 + LOG2_TABLE[tableIndex];
    }

    // Simplified bit packing that focuses on the common / efficient case when term IDs can be encoded
    // on 16 bits
    // The decoding logic should auto-vectorize.
    /// <summary>
    /// Simple bit packing that focuses on the common / efficient case when term IDs can be encoded on
    /// 16 bits.
    /// </summary>
    internal static void WriteMonotonicInts(int[] ints, int len, Lucene.Store.DataOutput @out)
    {
        if (!(len > 0))
            Debug.Fail("len>0");
        if (!(len <= TERM_IDS_BLOCK_SIZE))
            Debug.Fail("len<=TERM_IDS_BLOCK_SIZE");
        if (len >= 3 && ints[len - 1] - ints[0] <= 0xFFFF)
        {
            for (int i = 1; i < len; ++i)
            {
                ints[i] -= ints[0];
            }

            int numPacked = (len - 1) / 2;
            int encodedLen = 1 + len / 2;
            for (int i = 0; i < numPacked; ++i)
            {
                ints[1 + i] |= ints[encodedLen + i] << 16;
            }

            @out.WriteByte((byte)(((len << 1) | 1)));
            for (int i = 0; i < encodedLen; ++i)
            {
                @out.WriteInt(ints[i]);
            }
        }
        else
        {
            @out.WriteByte((byte)((len << 1)));
            for (int i = 0; i < len; ++i)
            {
                @out.WriteInt(ints[i]);
            }
        }
    }

    /// <summary>
    /// Decoding logic for {@link #writeMonotonicInts(int[], int, DataOutput)}. It should get
    /// auto-vectorized.
    /// </summary>
    internal static int ReadMonotonicInts(Lucene.Store.DataInput @in, int[] ints)
    {
        int token = @in.ReadByte() & 0xFF;
        int len = token >>> 1;
        bool packed = (token & 1) != 0;
        if (packed)
        {
            int encodedLen = 1 + len / 2;
            @in.ReadInts(ints, 0, encodedLen);
            int numPacked = (len - 1) / 2;
            for (int i = 0; i < numPacked; ++i)
            {
                ints[encodedLen + i] = ints[1 + i] >>> 16;
                ints[1 + i] &= 0xFFFF;
            }

            for (int i = 1; i < len; ++i)
            {
                ints[i] += ints[0];
            }
        }
        else
        {
            @in.ReadInts(ints, 0, len);
        }

        return len;
    }

    /// <summary>
    /// Use a LSB Radix Sorter to sort the (docID, termID) entries. We only need to compare docIds
    /// because LSB Radix Sorter is stable and termIDs already sorted.
    /// 
    /// <p>This sorter will require at least 16MB ({@link #BUFFER_BYTES} * {@link #HISTOGRAM_SIZE})
    /// RAM.
    /// </summary>
    internal class ForwardIndexSorter
    {
        private static readonly int HISTOGRAM_SIZE = 256;
        private static readonly int BUFFER_SIZE = 8192;
        private static readonly int BUFFER_BYTES = BUFFER_SIZE * sizeof(long);
        private readonly Lucene.Store.Directory directory;
        private readonly Bucket[] buckets = new Bucket[HISTOGRAM_SIZE];
        private class Bucket
        {
            private readonly ByteBuffersDataOutput fps = new ByteBuffersDataOutput();
            private readonly long[] buffer = new long[BUFFER_SIZE];
            private Lucene.Store.IndexOutput output;
            private int bufferUsed;
            private int blockNum;
            private long lastFp;
            private int finalBlockSize;
            private void AddEntry(long l)
            {
                buffer[bufferUsed++] = l;
                if (bufferUsed == BUFFER_SIZE)
                {
                    Flush(false);
                }
            }

            private void Flush(bool isFinal)
            {
                if (isFinal)
                {
                    finalBlockSize = bufferUsed;
                }

                long fp = output.GetFilePointer();
                fps.WriteVLong(Encode(fp - lastFp));
                lastFp = fp;
                for (int i = 0; i < bufferUsed; i++)
                {
                    output.WriteLong(buffer[i]);
                }

                lastFp = fp;
                blockNum++;
                bufferUsed = 0;
            }

            private void Reset(Lucene.Store.IndexOutput resetOutput)
            {
                output = resetOutput;
                finalBlockSize = 0;
                bufferUsed = 0;
                blockNum = 0;
                lastFp = 0;
                fps.Reset();
            }
        }

        private static long Encode(long fpDelta)
        {
            if (!((fpDelta & 0x07) == 0))
                Debug.Fail("fpDelta should be multiple of 8");
            if (fpDelta % BUFFER_BYTES == 0)
            {
                return ((fpDelta / BUFFER_BYTES) << 1) | 1;
            }
            else
            {
                return fpDelta;
            }
        }

        private static long Decode(long fpDelta)
        {
            if ((fpDelta & 1) == 1)
            {
                return (fpDelta >>> 1) * BUFFER_BYTES;
            }
            else
            {
                return fpDelta;
            }
        }

        internal ForwardIndexSorter(Lucene.Store.Directory directory)
        {
            this.directory = directory;
            for (int i = 0; i < HISTOGRAM_SIZE; i++)
            {
                buckets[i] = new Bucket();
            }
        }

        private void Consume(string fileName, LongConsumer consumer)
        {
            using (IndexInput @in = directory.OpenInput(fileName, IOContext.READONCE))
            {
                long end = @in.Length() - CodecUtil.FooterLength();
                while (@in.GetFilePointer() < end)
                {
                    consumer.Accept(@in.ReadLong());
                }
            }

            consumer.OnFinish();
        }

        private void Consume(string fileName, long indexFP, LongConsumer consumer)
        {
            using (IndexInput index = directory.OpenInput(fileName, IOContext.READONCE))
            using (IndexInput value = directory.OpenInput(fileName, IOContext.READONCE))
            {
                index.Seek(indexFP);
                for (int i = 0; i < buckets.Length; i++)
                {
                    int blockNum = index.ReadVInt();
                    int finalBlockSize = index.ReadVInt();
                    long fp = Decode(index.ReadVLong());
                    for (int block = 0; block < blockNum - 1; block++)
                    {
                        value.Seek(fp);
                        for (int j = 0; j < BUFFER_SIZE; j++)
                        {
                            consumer.Accept(value.ReadLong());
                        }

                        fp += Decode(index.ReadVLong());
                    }

                    value.Seek(fp);
                    for (int j = 0; j < finalBlockSize; j++)
                    {
                        consumer.Accept(value.ReadLong());
                    }
                }

                consumer.OnFinish();
            }
        }

        private LongConsumer Consumer(int shift)
        {
            return new AnonymousLongConsumer1(this, shift);
        }

        private sealed class AnonymousLongConsumer1 : LongConsumer
        {
            public void Accept(long value)
            {
                int b = (int)(((value >>> shift) & 0xFF));
                Bucket bucket = this.pclass.buckets[b];
                bucket.AddEntry(value);
            }

            public void OnFinish()
            {
                foreach (Bucket bucket in this.pclass.buckets)
                {
                    bucket.Flush(true);
                }
            }

            private readonly ForwardIndexSorter pclass;
            private readonly int shift;
            public AnonymousLongConsumer1(ForwardIndexSorter pclass, int shift)
            {
                this.pclass = pclass;
                this.shift = shift;
            }
        }

        internal virtual void SortAndConsume(string fileName, int maxDoc, LongConsumer consumer)
        {
            int bitsRequired = PackedInts.BitsRequired(maxDoc);
            string sourceFileName = fileName;
            long indexFP = -1;
            for (int shift = 0; shift < bitsRequired; shift += 8)
            {
                using (Lucene.Store.IndexOutput output = directory.CreateTempOutput(fileName, "sort", IOContext.DEFAULT))
                {
                    DummyArrays.Stream(buckets).ForEach(((b) => b.Reset(output)));
                    if (shift == 0)
                    {
                        Consume(sourceFileName, Consumer(shift));
                    }
                    else
                    {
                        Consume(sourceFileName, indexFP, Consumer(shift));
                        directory.DeleteFile(sourceFileName);
                    }

                    indexFP = output.GetFilePointer();
                    foreach (Bucket bucket in buckets)
                    {
                        output.WriteVInt(bucket.blockNum);
                        output.WriteVInt(bucket.finalBlockSize);
                        bucket.fps.CopyTo(output);
                    }

                    CodecUtil.WriteFooter(output);
                    sourceFileName = output.GetName();
                }
            }

            Consume(sourceFileName, indexFP, consumer);
        }
    }

    public interface LongConsumer
    {
        void Accept(long value);
        void OnFinish()
        {
        }
    }
}
