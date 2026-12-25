using Lucene.Internal.Hppc;
using Lucene.Search;
using Lucene.Search.Knn;
using static Lucene.Search.DocIdSetIterator;
using static Lucene.Util.Hnsw.HnswUtil;

namespace Lucene.Util.Hnsw;

/// <summary>
/// <para>
/// Builder for HNSW graph. See <see cref="HnswGraph"/> for a gloss on the algorithm and the meaning of the
/// hyper-parameters.
/// </para>
/// <para>
/// Thread-safety: This class is NOT thread safe, it cannot be shared across threads, however, it
/// IS safe for multiple HnswGraphBuilder to build the same graph, if the graph's size is known in
/// the beginning (like when doing merge)
/// </para>
/// </summary>
public class HnswGraphBuilder : IHnswBuilder
{
    /// <summary>
    /// Default number of maximum connections per node
    /// </summary>
    public static readonly int DEFAULT_MAX_CONN = 16;
    /// <summary>
    /// Default number of the size of the queue maintained while searching during a graph construction.
    /// </summary>
    public static readonly int DEFAULT_BEAM_WIDTH = 100;
    /// <summary>
    /// Default random seed for level generation *
    /// </summary>
    private static readonly long DEFAULT_RAND_SEED = 42;
    /// <summary>
    /// A name for the HNSW component for the info-stream *
    /// </summary>
    public static readonly string HNSW_COMPONENT = "HNSW";
    /// <summary>
    /// Random seed for level generation; public to expose for testing *
    /// </summary>
    public static long randSeed = DEFAULT_RAND_SEED;
    private static readonly int MAX_BULK_SCORE_NODES = 8;
    // max number of connections on upper layers
    protected readonly int M;
    private readonly double ml;
    // for bulk scoring
    private readonly int[] bulkScoreNodes;
    // for bulk scoring
    private readonly float[] bulkScores;
    private readonly SplittableRandom random;
    protected internal readonly IUpdateableRandomVectorScorer scorer;
    protected readonly HnswGraphSearcher graphSearcher;
    // for upper levels of graph search
    private readonly GraphBuilderKnnCollector entryCandidates;
    protected readonly GraphBuilderKnnCollector beamCandidates; // for levels of graph where we add the node
    private readonly GraphBuilderKnnCollector beamCandidates0;
    protected internal readonly OnHeapHnswGraph hnsw;
    internal readonly HnswLock hnswLock;
    protected InfoStream infoStream = InfoStream.GetDefault();
    private IORunnable abortCheck;
    protected bool frozen;
    /// <summary>
    /// Merge-level start time in nanoseconds. When set, the periodic progress prints (every 10K
    /// vectors) show elapsed time since the overall merge began rather than since the current chunk
    /// began. A value of -1 means not set (non-concurrent path).
    /// </summary>
    private long mergeStartTimeNs = -1;
    /// <summary>
    /// Shared accumulator for total worker time across all concurrent merge workers. Each chunk's
    /// elapsed time is added here so that effective concurrency can be computed at merge end.
    /// </summary>
    private AtomicInt64 cumulativeWorkTimeNs;
    /// <summary>
    /// Set the merge-level start time so progress prints show time since merge began.
    /// </summary>
    internal virtual void SetMergeStartTimeNs(long mergeStartTimeNs)
    {
        this.mergeStartTimeNs = mergeStartTimeNs;
    }

    /// <summary>
    /// Set the shared accumulator for tracking cumulative worker time across concurrent chunks.
    /// </summary>
    internal virtual void SetCumulativeWorkTimeNs(AtomicInt64 cumulativeWorkTimeNs)
    {
        this.cumulativeWorkTimeNs = cumulativeWorkTimeNs;
    }

    public static HnswGraphBuilder Create(IRandomVectorScorerSupplier scorerSupplier, int M, int beamWidth, long seed)
    {
        return new HnswGraphBuilder(scorerSupplier, M, beamWidth, seed, -1);
    }

    public static HnswGraphBuilder Create(IRandomVectorScorerSupplier scorerSupplier, int M, int beamWidth, long seed, int graphSize)
    {
        return new HnswGraphBuilder(scorerSupplier, M, beamWidth, seed, graphSize);
    }

