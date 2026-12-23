using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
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

namespace Lucene.Tests.Search;
public abstract class ShardSearchingTestBase : LuceneTestCase
{
    // TODO: maybe SLM should throw this instead of returning null...
    /// <summary>
    /// Thrown when the lease for a searcher has expired.
    /// </summary>
    public class SearcherExpiredException : Exception
    {
        public SearcherExpiredException(string message) : base(message)
        {
        }
    }

    internal record FieldAndShardVersion(int nodeID, long version, string field)
    {
        public override string ToString()
        {
            return "FieldAndShardVersion(field=" + field + " nodeID=" + nodeID + " version=" + version + ")";
        }
    }

    internal record TermAndShardVersion(int nodeID, long version, Term term)
    {
        public virtual bool Equals(TermAndShardVersion other)
        {
            return term.Equals(other.term) && version == other.version && nodeID == other.nodeID;
        }

        public override int GetHashCode() => term.GetHashCode() + version.GetHashCode() + nodeID.GetHashCode(); 
    }

    // We share field stats for these fields on each node
    // reopen:
    private readonly string[] fieldsToShare = new string[]
    {
        "body",
        "title"
    };
    // Called by one node once it has reopened, to notify all
    // other nodes.  This is just a mock (since it goes and
    // directly updates all other nodes, in RAM)... in a real
    // env this would hit the wire, sending version &
    // field stats to all other nodes:
    internal virtual void BroadcastNodeReopen(int nodeID, long version, IndexSearcher newSearcher)
    {
        if (VERBOSE)
        {
            DummySystem.@out.Println("REOPEN: nodeID=" + nodeID + " version=" + version + " maxDoc=" + newSearcher.GetIndexReader().MaxDoc());
        }

        // Broadcast new field stats for this node to all
        // other nodes:
        foreach (string field in fieldsToShare)
        {
            FieldStats stats = newSearcher.FieldStats(field);
            if (stats != null)
            {
                foreach (NodeState node in nodes)
                {
                    // Don't put my own field stats into the cache;
                    // we pull locally:
                    if (node.myNodeID != nodeID)
                    {
                        node.fieldStatsCache.Put(new FieldAndShardVersion(nodeID, version, field), stats);
                    }
                }
            }
        }

        foreach (NodeState node in nodes)
        {
            node.UpdateNodeVersion(nodeID, version);
        }
    }

    // TODO: broadcastNodeExpire?  then we can purge the
    // known-stale cache entries...
    // MOCK: in a real env you have to hit the wire
    // (send this query to all remote nodes
    // concurrently):
    internal virtual TopDocs SearchNode(int nodeID, long[] nodeVersions, Query q, Sort sort, int numHits, ScoreDoc searchAfter)
    {
        NodeState.ShardIndexSearcher s = nodes[nodeID].Acquire(nodeVersions);
        try
        {
            if (sort == null)
            {
                if (searchAfter != null)
                {
                    return s.LocalSearchAfter(searchAfter, q, numHits);
                }
                else
                {
                    return s.LocalSearch(q, numHits);
                }
            }
            else
            {
                // not supported yet
                if (Asserts.Enabled && !(searchAfter == null))
                    throw new InvalidOperationException("searchAfter==null");
                return s.LocalSearch(q, numHits, sort);
            }
        }
        finally
        {
            nodes[nodeID].Release(s);
        }
    }

    // Mock: in a real env, this would hit the wire and get
    // term stats from remote node
    internal virtual Dictionary<Term, TermStats> GetNodeTermStats(HashSet<Term> terms, int nodeID, long version)
    {
        NodeState node = nodes[nodeID];
        Dictionary<Term, TermStats> stats = new Dictionary<Term, TermStats>();
        IndexSearcher s = node.searchers.Acquire(version);
        if (s == null)
        {
            throw new SearcherExpiredException("node=" + nodeID + " version=" + version);
        }

        try
        {
            foreach (Term term in terms)
            {
                TermStates ts = TermStates.Build(s, term, true);
                if (ts.DocFreq() > 0)
                {
                    stats.Put(term, s.TermStats(term, ts.DocFreq(), ts.TotalTermFreq()));
                }
            }
        }
        finally
        {
            node.searchers.Release(s);
        }

        return stats;
    }

