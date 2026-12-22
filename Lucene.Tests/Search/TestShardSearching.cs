using Lucene.Index;
using Lucene.Tests.Search;
using static Lucene.Tests.Util.LuceneTestCase;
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

namespace Lucene.Search;
[SuppressCodecs("SimpleText", "Direct")]
public class TestShardSearching : ShardSearchingTestBase
{
    private class PreviousSearchState
    {
        public readonly long searchTimeNanos;
        public readonly long[] versions;
        public readonly ScoreDoc searchAfterLocal;
        public readonly ScoreDoc searchAfterShard;
        public readonly Sort sort;
        public readonly Query query;
        public readonly int numHitsPaged;
        public PreviousSearchState(Query query, Sort sort, ScoreDoc searchAfterLocal, ScoreDoc searchAfterShard, long[] versions, int numHitsPaged)
        {
            this.versions = (long[])versions.Clone();
            this.searchAfterLocal = searchAfterLocal;
            this.searchAfterShard = searchAfterShard;
            this.sort = sort;
            this.query = query;
            this.numHitsPaged = numHitsPaged;
            searchTimeNanos = DummySystem.NanoTime();
        }
    }

    [Nightly]
    public virtual void TestSimple()
    {
        int numNodes = TestUtil.NextInt(Random(), 1, 10);
        double runTimeSec = TEST_NIGHTLY ? AtLeast(5) : AtLeast(1);
        int minDocsToMakeTerms = TestUtil.NextInt(Random(), 5, 20);
        int maxSearcherAgeSeconds = TestUtil.NextInt(Random(), 1, 3);
        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: numNodes=" + numNodes + " runTimeSec=" + runTimeSec + " maxSearcherAgeSeconds=" + maxSearcherAgeSeconds);
        }

        Start(numNodes, runTimeSec, maxSearcherAgeSeconds);
        IList<PreviousSearchState> priorSearches = new List<PreviousSearchState>();
        IList<BytesRef> terms = null;
        while (DummySystem.NanoTime() < endTimeNanos)
        {
            bool doFollowon = priorSearches.Count > 0 && Random().NextInt(7) == 1;
            // Pick a random node; we will run the query on this node:
            int myNodeID = Random().NextInt(numNodes);
            NodeState.ShardIndexSearcher localShardSearcher;
            PreviousSearchState prevSearchState;
            if (doFollowon)
            {
                // Pretend user issued a followon query:
                prevSearchState = priorSearches[Random().NextInt(priorSearches.Count)];
                if (VERBOSE)
                {
                    DummySystem.@out.Println("\nTEST: follow-on query age=" + ((DummySystem.NanoTime() - prevSearchState.searchTimeNanos) / (double)(TimeUnit.SECONDS.ToNanos(1))));
                }

                try
                {
                    localShardSearcher = nodes[myNodeID].Acquire(prevSearchState.versions);
                }
                catch (SearcherExpiredException see)
                {
                    // Expected, sometimes; in a "real" app we would
                    // either forward this error to the user ("too
                    // much time has passed; please re-run your
                    // search") or sneakily just switch to newest
                    // searcher w/o telling them...
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  searcher expired during local shard searcher init: " + see);
                    }

                    priorSearches.Remove(prevSearchState);
                    continue;
                }
            }
            else
            {
                if (VERBOSE)
                {
                    DummySystem.@out.Println("\nTEST: fresh query");
                }

                // Do fresh query:
                localShardSearcher = nodes[myNodeID].Acquire();
                prevSearchState = null;
            }

            IndexReader[] subs = new IndexReader[numNodes];
            PreviousSearchState searchState = null;
            try
            {
                // Mock: now make a single reader (MultiReader) from all node
                // searchers.  In a real shard env you can't do this... we
                // do it to confirm results from the shard searcher
                // are correct:
                int docCount = 0;
                try
                {
                    for (int nodeID = 0; nodeID < numNodes; nodeID++)
                    {
                        long subVersion = localShardSearcher.nodeVersions[nodeID];
                        IndexSearcher sub = nodes[nodeID].searchers.Acquire(subVersion);
                        if (sub == null)
                        {
                            nodeID--;
                            while (nodeID >= 0)
                            {
                                subs[nodeID].DecRef();
                                subs[nodeID] = null;
                                nodeID--;
                            }

                            throw new SearcherExpiredException("nodeID=" + nodeID + " version=" + subVersion);
                        }

                        subs[nodeID] = sub.GetIndexReader();
                        docCount += subs[nodeID].MaxDoc();
                    }
                }
                catch (SearcherExpiredException see)
                {
                    // Expected
                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  searcher expired during mock reader init: " + see);
                    }

                    continue;
                }