    /// <summary>
    /// Reads all the vectors from vector values, builds a graph connecting them by their dense
    /// ordinals, using the given hyperparameter settings, and returns the resulting graph.
    /// </summary>
    /// <param name = "scorerSupplier">a supplier to create vector scorer from ordinals.</param>
    /// <param name = "M">– graph fanout parameter used to calculate the maximum number of connections a node
    ///     can have – M on upper layers, and M * 2 on the lowest level.</param>
    /// <param name = "beamWidth">the size of the beam search to use when finding nearest neighbors.</param>
    /// <param name = "seed">the seed for a random number generator used during graph construction. Provide this
    ///     to ensure repeatable construction.</param>
    /// <param name = "graphSize">size of graph, if unknown, pass in -1</param>
    protected internal HnswGraphBuilder(IRandomVectorScorerSupplier scorerSupplier, int M, int beamWidth, long seed, int graphSize) : this(scorerSupplier, beamWidth, seed, new OnHeapHnswGraph(M, graphSize))
    {
    }

    protected internal HnswGraphBuilder(IRandomVectorScorerSupplier scorerSupplier, int beamWidth, long seed, OnHeapHnswGraph hnsw) : this(scorerSupplier, beamWidth, seed, hnsw, null, new HnswGraphSearcher(new NeighborQueue(beamWidth, true), new FixedBitSet(hnsw.Size())))
    {
    }

    /// <summary>
    /// Reads all the vectors from vector values, builds a graph connecting them by their dense
    /// ordinals, using the given hyperparameter settings, and returns the resulting graph.
    /// </summary>
    /// <param name = "scorerSupplier">a supplier to create vector scorer from ordinals.</param>
    /// <param name = "beamWidth">the size of the beam search to use when finding nearest neighbors.</param>
    /// <param name = "seed">the seed for a random number generator used during graph construction. Provide this
    ///     to ensure repeatable construction.</param>
    /// <param name = "hnsw">the graph to build, can be previously initialized</param>
    internal HnswGraphBuilder(IRandomVectorScorerSupplier scorerSupplier, int beamWidth, long seed, OnHeapHnswGraph hnsw, HnswLock hnswLock, HnswGraphSearcher graphSearcher)
    {
        if (hnsw.MaxConn() <= 0)
        {
            throw new ArgumentException("M (max connections) must be positive");
        }

        if (beamWidth <= 0)
        {
            throw new ArgumentException("beamWidth must be positive");
        }

        this.M = hnsw.MaxConn();
        this.scorer = Objects.RequireNonNull(scorerSupplier, "scorer supplier must not be null").Scorer();
        // normalization factor for level generation; currently not configurable
        this.ml = M == 1 ? 1 : 1 / Math.Log(1.0 * M);
        this.random = new SplittableRandom(seed);
        this.hnsw = hnsw;
        this.hnswLock = hnswLock;
        this.graphSearcher = graphSearcher;
        // pick a number that keeps us from scoring TOO much for diversity checking
        // but enough to take advantage of bulk scoring
        this.bulkScoreNodes = new int[MAX_BULK_SCORE_NODES];
        this.bulkScores = new float[MAX_BULK_SCORE_NODES];
        entryCandidates = new GraphBuilderKnnCollector(1);
        beamCandidates = new GraphBuilderKnnCollector(beamWidth);
        beamCandidates0 = new GraphBuilderKnnCollector(Math.Min(beamWidth / 2, M * 3));
    }

    public virtual OnHeapHnswGraph Build(int maxOrd)
    {
        if (frozen)
        {
            throw new InvalidOperationException("This HnswGraphBuilder is frozen and cannot be updated");
        }

        if (infoStream.IsEnabled(HNSW_COMPONENT))
        {
            infoStream.Message(HNSW_COMPONENT, "build graph from " + maxOrd + " vectors");
        }

        AddVectors(maxOrd);
        return GetCompletedGraph();
    }

    public virtual void SetInfoStream(InfoStream infoStream)
    {
        this.infoStream = infoStream;
    }

    public virtual void SetAbortCheck(IORunnable abortCheck)
    {
        Objects.RequireNonNull(abortCheck);
        if (this.abortCheck != null)
        {
            throw new InvalidOperationException("abort check was already set");
        }

        this.abortCheck = abortCheck;
    }

    /// <summary>
    /// Runs the abort check if one has been set, otherwise does nothing. Subclasses should call this
    /// from any long-running merge operation so that a cancelled merge can be aborted promptly.
    /// </summary>
    protected void MaybeAbort()
    {
        if (abortCheck != null)
        {
            abortCheck();
        }
    }