    /// <summary>
    /// Simulated shard node under test
    /// </summary>
    protected sealed class NodeState : IDisposable
    {
        public readonly Lucene.Store.Directory dir;
        public readonly Lucene.Index.IndexWriter writer;
        public readonly SearcherLifetimeManager searchers;
        public readonly SearcherManager mgr;
        public readonly int myNodeID;
        public readonly long[] currentNodeVersions;
        internal readonly ConcurrentDictionary<FieldAndShardVersion, FieldStats> fieldStatsCache = new ConcurrentDictionary<FieldAndShardVersion, FieldStats>();
        internal readonly ConcurrentDictionary<TermAndShardVersion, TermStats> termStatsCache = new ConcurrentDictionary<TermAndShardVersion, TermStats>();
        /// <summary>
        /// Matches docs in the local shard but scores based on aggregated stats ("mock distributed
        /// scoring") from all nodes.
        /// </summary>
        public class ShardIndexSearcher : IndexSearcher
        {
            // Version for the node searchers we search:
            public readonly long[] nodeVersions;
            public readonly int myNodeID;
            public ShardIndexSearcher(NodeState pclass, long[] nodeVersions, IndexReader localReader, int nodeID) : base(localReader)
            {
                this.pclass = pclass;
                this.nodeVersions = nodeVersions;
                myNodeID = nodeID;
                if (Asserts.Enabled && !(myNodeID == this.pclass.myNodeID))
                    throw new InvalidOperationException("myNodeID=" + nodeID + " NodeState.this.myNodeID=" + this.myNodeID);
            }

            public override Query Rewrite(Query original)
            {
                IndexSearcher localSearcher = new IndexSearcher(GetIndexReader());
                original = localSearcher.Rewrite(original);
                HashSet<Term> terms = new HashSet<Term>();
                original.Visit(QueryVisitor.TermCollector(terms));
                // Make a single request to remote nodes for term
                // stats:
                for (int nodeID = 0; nodeID < nodeVersions.Length; nodeID++)
                {
                    if (nodeID == myNodeID)
                    {
                        continue;
                    }

                    HashSet<Term> missing = new HashSet<Term>();
                    foreach (Term term in terms)
                    {
                        TermAndShardVersion key = new TermAndShardVersion(nodeID, nodeVersions[nodeID], term);
                        if (!this.pclass.termStatsCache.ContainsKey(key))
                        {
                            missing.Add(term);
                        }
                    }

                    if (missing.Count != 0)
                    {
                        foreach (KeyValuePair<Term, TermStats> ent in this.pclass.pclass.GetNodeTermStats(missing, nodeID, nodeVersions[nodeID]).EntrySet())
                        {
                            if (ent.GetValue() != null)
                            {
                                TermAndShardVersion key = new TermAndShardVersion(nodeID, nodeVersions[nodeID], ent.GetKey());
                                this.pclass.termStatsCache.Put(key, ent.GetValue());
                            }
                        }
                    }
                }

                return original;
            }

