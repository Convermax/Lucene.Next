using Lucene.Index;
using Lucene.Internal.Hppc;
using static Lucene.Misc.Search.DiversifiedTopDocsCollector;
using Lucene.Search;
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
using Nito.Collections;

namespace Lucene.Misc.Search;
public abstract class DiversifiedTopDocsCollector : TopDocsCollector<ScoreDocKey>
{
    /// <summary>
    /// An internal PQ with remove(element) operation implemented using a linear scan of the heap.
    /// </summary>
    private sealed class PriorityQueueWithSlowRemove : PriorityQueue<ScoreDocKey>
    {
        public PriorityQueueWithSlowRemove(int maxSize, PriorityQueue.LessThan<ScoreDocKey> lessThan) : base(maxSize, lessThan)
        {
        }

        /// <summary>
        /// Removes an existing element currently stored in the PriorityQueue. Cost is linear with the
        /// size of the queue. Elements are compared by reference (not equality).
        /// </summary>
        internal bool Remove(ScoreDocKey element)
        {
            var heap = base.GetHeapArray();
            for (int i = 1; i <= size; i++)
            {
                if (heap[i] == element)
                {
                    heap[i] = heap[size];
                    // permit GC of objects
                    heap[size] = null;
                    size--;
                    if (i <= size)
                    {
                        if (!UpHeap(i))
                        {
                            DownHeap(i);
                        }
                    }

                    return true;
                }
            }

            return false;
        }
    }

    internal ScoreDocKey spare;
    private readonly PriorityQueueWithSlowRemove globalQueue;
    private readonly int numHits;
    private readonly LongObjectHashMap<PriorityQueue<ScoreDocKey>> perKeyQueues;
    protected int maxNumPerKey;
    private readonly Deque<PriorityQueue<ScoreDocKey>> sparePerKeyQueues = new Deque<PriorityQueue<ScoreDocKey>>();
    public DiversifiedTopDocsCollector(int numHits, int maxHitsPerKey) : base(new PriorityQueueWithSlowRemove(numHits, ((a, b) => KEY_COMPARATOR.Compare(a, b) < 0)))
    {
        this.globalQueue = (PriorityQueueWithSlowRemove)(pq);
        this.perKeyQueues = new LongObjectHashMap<PriorityQueue<ScoreDocKey>>();
        this.numHits = numHits;
        this.maxNumPerKey = maxHitsPerKey;
    }

    /// <summary>
    /// Get a source of values used for grouping keys
    /// </summary>
    protected abstract NumericDocValues GetKeys(LeafReaderContext context);
    public override ScoreMode ScoreMode()
    {
        return Lucene.Search.ScoreMode.COMPLETE;
    }

    protected override TopDocs NewTopDocs(ScoreDoc[] results, int start)
    {
        if (results == null)
        {
            return EMPTY_TOPDOCS;
        }

        return new TopDocs(new TotalHits(totalHits, TotalHits.Relation.EQUAL_TO), results);
    }