    public virtual OnHeapHnswGraph GetCompletedGraph()
    {
        if (!frozen)
        {
            Finish();
        }

        return GetGraph();
    }

    public virtual OnHeapHnswGraph GetGraph()
    {
        return hnsw;
    }

    /// <summary>
    /// add vectors in range [minOrd, maxOrd)
    /// </summary>
    protected virtual void AddVectors(int minOrd, int maxOrd)
    {
        if (frozen)
        {
            throw new InvalidOperationException("This HnswGraphBuilder is frozen and cannot be updated");
        }

        long startNs = JavaSystem.NanoTime();
        long progressStartNs = mergeStartTimeNs != -1 ? mergeStartTimeNs : startNs;
        for (int node = minOrd; node < maxOrd; node++)
        {
            AddGraphNode(node);
            if ((node % 10000 == 0) && infoStream.IsEnabled(HNSW_COMPONENT))
            {
                PrintGraphBuildStatus(node, progressStartNs);
            }
        }

        long chunkedElapsedNs = JavaSystem.NanoTime() - startNs;
        if (cumulativeWorkTimeNs is not null)
        {
            cumulativeWorkTimeNs.AddAndGet(chunkedElapsedNs);
        }

        if (infoStream.IsEnabled(HNSW_COMPONENT))
        {
            double elapsedMs = chunkedElapsedNs / 1000000.0;
            infoStream.Message(HNSW_COMPONENT, String.Format(Locale.ROOT, "addVectors [{0} {1}): {2} vectors in {3:F2} ms", minOrd, maxOrd, maxOrd - minOrd, elapsedMs));
        }
    }

    private void AddVectors(int maxOrd)
    {
        AddVectors(0, maxOrd);
    }