            public override TermStats TermStats(Term term, int docFreq, long totalTermFreq)
            {
                if (Asserts.Enabled && !(term != null))
                    throw new InvalidOperationException("term!=null");
                long distributedDocFreq = 0;
                long distributedTotalTermFreq = 0;
                for (int nodeID = 0; nodeID < nodeVersions.Length; nodeID++)
                {
                    TermStats subStats;
                    if (nodeID == myNodeID)
                    {
                        subStats = base.TermStats(term, docFreq, totalTermFreq);
                    }
                    else
                    {
                        TermAndShardVersion key = new TermAndShardVersion(nodeID, nodeVersions[nodeID], term);
                        subStats = this.pclass.termStatsCache.GetValueOrDefault(key);
                        if (subStats == null)
                        {
                            // term not found
                            continue;
                        }
                    }

                    long nodeDocFreq = subStats.docFreq;
                    distributedDocFreq += nodeDocFreq;
                    long nodeTotalTermFreq = subStats.totalTermFreq;
                    distributedTotalTermFreq += nodeTotalTermFreq;
                }

                if (Asserts.Enabled && !(distributedDocFreq > 0))
                    throw new InvalidOperationException("distributedDocFreq>0");
                return new TermStats(term.Bytes(), distributedDocFreq, distributedTotalTermFreq);
            }

            public override FieldStats FieldStats(string field)
            {
                // TODO: we could compute this on init and cache,
                // since we are re-inited whenever any nodes have a
                // new reader
                long docCount = 0;
                long sumTotalTermFreq = 0;
                long sumDocFreq = 0;
                long maxDoc = 0;
                for (int nodeID = 0; nodeID < nodeVersions.Length; nodeID++)
                {
                    FieldAndShardVersion key = new FieldAndShardVersion(nodeID, nodeVersions[nodeID], field);
                    FieldStats nodeStats;
                    if (nodeID == myNodeID)
                    {
                        nodeStats = base.FieldStats(field);
                    }
                    else
                    {
                        nodeStats = this.pclass.fieldStatsCache.GetValueOrDefault(key);
                    }

                    if (nodeStats == null)
                    {
                        // field not in sub at all
                        continue;
                    }

                    long nodeDocCount = nodeStats.docCount;
                    docCount += nodeDocCount;
                    long nodeSumTotalTermFreq = nodeStats.sumTotalTermFreq;
                    sumTotalTermFreq += nodeSumTotalTermFreq;
                    long nodeSumDocFreq = nodeStats.sumDocFreq;
                    sumDocFreq += nodeSumDocFreq;
                    if (Asserts.Enabled && !(nodeStats.maxDoc >= 0))
                        throw new InvalidOperationException("nodeStats.MaxDoc()>=0");
                    maxDoc += nodeStats.maxDoc;
                }

                if (maxDoc == 0)
                {
                    // field not found across any node whatsoever
                    return null;
                }
                else
                {
                    return new FieldStats(field, maxDoc, docCount, sumTotalTermFreq, sumDocFreq);
                }
            }

            public override TopDocs Search(Query query, int numHits)
            {
                TopDocs[] shardHits = new TopDocs[nodeVersions.Length];
                for (int nodeID = 0; nodeID < nodeVersions.Length; nodeID++)
                {
                    if (nodeID == myNodeID)
                    {
                        // My node; run using local shard searcher we
                        // already acquired:
                        shardHits[nodeID] = LocalSearch(query, numHits);
                    }
                    else
                    {
                        shardHits[nodeID] = this.pclass.pclass.SearchNode(nodeID, nodeVersions, query, null, numHits, null);
                    }

                    for (int i = 0; i < shardHits[nodeID].scoreDocs.Length; i++)
                    {
                        shardHits[nodeID].scoreDocs[i].shardIndex = nodeID;
                    }
                }

                // Merge:
                return TopDocs.Merge(numHits, shardHits);
            }

            public virtual TopDocs LocalSearch(Query query, int numHits)
            {
                return base.Search(query, numHits);
            }