    protected virtual ScoreDocKey Insert(ScoreDocKey addition, int docBase, NumericDocValues keys)
    {
        if (globalQueue.Count() >= numHits && KEY_COMPARATOR.Compare(addition, globalQueue.Top()) < 0)
        {
            // Queue is full and proposed addition is not a globally
            // competitive score
            return addition;
        }

        // The addition stands a chance of being entered - check the
        // key-specific restrictions.
        // We delay fetching the key until we are certain the score is globally
        // competitive. We need to adjust the ScoreDoc's global doc value to be
        // a leaf reader value when looking up keys
        int leafDocID = addition.doc - docBase;
        long value;
        if (keys.AdvanceExact(leafDocID))
        {
            value = keys.LongValue();
        }
        else
        {
            value = 0;
        }

        addition.key = value;
        // For this to work the choice of key class needs to implement
        // hashcode and equals.
        PriorityQueue<ScoreDocKey> thisKeyQ = perKeyQueues[addition.key];
        if (thisKeyQ == null)
        {
            if (sparePerKeyQueues.IsEmpty())
            {
                thisKeyQ = PriorityQueue.UsingComparator(maxNumPerKey, KEY_COMPARATOR);
            }
            else
            {
                thisKeyQ = sparePerKeyQueues.Pop();
            }

            perKeyQueues.Put(addition.key, thisKeyQ);
        }

        ScoreDocKey perKeyOverflow = thisKeyQ.InsertWithOverflow(addition);
        if (perKeyOverflow == addition)
        {
            // This key group has reached capacity and our proposed addition
            // was not competitive in the group - do not insert into the
            // main PQ or the key will be overly-populated in final results.
            return addition;
        }

        if (perKeyOverflow == null)
        {
            // This proposed addition is also locally competitive within the
            // key group - make a global entry and return
            ScoreDocKey globalOverflow = globalQueue.InsertWithOverflow(addition);
            PerKeyGroupRemove(globalOverflow);
            return globalOverflow;
        }

        // For the given key, we have reached max capacity but the new addition
        // is better than a prior entry that still exists in the global results
        // - request the weaker-scoring entry to be removed from the global
        // queue.
        globalQueue.Remove(perKeyOverflow);
        // Add the locally-competitive addition into the globally queue
        globalQueue.Add(addition);
        return perKeyOverflow;
    }

    private void PerKeyGroupRemove(ScoreDocKey globalOverflow)
    {
        if (globalOverflow == null)
        {
            return;
        }

        PriorityQueue<ScoreDocKey> q = perKeyQueues[globalOverflow.key];
        ScoreDocKey perKeyLowest = q.Pop();
        // The least globally-competitive item should also always be the least
        // key-local item
        if (Asserts.Enabled && !((globalOverflow == perKeyLowest)))
            throw new InvalidOperationException("(globalOverflow==perKeyLowest)");
        if (q.Count() == 0)
        {
            perKeyQueues.Remove(globalOverflow.key);
            sparePerKeyQueues.Push(q);
        }
    }

    public override LeafCollector GetLeafCollector(LeafReaderContext context)
    {
        int @base = context.docBase;
        NumericDocValues keySource = GetKeys(context);
        return new AnonymousLeafCollector(this, @base, keySource);
    }

    private sealed class AnonymousLeafCollector : LeafCollector
    {
        internal Scorable scorer;
        public void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public void Collect(int doc)
        {
            float score = scorer.Score();
            // This collector cannot handle NaN
            if (Asserts.Enabled && !(!float.IsNaN(score)))
                throw new InvalidOperationException("!Float.IsNaN(score)");
            this.pclass.totalHits++;
            doc += @base;
            if (this.pclass.spare == null)
            {
                this.pclass.spare = new ScoreDocKey(doc, score);
            }
            else
            {
                this.pclass.spare.doc = doc;
                this.pclass.spare.score = score;
            }

            this.pclass.spare = this.pclass.Insert(this.pclass.spare, @base, keySource);
        }

        private readonly DiversifiedTopDocsCollector pclass;
        private readonly int @base;
        private readonly NumericDocValues keySource;
        public AnonymousLeafCollector(DiversifiedTopDocsCollector pclass, int @base, NumericDocValues keySource)
        {
            this.pclass = pclass;
            this.@base = @base;
            this.keySource = keySource;
        }
    }

    private static readonly IComparer<ScoreDocKey> KEY_COMPARATOR = FloatComparator.Comparing<ScoreDocKey>(((sd) => sd.score)).ThenComparing(Comparator.Comparing<ScoreDocKey, int>(((sd) => sd.doc), Comparator.ReverseOrder<int>()));
    //
    /// <summary>
    /// An extension to ScoreDoc that includes a key used for grouping purposes
    /// </summary>
    public class ScoreDocKey : ScoreDoc
    {
        internal long key;
        public ScoreDocKey(int doc, float score) : base(doc, score)
        {
        }

        public virtual long GetKey()
        {
            return key;
        }

        public override string ToString()
        {
            return "key:" + key + " doc=" + doc + " s=" + score;
        }
    }
}