    /// <summary>
    /// Note: this implementation is thread safe when the graph size is fixed (e.g. when merging) The
    /// process of adding a node is roughly: 1. Add the node to all levels from top to the bottom, but
    /// do not connect it to any other node, nor try to promote itself to an entry node before the
    /// connection is done. (Unless the graph is empty and this is the first node, in that case we set
    /// the entry node and return) 2. Do the search from top to bottom, remember all the possible
    /// neighbours on each level the node is on. 3. Add the neighbor to the node from bottom to top
    /// level. When adding the neighbour, we always add all the outgoing links first before adding an
    /// incoming link such that when a search visits this node, it can always find a way out 4. If the
    /// node has a level that is less or equal to the graph's max level, then we're done here. If the
    /// node has a level larger than the graph's max level, then we need to promote the node as the
    /// entry node. If, while we add the node to the graph, the entry node has changed (which means the
    /// graph level has changed as well), we need to reinsert the node to the newly introduced levels
    /// (repeating step 2,3 for new levels) and again try to promote the node to entry node.
    /// </summary>
    /// <param name="eps0">If specified, we will use it as the entry points of search on level 0, is useful
    ///     when you have some prior knowledge, e.g. in <see cref="MergingHnswGraphBuilder"/></param>
    private void AddGraphNodeInternal(int node, IUpdateableRandomVectorScorer scorer, IntHashSet eps0)
    {
        if (frozen)
        {
            throw new InvalidOperationException("Graph builder is already frozen");
        }

        if (abortCheck != null)
        {
            abortCheck();
        }

        int nodeLevel = GetRandomGraphLevel(ml, random);
        // first add nodes to all levels
        for (int level = nodeLevel; level >= 0; level--)
        {
            hnsw.AddNode(level, node);
        }

        // then promote itself as entry node if entry node is not set (this is the first ever node of
        // the graph)
        if (hnsw.TrySetNewEntryNode(node, nodeLevel))
        {
            return;
        }

        int lowestUnsetLevel = 0;
        int curMaxLevel;
        do
        {
            curMaxLevel = hnsw.NumLevels() - 1;
            // NOTE: the entry node and max level are not retrieved synchronously, which could lead to a
            // situation where
            //  the entry node's level is different from the graph's max level, but because we get the
            // level first,
            // we ensure that the entry node we get later will always exist on the curMaxLevel
            // e.g., curMaxLevel <= entryNode.level
            int[] eps = new int[]
            {
                hnsw.EntryNode()
            };
            // we first do the search from top to bottom
            // for levels > nodeLevel search with topk = 1
            GraphBuilderKnnCollector candidates = entryCandidates;
            for (int level = curMaxLevel; level > nodeLevel; level--)
            {
                candidates.Clear();
                graphSearcher.SearchLevel(candidates, scorer, level, eps, hnsw, null);
                eps[0] = candidates.PopNode();
            }

            // for levels <= nodeLevel search with topk = beamWidth, and add connections
            candidates = beamCandidates;
            NeighborArray[] scratchPerLevel = new NeighborArray[Math.Min(nodeLevel, curMaxLevel) - lowestUnsetLevel + 1];
            for (int i = scratchPerLevel.Length - 1; i >= 0; i--)
            {
                int level = i + lowestUnsetLevel;
                candidates.Clear();
                if (level == 0 && eps0 != null && eps0.Count() > 0)
                {
                    eps = eps0.ToArray();
                    candidates = beamCandidates0;
                }

                graphSearcher.SearchLevel(candidates, scorer, level, eps, hnsw, null);
                eps = candidates.PopUntilNearestKNodes();
                scratchPerLevel[i] = new NeighborArray(Math.Max(candidates.K(), M + 1), false);
                PopToScratch(candidates, scratchPerLevel[i]);
            }

            // then do connections from bottom up
            for (int i = 0; i < scratchPerLevel.Length; i++)
            {
                AddDiverseNeighbors(i + lowestUnsetLevel, node, scratchPerLevel[i], scorer, false);
            }

            lowestUnsetLevel += scratchPerLevel.Length;
            if (Asserts.Enabled && !(lowestUnsetLevel == Math.Min(nodeLevel, curMaxLevel) + 1))
                throw new InvalidOperationException("lowestUnsetLevel==Math.Min(nodeLevel,curMaxLevel)+1");
            if (lowestUnsetLevel == nodeLevel + 1)
            {
                // we have already set all the levels we need for this node
                return;
            }

            if (Asserts.Enabled && !(lowestUnsetLevel == curMaxLevel + 1 && nodeLevel > curMaxLevel))
                throw new InvalidOperationException("lowestUnsetLevel==curMaxLevel+1&&nodeLevel>curMaxLevel");
            // The node's level is higher than the graph's max level, so we need to
            // try to promote this node as the graph's entry node
            if (hnsw.TryPromoteNewEntryNode(node, nodeLevel, curMaxLevel))
            {
                return;
            }

            // If we're not able to promote, it means the graph must have already changed
            // and has a new max level and some other entry node
            if (hnsw.NumLevels() == curMaxLevel + 1)
            {
                // This is an impossible situation, if happens, then something above is
                // not hold
                throw new InvalidOperationException("We're not able to promote node " + node + " at level " + nodeLevel + " as entry node. But the max graph level " + curMaxLevel + " has not changed while we are inserting the node.");
            }
            // Ahead of Java: #17106. Linking the node moved the scorer to other nodes, point it back before
            // searching again
            scorer.SetScoringOrdinal(node);
        }
        while (true);
    }

    public virtual void AddGraphNode(int node)
    {
        scorer.SetScoringOrdinal(node);
        AddGraphNodeInternal(node, scorer, null);
    }

    public virtual void AddGraphNode(int node, IntHashSet eps0)
    {
        scorer.SetScoringOrdinal(node);
        AddGraphNodeInternal(node, scorer, eps0);
    }

    private void PrintGraphBuildStatus(int node, long startNs)
    {
        double elapsedMs = (JavaSystem.NanoTime() - startNs) / 1000000.0;
        infoStream.Message(HNSW_COMPONENT, String.Format(Locale.ROOT, "built {0} in {1:F2} ms", node, elapsedMs));
    }

