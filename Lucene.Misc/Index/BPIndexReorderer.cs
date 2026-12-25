using Lucene.Codecs;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;
using Lucene.Util.Packed;

namespace Lucene.Misc.Index;

/// <summary>
/// <para>
/// Implementation of "recursive graph bisection", also called "bipartite graph partitioning" and
/// often abbreviated BP, an approach to doc ID assignment that aims at reducing the sum of the log
/// gap between consecutive postings. While originally targeted at reducing the size of postings,
/// this algorithm has been observed to also speed up queries significantly by clustering documents
/// that have similar sets of terms together.
/// </para>
/// <para>
/// This algorithm was initially described by Dhulipala et al. in "Compressing graphs and inverted
/// indexes with recursive graph bisection". This implementation takes advantage of some
/// optimizations suggested by Mackenzie et al. in "Tradeoff Options for Bipartite Graph
/// Partitioning".
/// </para>
/// <para>
/// Typical usage would look like this:
/// </para>
/// <code>
/// LeafReader reader; // reader to reorder
/// Directory targetDir; // Directory where to write the reordered index
///
/// Directory targetDir = FSDirectory.open(targetPath);
/// BPIndexReorderer reorderer = new BPIndexReorderer();
/// ForkJoinPool pool = new ForkJoinPool(Runtime.getRuntime().availableProcessors(),
///     p -&gt; new ForkJoinWorkerThread(p) {}, null, false);
/// reorderer.setForkJoinPool(pool);
/// reorderer.setFields(Collections.singleton("body"));
/// CodecReader reorderedReaderView = reorderer.reorder(SlowCodecReaderWrapper.wrap(reader), targetDir);
/// try (IndexWriter w = new IndexWriter(targetDir, new IndexWriterConfig().setOpenMode(OpenMode.CREATE))) {
///   w.addIndexes(reorderedReaderView);
/// }
/// DirectoryReader reorderedReader = DirectoryReader.open(targetDir);
/// </code>
/// <para>
/// Note: This is a slow operation that consumes O(maxDoc + numTerms * numThreads) memory.
/// </para>
/// </summary>
public sealed class BPIndexReorderer : AbstractBPReorderer
{
    /// <summary>
    /// Block size for terms in the forward index
    /// </summary>
    private static readonly int TERM_IDS_BLOCK_SIZE = 17;
    /// <summary>
    /// Minimum problem size that will result in tasks being split.
    /// </summary>
    private static readonly int FORK_THRESHOLD = 8192;
    /// <summary>
    /// Minimum required document frequency for terms to be considered: 4,096.
    /// </summary>
    public static readonly int DEFAULT_MIN_DOC_FREQ = 4096;
    private int minDocFreq;
    private float maxDocFreq;
    private ISet<string> fields;
    /// <summary>
    /// Constructor.
    /// </summary>
    public BPIndexReorderer()
    {
        SetMinDocFreq(DEFAULT_MIN_DOC_FREQ);
        SetMaxDocFreq(1F);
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
    /// Set the maximum document frequency for terms to be considered, as a ratio of <c>maxDoc</c>.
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
    /// Sets the fields to use to perform partitioning. A <c>null</c> value indicates that all indexed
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

    private abstract class BaseRecursiveAction/* : Callable<JavaVoid>*/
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

        public abstract JavaVoid Call();
        protected void InvokeAll(params BaseRecursiveAction[] actions)
        {
            if (Asserts.Enabled && !(executor != null))
                throw new InvalidOperationException("Only call invokeAll if shouldFork returned true");
            try
            {
                executor.InvokeAll(Arrays.AsList(actions.Select(a => (Callable<JavaVoid>)(() => { a.Call(); return default; })).ToArray()));
            }
            catch (IOException e)
            {
                throw new IOException(nameof(IOException), e);
            }
        }
    }