            public override TopDocs SearchAfter(ScoreDoc after, Query query, int numHits)
            {
                if (after == null)
                {
                    return base.SearchAfter(after, query, numHits);
                }

                TopDocs[] shardHits = new TopDocs[nodeVersions.Length];
                // results are merged in that order: score, shardIndex, doc. therefore we set
                // after to after.score and depending on the nodeID we set doc to either:
                // - not collect any more documents with that score (only with worse score)
                // - collect more documents with that score (and worse) following the last collected
                // document
                // - collect all documents with that score (and worse)
                ScoreDoc shardAfter = new ScoreDoc(after.doc, after.score);
                for (int nodeID = 0; nodeID < nodeVersions.Length; nodeID++)
                {
                    if (nodeID < after.shardIndex)
                    {
                        // all documents with after.score were already collected, so collect
                        // only documents with worse scores.
                        NodeState.ShardIndexSearcher s = this.pclass.pclass.nodes[nodeID].Acquire(nodeVersions);
                        try
                        {
                            // Setting after.doc to reader.maxDoc-1 is a way to tell
                            // TopScoreDocCollector that no more docs with that score should
                            // be collected. note that in practice the shard which sends the
                            // request to a remote shard won't have reader.maxDoc at hand, so
                            // it will send some arbitrary value which will be fixed on the
                            // other end.
                            shardAfter.doc = s.GetIndexReader().MaxDoc() - 1;
                        }
                        finally
                        {
                            this.pclass.pclass.nodes[nodeID].Release(s);
                        }
                    }
                    else if (nodeID == after.shardIndex)
                    {
                        // collect all documents following the last collected doc with
                        // after.score + documents with worse scores.
                        shardAfter.doc = after.doc;
                    }
                    else
                    {
                        // all documents with after.score (and worse) should be collected
                        // because they didn't make it to top-N in the previous round.
                        shardAfter.doc = -1;
                    }

                    if (nodeID == myNodeID)
                    {
                        // My node; run using local shard searcher we
                        // already acquired:
                        shardHits[nodeID] = LocalSearchAfter(shardAfter, query, numHits);
                    }
                    else
                    {
                        shardHits[nodeID] = this.pclass.pclass.SearchNode(nodeID, nodeVersions, query, null, numHits, shardAfter);
                    }

                    for (int i = 0; i < shardHits[nodeID].scoreDocs.Length; i++)
                    {
                        shardHits[nodeID].scoreDocs[i].shardIndex = nodeID;
                    } // System.out.println("  node=" + nodeID + " totHits=" + shardHits[nodeID].totalHits);
                }

                // Merge:
                return TopDocs.Merge(numHits, shardHits);
            }

            public virtual TopDocs LocalSearchAfter(ScoreDoc after, Query query, int numHits)
            {
                return base.SearchAfter(after, query, numHits);
            }

            public override TopFieldDocs Search(Query query, int numHits, Sort sort)
            {
                if (Asserts.Enabled && !(sort != null))
                    throw new InvalidOperationException("sort!=null");
                TopFieldDocs[] shardHits = new TopFieldDocs[nodeVersions.Length];
                for (int nodeID = 0; nodeID < nodeVersions.Length; nodeID++)
                {
                    if (nodeID == myNodeID)
                    {
                        // My node; run using local shard searcher we
                        // already acquired:
                        shardHits[nodeID] = LocalSearch(query, numHits, sort);
                    }
                    else
                    {
                        shardHits[nodeID] = (TopFieldDocs)(this.pclass.pclass.SearchNode(nodeID, nodeVersions, query, sort, numHits, null));
                    }

                    for (int i = 0; i < shardHits[nodeID].scoreDocs.Length; i++)
                    {
                        shardHits[nodeID].scoreDocs[i].shardIndex = nodeID;
                    }
                }

                // Merge:
                return TopDocs.Merge(sort, numHits, shardHits);
            }

            public virtual TopFieldDocs LocalSearch(Query query, int numHits, Sort sort)
            {
                return base.Search(query, numHits, sort);
            }

            private readonly NodeState pclass;
        }