    internal virtual void AddDiverseNeighbors(int level, int node, NeighborArray candidates, IUpdateableRandomVectorScorer scorer, bool isLinkRepair)
    {
        /* For each of the beamWidth nearest candidates (going from best to worst), select it only if it
         * is closer to target than it is to any of the already-selected neighbors (ie selected in this method,
         * since the node is new and has no prior neighbors).
         */
        NeighborArray neighbors = hnsw.GetNeighbors(level, node);
        int maxConnOnLevel = level == 0 ? M * 2 : M;
        bool[] mask;
        if (isLinkRepair && hnswLock != null)
        {
            // A repaired node is already discoverable, so lock its own array against a concurrent
            // reciprocal write.
            ReentrantReadWriteLock.Lock selfLock = hnswLock.Write(level, node);
            try
            {
                mask = SelectAndLinkDiverse(node, neighbors, candidates, maxConnOnLevel, scorer, isLinkRepair);
            }
            finally
            {
                selfLock.Unlock();
            }
        }
        else
        {
            mask = SelectAndLinkDiverse(node, neighbors, candidates, maxConnOnLevel, scorer, isLinkRepair);
        }

        // Link the selected nodes to the new node, and the new node to the selected nodes (again
        // applying diversity heuristic)
        // NOTE: here we're using candidates and mask but not the neighbour array because once we have
        // added incoming link there will be possibilities of this node being discovered and neighbour
        // array being modified. So using local candidates and mask is a safer option.
        for (int i = 0; i < candidates.Size(); i++)
        {
            if (mask[i] == false)
            {
                continue;
            }

            int nbr = candidates.Nodes()[i];
            if (hnswLock != null)
            {
                ReentrantReadWriteLock.Lock @lock = hnswLock.Write(level, nbr);
                try
                {
                    UpdateNeighbor(GetGraph().GetNeighbors(level, nbr), node, candidates.GetScores(i), nbr, scorer, isLinkRepair);
                }
                finally
                {
                    @lock.Unlock();
                }
            }
            else
            {
                UpdateNeighbor(hnsw.GetNeighbors(level, nbr), node, candidates.GetScores(i), nbr, scorer, isLinkRepair);
            }
        }
    }

    private void UpdateNeighbor(NeighborArray nbrsOfNbr, int node, float score, int nbr, IUpdateableRandomVectorScorer scorer, bool isLinkRepair)
    {
        // Only check for duplicates during link repair to avoid performance overhead during normal
        // construction
        if (isLinkRepair)
        {
            for (int j = 0; j < nbrsOfNbr.Size(); j++)
            {
                if (nbrsOfNbr.Nodes()[j] == node)
                    return;
            }
        }

        nbrsOfNbr.AddAndEnsureDiversity(node, score, nbr, scorer);
    }

    /// <summary>
    /// This method will select neighbors to add and return a mask telling the caller which candidates
    /// are selected
    /// </summary>
    private bool[] SelectAndLinkDiverse(int node, NeighborArray neighbors, NeighborArray candidates, int maxConnOnLevel, IUpdateableRandomVectorScorer scorer, bool isLinkRepair)
    {
        bool[] mask = new bool[candidates.Size()];
        // Select the best maxConnOnLevel neighbors of the new node, applying the diversity heuristic
        for (int i = candidates.Size() - 1; neighbors.Size() < maxConnOnLevel && i >= 0; i--)
        {
            // compare each neighbor (in distance order) against the closer neighbors selected so far,
            // only adding it if it is closer to the target than to any of the other selected neighbors
            int cNode = candidates.Nodes()[i];
            if (node == cNode)
            {
                continue;
            }

            float cScore = candidates.GetScores(i);
            if (Asserts.Enabled && !(cNode <= hnsw.MaxNodeId()))
                throw new InvalidOperationException("cNode<=hnsw.MaxNodeId()");
            scorer.SetScoringOrdinal(cNode);
            if (DiversityCheck(cScore, neighbors, scorer))
            {
                mask[i] = true;
                // here we don't need to lock, because there's no incoming link so no others is able to
                // discover this node such that no others will modify this neighbor array as well
                if (isLinkRepair)
                {
                    // there's a very small chance this is trying to add a duplicate node,
                    // if the scoring function is estimated and the highest score is NOT
                    // the identity function (which would already be filtered out by diversityCheck)
                    if (Contains(neighbors, cNode))
                    {
                        continue;
                    }

                    neighbors.AddOutOfOrder(cNode, cScore);
                }
                else
                {
                    neighbors.AddInOrder(cNode, cScore);
                }
            }
        }

        return mask;
    }

    private static bool Contains(NeighborArray array, int node)
    {
        for (int i = 0; i < array.Size(); i++)
        {
            if (array.Nodes()[i] == node)
                return true;
        }

        return false;
    }

    internal static void PopToScratch(GraphBuilderKnnCollector candidates, NeighborArray scratch)
    {
        scratch.Clear();
        int candidateCount = candidates.Size();
        // extract all the Neighbors from the queue into an array; these will now be
        // sorted from worst to best
        for (int i = 0; i < candidateCount; i++)
        {
            float maxSimilarity = candidates.MinimumScore();
            scratch.AddInOrder(candidates.PopNode(), maxSimilarity);
        }
    }