                IndexReader mockReader = new MultiReader(subs);
                IndexSearcher mockSearcher = new IndexSearcher(mockReader);
                Query query;
                Sort sort;
                if (prevSearchState != null)
                {
                    query = prevSearchState.query;
                    sort = prevSearchState.sort;
                }
                else
                {
                    if (terms == null && docCount > minDocsToMakeTerms)
                    {
                        // TODO: try to "focus" on high freq terms sometimes too
                        // TODO: maybe also periodically reset the terms...?
                        Lucene.Index.TermsEnum termsEnum = MultiTerms.GetTerms(mockReader, "body").GetEnumerator();
                        terms = new List<BytesRef>();
                        while (termsEnum.Next() != null)
                        {
                            terms.Add(BytesRef.DeepCopyOf(termsEnum.Term()));
                        }

                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("TEST: init terms: " + terms.Count + " terms");
                        }

                        if (terms.Count == 0)
                        {
                            terms = null;
                        }
                    }

                    if (VERBOSE)
                    {
                        DummySystem.@out.Println("  maxDoc=" + mockReader.MaxDoc());
                    }

                    if (terms != null)
                    {
                        if (Random().NextBoolean())
                        {
                            query = new TermQuery(new Term("body", terms[Random().NextInt(terms.Count)]));
                        }
                        else
                        {
                            string t = terms[Random().NextInt(terms.Count)].Utf8ToString();
                            string prefix;
                            if (t.Length <= 1)
                            {
                                prefix = t;
                            }
                            else
                            {
                                prefix = t.Substring(0, TestUtil.NextInt(Random(), 1, 2));
                            }

                            query = new PrefixQuery(new Term("body", prefix));
                        }

                        if (Random().NextBoolean())
                        {
                            sort = null;
                        }
                        else
                        {
                            // TODO: sort by more than 1 field
                            int what = Random().NextInt(3);
                            if (what == 0)
                            {
                                sort = new Sort(SortField.FIELD_SCORE);
                            }
                            else if (what == 1)
                            {
                                // TODO: this sort doesn't merge
                                // correctly... it's tricky because you
                                // could have > 2.1B docs across all shards:
                                // sort = new Sort(SortField.FIELD_DOC);
                                sort = null;
                            }
                            else if (what == 2)
                            {
                                sort = new Sort(new SortField[] { new SortField("docid_intDV", SortField.Type.INT, Random().NextBoolean()) });
                            }
                            else
                            {
                                sort = new Sort(new SortField[] { new SortField("titleDV", SortField.Type.STRING, Random().NextBoolean()) });
                            }
                        }
                    }
                    else
                    {
                        query = null;
                        sort = null;
                    }
                }

                if (query != null)
                {
                    try
                    {
                        searchState = AssertSame(mockSearcher, localShardSearcher, query, sort, prevSearchState);
                    }
                    catch (SearcherExpiredException see)
                    {
                        // Expected; in a "real" app we would
                        // either forward this error to the user ("too
                        // much time has passed; please re-run your
                        // search") or sneakily just switch to newest
                        // searcher w/o telling them...
                        if (VERBOSE)
                        {
                            DummySystem.@out.Println("  searcher expired during search: " + see);
                            see.PrintStackTrace(DummySystem.@out);
                        }

                        // We can't do this in general: on a very slow
                        // computer it's possible the local searcher
                        // expires before we can finish our search:
                        // assert prevSearchState != null;
                        if (prevSearchState != null)
                        {
                            priorSearches.Remove(prevSearchState);
                        }
                    }
                }
            }
            finally
            {
                nodes[myNodeID].Release(localShardSearcher);
                foreach (IndexReader sub in subs)
                {
                    if (sub != null)
                    {
                        sub.DecRef();
                    }
                }
            }

            if (searchState != null && searchState.searchAfterLocal != null && Random().NextInt(5) == 3)
            {
                priorSearches.Add(searchState);
                if (priorSearches.Count > 200)
                {
                    Collections.Shuffle(priorSearches, Random());
                    priorSearches.SubList(100, priorSearches.Count).Clear();
                }
            }
        }

        Finish();
    }

    private PreviousSearchState AssertSame(IndexSearcher mockSearcher, NodeState.ShardIndexSearcher shardSearcher, Query q, Sort sort, PreviousSearchState state)
    {
        int numHits = TestUtil.NextInt(Random(), 1, 100);
        if (state != null && state.searchAfterLocal == null)
        {
            // In addition to what we last searched:
            numHits += state.numHitsPaged;
        }

        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST: query=" + q + " sort=" + sort + " numHits=" + numHits);
            if (state != null)
            {
                DummySystem.@out.Println("  prev: searchAfterLocal=" + state.searchAfterLocal + " searchAfterShard=" + state.searchAfterShard + " numHitsPaged=" + state.numHitsPaged);
            }
        }

        // Single (mock local) searcher:
        TopDocs hits;
        if (sort == null)
        {
            if (state != null && state.searchAfterLocal != null)
            {
                hits = mockSearcher.SearchAfter(state.searchAfterLocal, q, numHits);
            }
            else
            {
                hits = mockSearcher.Search(q, numHits);
            }
        }
        else
        {
            hits = mockSearcher.Search(q, numHits, sort);
        }

        // Shard searcher
        TopDocs shardHits;
        if (sort == null)
        {
            if (state != null && state.searchAfterShard != null)
            {
                shardHits = shardSearcher.SearchAfter(state.searchAfterShard, q, numHits);
            }
            else
            {
                shardHits = shardSearcher.Search(q, numHits);
            }
        }
        else
        {
            shardHits = shardSearcher.Search(q, numHits, sort);
        }

        int numNodes = shardSearcher.nodeVersions.Length;
        int[] @base = new int[numNodes];
        IList<IndexReaderContext> subs = mockSearcher.GetTopReaderContext().Children();
        AssertEquals(numNodes, subs.Count);
        for (int nodeID = 0; nodeID < numNodes; nodeID++)
        {
            @base[nodeID] = subs[nodeID].docBaseInParent;
        }

        if (VERBOSE)
        {
            /*
             for(int shardID=0;shardID<shardSearchers.length;shardID++) {
             System.out.println("  shard=" + shardID + " maxDoc=" + shardSearchers[shardID].searcher.getIndexReader().maxDoc());
             }
             */
            DummySystem.@out.Println("  single searcher: " + hits.totalHits.value);
            for (int i = 0; i < hits.scoreDocs.Length; i++)
            {
                ScoreDoc sd = hits.scoreDocs[i];
                DummySystem.@out.Println("    doc=" + sd.doc + " score=" + sd.score);
            }

            DummySystem.@out.Println("  shard searcher: " + shardHits.totalHits.value);
            for (int i = 0; i < shardHits.scoreDocs.Length; i++)
            {
                ScoreDoc sd = shardHits.scoreDocs[i];
                DummySystem.@out.Println("    doc=" + sd.doc + " (rebased: " + (sd.doc + @base[sd.shardIndex]) + ") score=" + sd.score + " shard=" + sd.shardIndex);
            }
        }

        int numHitsPaged = hits.scoreDocs.Length;
        if (state != null && state.searchAfterLocal != null)
        {
            numHitsPaged += state.numHitsPaged;
        }

        bool moreHits;
        ScoreDoc bottomHit;
        ScoreDoc bottomHitShards;
        if (numHitsPaged < hits.totalHits.value)
        {
            // More hits to page through
            moreHits = true;
            if (sort == null)
            {
                bottomHit = hits.scoreDocs[hits.scoreDocs.Length - 1];
                ScoreDoc sd = shardHits.scoreDocs[shardHits.scoreDocs.Length - 1];
                // Must copy because below we rebase:
                bottomHitShards = new ScoreDoc(sd.doc, sd.score, sd.shardIndex);
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  save bottomHit=" + bottomHit);
                }
            }
            else
            {
                bottomHit = null;
                bottomHitShards = null;
            }
        }
        else
        {
            AssertEquals(hits.totalHits.value, numHitsPaged);
            bottomHit = null;
            bottomHitShards = null;
            moreHits = false;
        }

        // Must rebase so assertEquals passes:
        for (int hitID = 0; hitID < shardHits.scoreDocs.Length; hitID++)
        {
            ScoreDoc sd = shardHits.scoreDocs[hitID];
            sd.doc += @base[sd.shardIndex];
        }

        TestUtil.AssertConsistent(hits, shardHits);
        if (moreHits)
        {
            // Return a continuation:
            return new PreviousSearchState(q, sort, bottomHit, bottomHitShards, shardSearcher.nodeVersions, numHitsPaged);
        }
        else
        {
            return null;
        }
    }
}