        private volatile ShardIndexSearcher currentShardSearcher;
        public NodeState(ShardSearchingTestBase pclass, Random random, int nodeID, int numNodes)
        {
            this.pclass = pclass;
            myNodeID = nodeID;
            dir = NewFSDirectory(CreateTempDir("ShardSearchingTestBase"));
            // TODO: set warmer
            MockAnalyzer analyzer = new MockAnalyzer(Random());
            analyzer.SetMaxTokenLength(TestUtil.NextInt(Random(), 1, IndexWriter.MAX_TERM_LENGTH));
            Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(analyzer);
            iwc.SetOpenMode(IndexWriterConfig.OpenMode.CREATE);
            if (VERBOSE)
            {
                iwc.SetInfoStream(new PrintStreamInfoStream(DummySystem.@out));
            }

            writer = new Lucene.Index.IndexWriter(dir, iwc);
            mgr = new SearcherManager(writer, null);
            searchers = new SearcherLifetimeManager();
            // Init w/ 0s... caller above will do initial
            // "broadcast" by calling initSearcher:
            currentNodeVersions = new long[numNodes];
        }

        public void InitSearcher(long[] nodeVersions)
        {
            if (Asserts.Enabled && !(currentShardSearcher == null))
                throw new InvalidOperationException("currentShardSearcher==null");
            Array.Copy(nodeVersions, 0, currentNodeVersions, 0, currentNodeVersions.Length);
            currentShardSearcher = new ShardIndexSearcher(this, (long[])currentNodeVersions.Clone(), mgr.Acquire().GetIndexReader(), myNodeID);
        }

        public void UpdateNodeVersion(int nodeID, long version)
        {
            currentNodeVersions[nodeID] = version;
            if (currentShardSearcher != null)
            {
                currentShardSearcher.GetIndexReader().DecRef();
            }

            currentShardSearcher = new ShardIndexSearcher(this, (long[])currentNodeVersions.Clone(), mgr.Acquire().GetIndexReader(), myNodeID);
        }

        // Get the current (fresh) searcher for this node
        public ShardIndexSearcher Acquire()
        {
            while (true)
            {
                ShardIndexSearcher s = currentShardSearcher;
                // In theory the reader could get decRef'd to 0
                // before we have a chance to incRef, ie if a reopen
                // happens right after the above line, this thread
                // gets stalled, and the old IR is closed.  So we
                // must try/retry until incRef succeeds:
                if (s.GetIndexReader().TryIncRef())
                {
                    return s;
                }
            }
        }

        public void Release(ShardIndexSearcher s)
        {
            s.GetIndexReader().DecRef();
        }

        // Get and old searcher matching the specified versions:
        public ShardIndexSearcher Acquire(long[] nodeVersions)
        {
            IndexSearcher s = searchers.Acquire(nodeVersions[myNodeID]);
            if (s == null)
            {
                throw new SearcherExpiredException("nodeID=" + myNodeID + " version=" + nodeVersions[myNodeID]);
            }

            return new ShardIndexSearcher(this, nodeVersions, s.GetIndexReader(), myNodeID);
        }

        // Reopen local reader
        public void Reopen()
        {
            IndexSearcher before = mgr.Acquire();
            mgr.Release(before);
            mgr.MaybeRefresh();
            IndexSearcher after = mgr.Acquire();
            try
            {
                if (after != before)
                {
                    // New searcher was opened
                    long version = searchers.Record(after);
                    searchers.Prune(new SearcherLifetimeManager.PruneByAge(this.pclass.maxSearcherAgeSeconds));
                    this.pclass.BroadcastNodeReopen(myNodeID, version, after);
                }
            }
            finally
            {
                mgr.Release(after);
            }
        }

        public void Dispose()
        {
            if (currentShardSearcher != null)
            {
                currentShardSearcher.GetIndexReader().DecRef();
            }

            searchers.Dispose();
            mgr.Dispose();
            writer.Dispose();
            dir.Dispose();
        }

        private readonly ShardSearchingTestBase pclass;
    }