    /// <summary>
    /// </summary>
    /// <param name = "score">the score of the new candidate and node n, to be compared with scores of the
    ///     candidate and n's neighbors</param>
    /// <param name = "neighbors">the neighbors selected so far</param>
    /// <returns>whether the candidate is diverse given the existing neighbors</returns>
    private bool DiversityCheck(float score, NeighborArray neighbors, IRandomVectorScorer scorer)
    {
        int bulkScoreChunk = Math.Min((neighbors.Size() + 1) / 2, bulkScoreNodes.Length);
        for (int scored = 0; scored < neighbors.Size(); scored += bulkScoreChunk)
        {
            int chunkSize = Math.Min(bulkScoreChunk, neighbors.Size() - scored);
            Array.Copy(neighbors.Nodes(), scored, bulkScoreNodes, 0, chunkSize);
            if (scorer.BulkScore(bulkScoreNodes, bulkScores, chunkSize) >= score)
            {
                return false;
            }
        }

        return true;
    }

    private static int GetRandomGraphLevel(double ml, SplittableRandom random)
    {
        double randDouble;
        do
        {
            // avoid 0 value, as log(0) is undefined
            randDouble = random.NextDouble();
        }
        while (randDouble == 0.0);
        return (int)(-Math.Log(randDouble) * ml);
    }

    internal virtual void Finish()
    {
        // System.out.println("finish " + frozen);
        // TODO: Connect components can be exceptionally expensive, disabling
        //  see: https://github.com/apache/lucene/issues/14214
        // connectComponents();
        frozen = true;
    }

    private void ConnectComponents()
    {
        long start = JavaSystem.NanoTime();
        for (int level = 0; level < hnsw.NumLevels(); level++)
        {
            if (ConnectComponents(level) == false)
            {
                if (infoStream.IsEnabled(HNSW_COMPONENT))
                {
                    infoStream.Message(HNSW_COMPONENT, "connectComponents failed on level " + level);
                }
            }
        }

        if (infoStream.IsEnabled(HNSW_COMPONENT))
        {
            infoStream.Message(HNSW_COMPONENT, "connectComponents " + (JavaSystem.NanoTime() - start) / 1000000 + " ms");
        }
    }

    private bool ConnectComponents(int level)
    {
        FixedBitSet notFullyConnected = new FixedBitSet(hnsw.Size());
        int maxConn = M;
        if (level == 0)
        {
            maxConn *= 2;
        }

        IList<Component> components = HnswUtil.Components(hnsw, level, notFullyConnected, maxConn);
        if (infoStream.IsEnabled(HNSW_COMPONENT))
        {
            infoStream.Message(HNSW_COMPONENT, "connect " + components.Count + " components on level=" + level);
        }

        // System.out.println("HnswGraphBuilder. level=" + level + ": " + components);
        bool result = true;
        if (components.Count > 1)
        {
            // connect other components to the largest one
            Component c0 = components.Stream().Max(Comparator.ComparingInt((Component v) => v.size)).Get();
            if (c0.start == NO_MORE_DOCS)
            {
                // the component is already fully connected - no room for new connections
                return false;
            }

            // try for more connections? We only do one since otherwise they may become full
            // while linking
            GraphBuilderKnnCollector beam = new GraphBuilderKnnCollector(2);
            int[] eps = new int[1];
            foreach (Component c in components)
            {
                if (c != c0)
                {
                    if (c.start == NO_MORE_DOCS)
                    {
                        continue;
                    }

                    if (infoStream.IsEnabled(HNSW_COMPONENT))
                    {
                        infoStream.Message(HNSW_COMPONENT, "connect component " + c + " to " + c0);
                    }

                    beam.Clear();
                    eps[0] = c0.start;
                    scorer.SetScoringOrdinal(c.start);
                    // find the closest node in the largest component to the lowest-numbered node in this
                    // component that has room to make a connection
                    graphSearcher.SearchLevel(beam, scorer, level, eps, hnsw, notFullyConnected);
                    bool linked = false;
                    while (beam.Size() > 0)
                    {
                        int c0node = beam.PopNode();
                        if (c0node == c.start || notFullyConnected[c0node] == false)
                        {
                            continue;
                        }

                        float score = beam.MinimumScore();
                        if (Asserts.Enabled && !notFullyConnected[c0node])
                            throw new InvalidOperationException("notFullyConnected[c0node]");
                        // link the nodes
                        // System.out.println("link " + c0 + "." + c0node + " to " + c + "." + c.start());
                        Link(level, c0node, c.start, score, notFullyConnected);
                        linked = true;
                        if (infoStream.IsEnabled(HNSW_COMPONENT))
                        {
                            infoStream.Message(HNSW_COMPONENT, "connected ok " + c0node + " -> " + c.start);
                        }
                    }

                    if (!linked)
                    {
                        if (infoStream.IsEnabled(HNSW_COMPONENT))
                        {
                            infoStream.Message(HNSW_COMPONENT, "not connected; no free nodes found");
                        }

                        result = false;
                    }
                }
            }
        }

        return result;
    }