    private class IndexReorderingTask : BaseRecursiveAction
    {
        private readonly IntsRef docIDs;
        private readonly float[] biases;
        private readonly CloseableThreadLocal<PerThreadState> threadLocal;
        private readonly BitSet parents;
        internal IndexReorderingTask(BPIndexReorderer pclass, IntsRef docIDs, float[] biases, CloseableThreadLocal<PerThreadState> threadLocal, BitSet parents, TaskExecutor executor, int depth) : base(executor, depth)
        {
            this.pclass = pclass;
            this.docIDs = docIDs;
            this.biases = biases;
            this.threadLocal = threadLocal;
            this.parents = parents;
        }

        private static void ComputeDocFreqs(IntsRef docs, ForwardIndex forwardIndex, int[] docFreqs)
        {
            try
            {
                Arrays.Fill(docFreqs, 0);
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
            catch (IOException e)
            {
                throw new IOException(nameof(IOException), e);
            }
        }

        public override JavaVoid Call()
        {
            if (depth > 0)
            {
                Arrays.Sort(docIDs.ints, docIDs.offset, docIDs.offset + docIDs.length);
            }
            else
            {
                if (Asserts.Enabled && !Sorted(docIDs))
                    throw new InvalidOperationException("Sorted(docIDs)");
            }

            if (Asserts.Enabled && !AssertParentStructure())
                throw new InvalidOperationException("AssertParentStructure()");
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
                catch (IOException e)
                {
                    throw new IOException(nameof(IOException), e);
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

                if (Asserts.Enabled && !parents[docIDs.ints[split - 1]])
                    throw new InvalidOperationException("parents[docIDs.ints[split-1]]");
                left = new IntsRef(docIDs.ints, docIDs.offset, split - docIDs.offset);
                right = new IntsRef(docIDs.ints, split, docIDs.offset + docIDs.length - split);
            }

            // It is fine for all tasks to share the same docs / biases array since they all work on
            // different slices of the array at a given point in time.
            IndexReorderingTask leftTask = new IndexReorderingTask(pclass, left, biases, threadLocal, parents, executor, depth + 1);
            IndexReorderingTask rightTask = new IndexReorderingTask(pclass, right, biases, threadLocal, parents, executor, depth + 1);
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
                if (Asserts.Enabled && !(i + numChildren < end))
                    throw new InvalidOperationException("i+numChildren<end");
                for (int j = 1; j <= numChildren; ++j)
                {
                    if (Asserts.Enabled && !(docIDs.ints[i + j] == firstChild + j))
                        throw new InvalidOperationException("Parent structure has not been preserved");
                }

                i += numChildren + 1;
            }

            if (Asserts.Enabled && !(i == end))
                throw new InvalidOperationException("Last doc ID must be a parent doc");
            return true;
        }

        /// <summary>
        /// Shuffle doc IDs across both partitions so that each partition has lower gaps between
        /// consecutive postings.
        /// </summary>
        private bool Shuffle(ForwardIndex forwardIndex, IntsRef docIDs, int midPoint, int[] leftDocFreqs, int[] rightDocFreqs, float[] biases, BitSet parents, int iter)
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
                    if (Asserts.Enabled && !parents[docIDs.ints[i + numChildren]])
                        throw new InvalidOperationException("parents[docIDs.ints[i+numChildren]]");
                    double cumulativeBias = 0;
                    for (int j = 0; j <= numChildren; ++j)
                    {
                        cumulativeBias += biases[i + j];
                    }