    // TODO: make this more realistic, ie, each node should
    // have its own thread, so we have true node to node
    // concurrency
    private sealed class ChangeIndices : ThreadWrapper
    {
        public ChangeIndices(ShardSearchingTestBase pclass)
        {
            this.pclass = pclass;
        }
        public override void Run()
        {
            try
            {
                using (LineFileDocs docs = new LineFileDocs(Random()))
                {
                    int numDocs = 0;
                    while (DummySystem.NanoTime() < this.pclass.endTimeNanos)
                    {
                        int what = Random().NextInt(3);
                        NodeState node = this.pclass.nodes[Random().NextInt(this.pclass.nodes.Length)];
                        if (numDocs == 0 || what == 0)
                        {
                            node.writer.AddDocument(docs.NextDoc());
                            numDocs++;
                        }
                        else if (what == 1)
                        {
                            node.writer.UpdateDocument(new Term("docid", "" + Random().NextInt(numDocs)), docs.NextDoc());
                            numDocs++;
                        }
                        else
                        {
                            node.writer.DeleteDocuments(new Term("docid", "" + Random().NextInt(numDocs)));
                        }

                        if (Random().NextInt(17) == 12)
                        {
                            node.writer.Commit();
                        }

                        if (Random().NextInt(17) == 12)
                        {
                            this.pclass.nodes[Random().NextInt(this.pclass.nodes.Length)].Reopen();
                        }
                    }
                }
            }
            catch (Exception t)
            {
                DummySystem.@out.Println("FAILED:");
                t.PrintStackTrace(DummySystem.@out);
                throw new Exception(nameof(Exception), t);
            }
        }

        private readonly ShardSearchingTestBase pclass;
    }

    protected NodeState[] nodes;
    internal int maxSearcherAgeSeconds;
    public long endTimeNanos;
    private ThreadWrapper changeIndicesThread;
    protected virtual void Start(int numNodes, double runTimeSec, int maxSearcherAgeSeconds)
    {
        endTimeNanos = DummySystem.NanoTime() + (long)((runTimeSec * 1000000000));
        this.maxSearcherAgeSeconds = maxSearcherAgeSeconds;
        nodes = new NodeState[numNodes];
        for (int nodeID = 0; nodeID < numNodes; nodeID++)
        {
            nodes[nodeID] = new NodeState(this, Random(), nodeID, numNodes);
        }

        long[] nodeVersions = new long[nodes.Length];
        for (int nodeID = 0; nodeID < numNodes; nodeID++)
        {
            IndexSearcher s = nodes[nodeID].mgr.Acquire();
            try
            {
                nodeVersions[nodeID] = nodes[nodeID].searchers.Record(s);
            }
            finally
            {
                nodes[nodeID].mgr.Release(s);
            }
        }

        for (int nodeID = 0; nodeID < numNodes; nodeID++)
        {
            IndexSearcher s = nodes[nodeID].mgr.Acquire();
            if (Asserts.Enabled && !(nodeVersions[nodeID] == nodes[nodeID].searchers.Record(s)))
                throw new InvalidOperationException("nodeVersions[nodeID]==nodes[nodeID].searchers.Record(s)");
            if (Asserts.Enabled && !(s != null))
                throw new InvalidOperationException("s!=null");
            try
            {
                BroadcastNodeReopen(nodeID, nodeVersions[nodeID], s);
            }
            finally
            {
                nodes[nodeID].mgr.Release(s);
            }
        }

        changeIndicesThread = new ChangeIndices(this);
        changeIndicesThread.Start();
    }

    protected virtual void Finish()
    {
        changeIndicesThread.Join();
        foreach (NodeState node in nodes)
        {
            node.Dispose();
        }
    }

    /// <summary>
    /// An IndexSearcher and associated version (lease)
    /// </summary>
    protected record SearcherAndVersion(IndexSearcher searcher, long version)
    {
    }
}