    // Try to link two nodes bidirectionally; the forward connection will always be made.
    // Update notFullyConnected.
    private void Link(int level, int n0, int n1, float score, FixedBitSet notFullyConnected)
    {
        NeighborArray nbr0 = hnsw.GetNeighbors(level, n0);
        NeighborArray nbr1 = hnsw.GetNeighbors(level, n1);
        // must subtract 1 here since the nodes array is one larger than the configured
        // max neighbors (M / 2M).
        // We should have taken care of this check by searching for not-full nodes
        int maxConn = nbr0.MaxSize() - 1;
        if (Asserts.Enabled && !notFullyConnected[n0])
            throw new InvalidOperationException("notFullyConnected[n0]");
        if (Asserts.Enabled && !(nbr0.Size() < maxConn))
            throw new InvalidOperationException("node " + n0 + " is full, has " + nbr0.Size() + " friends");
        nbr0.AddOutOfOrder(n1, score);
        if (nbr0.Size() == maxConn)
        {
            notFullyConnected.Clear(n0);
        }

        if (nbr1.Size() < maxConn)
        {
            nbr1.AddOutOfOrder(n0, score);
            if (nbr1.Size() == maxConn)
            {
                notFullyConnected.Clear(n1);
            }
        }
    }

    /// <summary>
    /// <para>
    /// Fixes disconnected nodes at a specific level by performing graph searches from their existing
    /// neighbors to find additional connections.
    /// </para>
    /// <para>
    /// For each disconnected node:
    /// </para>
    /// <list type="number">
    /// <item><description>Use existing neighbors as entry points for graph search</description></item>
    /// <item><description>Search the level to find candidate neighbors</description></item>
    /// <item><description>Add diverse neighbors using the HNSW heuristic selection algorithm</description></item>
    /// </list>
    /// <para>
    /// A node with no neighbors is instead connected from scratch via <see cref="AddConnections"/>.
    /// </para>
    /// <para>
    /// When <c>HnswLock</c> is set (concurrent repair) each node's existing neighbors are
    /// snapshot under its read lock, since another worker may be adding a reciprocal link into the
    /// same array.
    /// </para>
    /// </summary>
    /// <param name="disconnectedNodes">node ordinals that need additional neighbors</param>
    /// <param name="level">the level at which to repair connections</param>
    /// <param name="scorer">vector similarity scorer for distance calculations</param>
    /// <exception cref="IOException">if an I/O error occurs during search operations</exception>
    internal virtual void FixDisconnectedNodes(IntsRef disconnectedNodes, int level, IUpdateableRandomVectorScorer scorer)
    {
        int beamWidth = beamCandidates.K();
        GraphBuilderKnnCollector candidates = new GraphBuilderKnnCollector(beamWidth);
        NeighborArray scratchArray = new NeighborArray(beamWidth, false);

        for (int i = disconnectedNodes.offset; i < disconnectedNodes.offset + disconnectedNodes.length; i++)
        {
            int node = disconnectedNodes.ints[i];
            MaybeAbort();
            scorer.SetScoringOrdinal(node);

            int[] entryPoints;
            if (hnswLock != null)
            {
                ReentrantReadWriteLock.Lock readLock = hnswLock.Read(level, node);
                try
                {
                    NeighborArray existingNeighbors = hnsw.GetNeighbors(level, node);
                    int size = existingNeighbors.Size();
                    entryPoints = new int[size];
                    Array.Copy(existingNeighbors.Nodes(), 0, entryPoints, 0, size);
                }
                finally
                {
                    readLock.Unlock();
                }
            }
            else
            {
                NeighborArray existingNeighbors = hnsw.GetNeighbors(level, node);
                int size = existingNeighbors.Size();
                entryPoints = new int[size];
                Array.Copy(existingNeighbors.Nodes(), 0, entryPoints, 0, size);
            }

            // Use all existing neighbors as entry points for search
            if (entryPoints.Length > 0)
            {
                // Search from entry points to find candidate neighbors
                graphSearcher.SearchLevel(candidates, scorer, level, entryPoints, hnsw, null);
                PopToScratch(candidates, scratchArray);
                // Add diverse neighbors using HNSW heuristic (prunes similar neighbors)
                AddDiverseNeighbors(level, node, scratchArray, scorer, true);
            }
            else
            {
                // Node has no neighbors, add connections from scratch
                AddConnections(node, level, scorer);
            }

            // Clear for next iteration
            scratchArray.Clear();
            candidates.Clear();
        }
    }