                    // Give all docs from the same block the same bias, which is the sum of biases of all
                    // documents in the block. This helps ensure that the follow-up sort() call preserves the
                    // block structure.
                    Arrays.Fill(biases, i, i + numChildren + 1, (float)cumulativeBias);
                    i += numChildren + 1;
                }
            }

            float maxLeftBias = float.NegativeInfinity;
            for (int i = docIDs.offset; i < midPoint; ++i)
            {
                maxLeftBias = Math.Max(maxLeftBias, biases[i]);
            }

            float minRightBias = float.PositiveInfinity;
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

            Selector selector = new Selector(this, midPoint, forwardIndex, leftDocFreqs, rightDocFreqs);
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
            private int midPoint;
            private ForwardIndex forwardIndex;
            private int[] leftDocFreqs;
            private int[] rightDocFreqs;

            private readonly IndexReorderingTask pclass;

            public Selector(IndexReorderingTask pclass, int midPoint, ForwardIndex forwardIndex, int[] leftDocFreqs, int[] rightDocFreqs)
            {
                this.pclass = pclass;
                this.midPoint = midPoint;
                this.forwardIndex = forwardIndex;
                this.leftDocFreqs = leftDocFreqs;
                this.rightDocFreqs = rightDocFreqs;
            }

            public override void SetPivot(int i)
            {
                pivotDoc = this.pclass.docIDs.ints[i];
                pivotBias = this.pclass.biases[i];
            }

            public override int ComparePivot(int j)
            {
                int cmp = FloatUtils.Compare(pivotBias, this.pclass.biases[j]);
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
                    catch (IOException e)
                    {
                        throw new IOException(nameof(IOException), e);
                    }
                }
            }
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

            protected override void Swap(int i, int j)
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
            if (Asserts.Enabled && !(left < right))
                throw new InvalidOperationException("left<right");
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

        public override JavaVoid Call()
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
                catch (IOException e)
                {
                    throw new IOException(nameof(IOException), e);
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
                    if (Asserts.Enabled && !(fromDocFreq >= 0))
                        throw new InvalidOperationException("fromDocFreq>=0");
                    if (Asserts.Enabled && !(toDocFreq >= 0))
                        throw new InvalidOperationException("toDocFreq>=0");
                    bias += (toDocFreq == 0 ? 0 : FastLog2(toDocFreq)) - (fromDocFreq == 0 ? 0 : FastLog2(fromDocFreq));
                }
            }

            return (float)bias;
        }
    }

    /// <summary>
    /// A forward index. Like term vectors, but only for a subset of terms, and it produces term IDs
    /// instead of whole terms.
    /// </summary>
    private sealed class ForwardIndex : ICloneable, IDisposable
    {
        private readonly IRandomAccessInput startOffsets;
        private readonly IndexInput startOffsetsInput, terms;
        private readonly int maxTerm;
        private long endOffset = -1;
        private readonly int[] buffer = new int[TERM_IDS_BLOCK_SIZE];
        private readonly IntsRef bufferRef;
        internal ForwardIndex(IndexInput startOffsetsInput, IndexInput terms, int maxTerm)
        {
            bufferRef = new IntsRef(buffer, 0, 0);
            this.startOffsetsInput = startOffsetsInput;
            try
            {
                this.startOffsets = startOffsetsInput.RandomAccessSlice(0, startOffsetsInput.Length() - CodecUtil.FooterLength());
            }
            catch (IOException e)
            {
                throw new IOException(nameof(IOException), e);
            }

            this.terms = terms;
            this.maxTerm = maxTerm;
        }

        internal void Seek(int docID)
        {
            long startOffset = startOffsets.ReadLong((long)docID * sizeof(long));
            endOffset = startOffsets.ReadLong((docID + 1L) * sizeof(long));
            terms.Seek(startOffset);
        }

        internal IntsRef NextTerms()
        {
            if (terms.GetFilePointer() >= endOffset)
            {
                if (Asserts.Enabled && !(terms.GetFilePointer() == endOffset))
                    throw new InvalidOperationException("terms.GetFilePointer()==endOffset");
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

        object ICloneable.Clone()
        {
            return Clone();
        }
    }

    private int WritePostings(CodecReader reader, ISet<string> fields, Directory tempDir, DataOutput postingsOut, int parallelism)
    {
        int maxNumTerms = (int)((ramBudgetMB * 1024 * 1024 - DocRAMRequirements(reader.MaxDoc())) / parallelism / TermRAMRequirementsPerThreadPerTerm());
        int maxDocFreq = (int)((double)this.maxDocFreq * reader.MaxDoc());
        int numTerms = 0;
        foreach (string field in fields)
        {
            Terms terms = reader.Terms(field);
            if (terms == null)
            {
                continue;
            }

            if (terms.Size() != -1)
            {
                // Skip ID-like fields that have many terms where none is of interest
                long maxPossibleDocFreq = 1 + terms.GetSumDocFreq() - terms.Size();
                if (maxPossibleDocFreq < minDocFreq)
                {
                    continue;
                }
            }

            TermsEnum iterator = terms.GetEnumerator();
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
                    postingsOut.WriteLong(((long)(ulong)(uint)termID) << 32 | (long)(ulong)(uint)doc);
                }
            }
        }

        return numTerms;
    }

    private ForwardIndex BuildForwardIndex(Directory tempDir, string postingsFileName, int maxDoc, int maxTerm)
    {
        string termIDsFileName;
        string startOffsetsFileName;
        using (IndexOutput termIDs = tempDir.CreateTempOutput("term-ids", "", IOContext.DEFAULT))
        using (IndexOutput innerstartOffsets = tempDir.CreateTempOutput("start-offsets", "", IOContext.DEFAULT))
        {
            termIDsFileName = termIDs.GetName();
            startOffsetsFileName = innerstartOffsets.GetName();
            int[] buffer = new int[TERM_IDS_BLOCK_SIZE];
            new ForwardIndexSorter(tempDir).SortAndConsume(postingsFileName, maxDoc, new AnonymousLongConsumer(buffer, termIDs, innerstartOffsets, maxTerm, maxDoc));
        }

        IndexInput termIDsInput = tempDir.OpenInput(termIDsFileName, IOContext.DEFAULT);
        IndexInput startOffsets = tempDir.OpenInput(startOffsetsFileName, IOContext.DEFAULT);
        return new ForwardIndex(startOffsets, termIDsInput, maxTerm);
    }

    private sealed class AnonymousLongConsumer : ILongConsumer
    {
        internal int prevDoc = -1;
        internal int bufferLen = 0;
        private int[] buffer;
        private IndexOutput termIDs;
        private IndexOutput startOffsets;
        private int maxTerm;
        private readonly int maxDoc;

        public AnonymousLongConsumer(int[] buffer, IndexOutput termIDs, IndexOutput startOffsets, int maxTerm, int maxDoc)
        {
            this.buffer = buffer;
            this.termIDs = termIDs;
            this.startOffsets = startOffsets;
            this.maxTerm = maxTerm;
            this.maxDoc = maxDoc;
        }

        public void Accept(long value)
        {
            int doc = (int)value;
            int termID = (int)(value >>> 32);
            if (doc != prevDoc)
            {
                if (bufferLen != 0)
                {
                    WriteMonotonicInts(buffer, bufferLen, termIDs);
                    bufferLen = 0;
                }

                if (Asserts.Enabled && !(doc > prevDoc))
                    throw new InvalidOperationException("doc>prevDoc");
                for (int d = prevDoc + 1; d <= doc; ++d)
                {
                    startOffsets.WriteLong(termIDs.GetFilePointer());
                }

                prevDoc = doc;
            }

            if (Asserts.Enabled && !(termID < maxTerm))
                throw new InvalidOperationException(termID + " " + maxTerm);
            if (bufferLen == buffer.Length)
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
    /// Expert: Compute the <c>DocMap</c> that holds the new doc ID numbering. This is exposed to
    /// enable integration into <see cref="BPReorderingMergePolicy"/>, <see cref="Reorder(CodecReader, Directory, Executor)"/> should be preferred in general.
    /// </summary>
    public override Lucene.Index.Sorter.DocMap ComputeDocMap(CodecReader reader, Directory tempDir, Executor executor)
    {
        if (DocRAMRequirements(reader.MaxDoc()) >= ramBudgetMB * 1024 * 1024)
        {
            throw new NotEnoughRAMException("At least " + Math.Ceiling(DocRAMRequirements(reader.MaxDoc()) / 1024.0 / 1024.0) + "MB of RAM are required to hold metadata about documents in RAM, but current RAM budget is " + ramBudgetMB + "MB");
        }

        ISet<string> fields = this.fields;
        if (fields == null)
        {
            fields = new HashSet<string>();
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

        private readonly int[] newToOld;
        private readonly int[] oldToNew;
        public AnonymousDocMap(int[] newToOld, int[] oldToNew)
        {
            this.newToOld = newToOld;
            this.oldToNew = oldToNew;
        }
    }

    /// <summary>
    /// <para>
    /// Reorder the given <see cref="CodecReader"/> into a reader that tries to minimize the log gap between
    /// consecutive documents in postings, which usually helps improve space efficiency and query
    /// evaluation efficiency. Note that the returned <see cref="CodecReader"/> is slow and should typically
    /// be used in a call to <c>IndexWriter.AddIndexes(CodecReader[])</c>.
    /// </para>
    /// <para>
    /// The provided <see cref="Executor"/> can be used to perform reordering concurrently. A value of
    /// <c>null</c> indicates that reordering should be performed in the current thread.
    /// </para>
    /// <para>
    /// <b>NOTE</b>: The provided <see cref="Executor"/> must not reject tasks.
    /// </para>
    /// </summary>
    /// <exception cref="Lucene.Misc.Index.AbstractBPReorderer.NotEnoughRAMException">if not enough RAM is provided</exception>
    public CodecReader Reorder(CodecReader reader, Directory tempDir, Executor executor)
    {
        Lucene.Index.Sorter.DocMap docMap = ComputeDocMap(reader, tempDir, executor);
        return SortingCodecReader.Wrap(reader, docMap, null);
    }

    /// <summary>
    /// Compute a permutation of the doc ID space that reduces log gaps between consecutive postings.
    /// </summary>
    private int[] ComputePermutation(CodecReader reader, ISet<string> fields, Directory dir, TaskExecutor executor)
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
        try
        {
            int numTerms;
            string postingsName;
            using (IndexOutput postingsOutput = trackingDir.CreateTempOutput("postings", "", IOContext.DEFAULT))
            {
                numTerms = WritePostings(reader, fields, trackingDir, postingsOutput, parallelism);
                CodecUtil.WriteFooter(postingsOutput);
                postingsName = postingsOutput.GetName();
            }

            using (ForwardIndex forwardIndex = BuildForwardIndex(trackingDir, postingsName, maxDoc, numTerms))
            {
                trackingDir.DeleteFile(postingsName);
                int[] sortedDocs = new int[maxDoc];
                for (int i = 0; i < maxDoc; ++i)
                {
                    sortedDocs[i] = i;
                }

                BitSet parents = null;
                string parentField = reader.GetFieldInfos().GetParentField();
                if (parentField != null)
                {
                    parents = BitSet.Of(DocValues.GetNumeric(reader, parentField), maxDoc);
                }

                using (CloseableThreadLocal<PerThreadState> threadLocal = new AnonymousCloseableThreadLocal(numTerms, forwardIndex))
                {
                    IntsRef docs = new IntsRef(sortedDocs, 0, sortedDocs.Length);
                    new IndexReorderingTask(this, docs, new float[maxDoc], threadLocal, parents, executor, 0).Call();
                }

                IOUtils.DeleteFiles(trackingDir, trackingDir.GetCreatedFiles());
                return sortedDocs;
            }
        }
        catch (Exception t)
        {
            IOUtils.DeleteFilesSuppressingExceptions(t, trackingDir, trackingDir.GetCreatedFiles());
            throw;
        }
    }

    private sealed class AnonymousCloseableThreadLocal : CloseableThreadLocal<PerThreadState>
    {
        protected override PerThreadState? InitialValue()
        {
            return new PerThreadState(numTerms, forwardIndex.Clone());
        }

        private readonly int numTerms;
        private readonly ForwardIndex forwardIndex;
        public AnonymousCloseableThreadLocal(int numTerms, ForwardIndex forwardIndex)
        {
            this.numTerms = numTerms;
            this.forwardIndex = forwardIndex;
        }
    }

    /// <summary>
    /// Returns true if, and only if, the given <see cref="IntsRef"/> is sorted.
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
    /// <summary>
    /// Constructor.
    /// </summary>
    static BPIndexReorderer()
    {
        LOG2_TABLE[0] = 1F;
        // float that has the biased exponent of 1f and zeros for sign and mantissa bits
        int one = FloatUtils.FloatToIntBits(1F);
        for (int i = 0; i < 256; ++i)
        {
            float f = FloatUtils.IntBitsToFloat(one | (i << (23 - 8)));
            LOG2_TABLE[i] = (float)(Math.Log(f) / Math.Log(2));
        }
    }

    /// <summary>
    /// An approximate log() function in base 2 which trades accuracy for much better performance.
    /// </summary>
    internal static float FastLog2(int i)
    {
        if (Asserts.Enabled && !(i > 0))
            throw new InvalidOperationException("Cannot compute log of i=" + i);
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
    internal static void WriteMonotonicInts(int[] ints, int len, DataOutput @out)
    {
        if (Asserts.Enabled && !(len > 0))
            throw new InvalidOperationException("len>0");
        if (Asserts.Enabled && !(len <= TERM_IDS_BLOCK_SIZE))
            throw new InvalidOperationException("len<=TERM_IDS_BLOCK_SIZE");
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

            @out.WriteByte((byte)((len << 1) | 1));
            for (int i = 0; i < encodedLen; ++i)
            {
                @out.WriteInt(ints[i]);
            }
        }
        else
        {
            @out.WriteByte((byte)(len << 1));
            for (int i = 0; i < len; ++i)
            {
                @out.WriteInt(ints[i]);
            }
        }
    }

    /// <summary>
    /// Decoding logic for <see cref="WriteMonotonicInts(int[], int, DataOutput)"/>. It should get
    /// auto-vectorized.
    /// </summary>
    internal static int ReadMonotonicInts(DataInput @in, int[] ints)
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
    /// <para>
    /// Use a LSB Radix Sorter to sort the (docID, termID) entries. We only need to compare docIds
    /// because LSB Radix Sorter is stable and termIDs already sorted.
    /// </para>
    /// <para>
    /// This sorter will require at least 16MB (<c>BUFFER_BYTES</c> * <c>HISTOGRAM_SIZE</c>)
    /// RAM.
    /// </para>
    /// </summary>
    internal class ForwardIndexSorter
    {
        private static readonly int HISTOGRAM_SIZE = 256;
        private static readonly int BUFFER_SIZE = 8192;
        private static readonly int BUFFER_BYTES = BUFFER_SIZE * sizeof(long);
        private readonly Directory directory;
        private readonly Bucket[] buckets = new Bucket[HISTOGRAM_SIZE];
        private class Bucket
        {
            internal readonly ByteBuffersDataOutput fps = new ByteBuffersDataOutput();
            private readonly long[] buffer = new long[BUFFER_SIZE];
            private IndexOutput output;
            private int bufferUsed;
            internal int blockNum;
            private long lastFp;
            internal int finalBlockSize;
            internal void AddEntry(long l)
            {
                buffer[bufferUsed++] = l;
                if (bufferUsed == BUFFER_SIZE)
                {
                    Flush(false);
                }
            }

            internal void Flush(bool isFinal)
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

            internal void Reset(IndexOutput resetOutput)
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
            if (Asserts.Enabled && !((fpDelta & 0x07) == 0))
                throw new InvalidOperationException("fpDelta should be multiple of 8");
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

        internal ForwardIndexSorter(Directory directory)
        {
            this.directory = directory;
            for (int i = 0; i < HISTOGRAM_SIZE; i++)
            {
                buckets[i] = new Bucket();
            }
        }

        private void Consume(string fileName, ILongConsumer consumer)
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

        private void Consume(string fileName, long indexFP, ILongConsumer consumer)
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

        private ILongConsumer Consumer(int shift)
        {
            return new AnonymousLongConsumer1(this, shift);
        }

        private sealed class AnonymousLongConsumer1 : ILongConsumer
        {
            public void Accept(long value)
            {
                int b = (int)((value >>> shift) & 0xFF);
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

        internal virtual void SortAndConsume(string fileName, int maxDoc, ILongConsumer consumer)
        {
            int bitsRequired = PackedInts.BitsRequired(maxDoc);
            string sourceFileName = fileName;
            long indexFP = -1;
            for (int shift = 0; shift < bitsRequired; shift += 8)
            {
                using (IndexOutput output = directory.CreateTempOutput(fileName, "sort", IOContext.DEFAULT))
                {
                    Arrays.Stream(buckets).ForEach((b) => b.Reset(output));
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

    internal interface ILongConsumer
    {
        void Accept(long value);
        void OnFinish()
        {
        }
    }
}