    /// <summary>
    /// <para>
    /// Adds connections for an existing node at a specific level in the graph hierarchy.
    /// </para>
    /// <para>
    /// The process involves:
    /// </para>
    /// <list type="number">
    /// <item><description>Navigate down from the top level to find the closest node at the target level</description></item>
    /// <item><description>Perform a full search at the target level to find neighbors</description></item>
    /// <item><description>Add diverse neighbors using the HNSW heuristic selection</description></item>
    /// </list>
    /// </summary>
    /// <param name="node">the node ordinal to add connections for</param>
    /// <param name="targetLevel">the level to add connections at</param>
    /// <param name="scorer">vector similarity scorer for distance calculations</param>
    /// <exception cref="IOException">if an I/O error occurs during search or neighbor addition</exception>
    internal virtual void AddConnections(int node, int targetLevel, IUpdateableRandomVectorScorer scorer)
    {
        int beamWidth = beamCandidates.K();
        GraphBuilderKnnCollector candidates = new GraphBuilderKnnCollector(beamWidth);
        int[] eps = new int[] { hnsw.EntryNode() };

        // Navigate down from top to target level, greedily moving toward the new node
        for (int level = hnsw.NumLevels() - 1; level > targetLevel; level--)
        {
            graphSearcher.SearchLevel(candidates, scorer, level, eps, hnsw, null);
            eps[0] = candidates.PopNode();
            candidates.Clear();
        }

        // Perform full search at target level to find neighbors
        graphSearcher.SearchLevel(candidates, scorer, targetLevel, eps, hnsw, null);

        NeighborArray scratchArray = new NeighborArray(beamWidth, false);
        PopToScratch(candidates, scratchArray);

        // Add diverse neighbors and establish bidirectional connections
        AddDiverseNeighbors(targetLevel, node, scratchArray, scorer, true);
    }

    /// <summary>
    /// <para>
    /// A restricted, specialized knnCollector that can be used when building a graph.
    /// </para>
    /// <para>
    /// Does not support TopDocs
    /// </para>
    /// </summary>
    public sealed class GraphBuilderKnnCollector : IKnnCollector
    {
        private readonly NeighborQueue queue;
        private readonly int k;
        private long visitedCount;
        /// <summary>
        /// </summary>
        /// <param name = "k">the number of neighbors to collect</param>
        public GraphBuilderKnnCollector(int k)
        {
            this.queue = new NeighborQueue(k, false);
            this.k = k;
        }

        public int Size()
        {
            return queue.Size();
        }

        public int PopNode()
        {
            return queue.Pop();
        }

        public int[] PopUntilNearestKNodes()
        {
            while (Size() > K())
            {
                queue.Pop();
            }

            return queue.Nodes();
        }

        public float MinimumScore()
        {
            return queue.TopScore();
        }

        public void Clear()
        {
            this.queue.Clear();
            this.visitedCount = 0;
        }

        public bool EarlyTerminated()
        {
            return false;
        }

        public void IncVisitedCount(int count)
        {
            this.visitedCount += count;
        }

        public long VisitedCount()
        {
            return visitedCount;
        }

        public long VisitLimit()
        {
            return long.MaxValue;
        }

        public int K()
        {
            return k;
        }

        public bool Collect(int docId, float similarity)
        {
            return queue.InsertWithOverflow(docId, similarity);
        }

        public float MinCompetitiveSimilarity()
        {
            return queue.Size() >= K() ? queue.TopScore() : float.NegativeInfinity;
        }

        public TopDocs TopDocs()
        {
            throw new ArgumentException();
        }

        public KnnSearchStrategy GetSearchStrategy()
        {
            return null;
        }
    }
}
