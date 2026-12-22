using Lucene.Index;
using Lucene.Tests.Util;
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
public class TestDisiPriorityQueue : LuceneTestCase
{
    public virtual void TestDisiPriorityQueue2()
    {
        Random r = Random();
        DisiWrapper w1 = Wrapper(RandomDisi(r));
        DisiWrapper w2 = Wrapper(RandomDisi(r));
        DisiWrapper w3 = Wrapper(RandomDisi(r));
        DisiPriorityQueue pq = DisiPriorityQueue.OfMaxSize(2);
        w1.doc = 1;
        w2.doc = 0;
        AssertNull(pq.Top());
        AssertEquals(0, pq.Size());
        AssertSame(w1, pq.Add(w1));
        AssertSame(w1, pq.Top());
        AssertEquals(1, pq.Size());
        AssertSame(w2, pq.Add(w2));
        AssertSame(w2, pq.Top());
        AssertEquals(2, pq.Size());
        ExpectThrows(typeof(InvalidOperationException), (() => pq.Add(w3)));
        w2.doc = 1;
        AssertSame(w2, pq.UpdateTop());
        DisiWrapper topList = pq.TopList();
        AssertSame(w1, topList);
        AssertSame(w2, topList.next);
        AssertNull(topList.next.next);
        w2.doc = 2;
        AssertSame(w1, pq.UpdateTop());
        topList = pq.TopList();
        AssertSame(w1, topList);
        AssertNull(topList.next);
        AssertSame(w1, pq.Pop());
        AssertSame(w2, pq.Top());
    }

    public virtual void TestRandom()
    {
        Random r = Random();
        int size = r.NextInt(1, TEST_NIGHTLY ? 1000 : 10);
        DisiWrapper[] all = new DisiWrapper[size];
        for (int i = 0; i < size; i++)
        {
            DocIdSetIterator it = RandomDisi(r);
            DisiWrapper w = Wrapper(it);
            all[i] = w;
        }

        DisiPriorityQueue pq = DisiPriorityQueue.OfMaxSize(size);
        if (r.NextBoolean())
        {
            foreach (DisiWrapper w in all)
            {
                pq.Add(w);
            }
        }
        else
        {
            if (r.NextInt(10) < 2 && size > 1)
            {
                int len = Random().NextInt(1, size);
                for (int i = 0; i < len; i++)
                {
                    pq.Add(all[i]);
                }

                pq.AddAll(all, len, size - len);
            }
            else
            {
                pq.AddAll(all, 0, size);
            }
        }

        while (pq.Count() > 0)
        {
            DummyArrays.Sort(all, Comparator.ComparingInt<DisiWrapper>(((w) => w.doc)));
            DisiWrapper top = pq.Top();
            AssertEquals(all[0].doc, top.doc);
            top.doc = top.iterator.NextDoc();
            if (top.doc == DocIdSetIterator.NO_MORE_DOCS)
            {
                pq.Pop();
            }
            else
            {
                pq.UpdateTop();
            }
        }
    }

    private static DisiWrapper Wrapper(DocIdSetIterator iterator)
    {
        Query q = new DummyQuery(iterator);
        Scorer s = q.CreateWeight(null, ScoreMode.COMPLETE_NO_SCORES, 1.0F).Scorer(null);
        return new DisiWrapper(s, Random().NextBoolean());
    }

    private static DocIdSetIterator RandomDisi(Random r)
    {
        int maxSize = r.NextInt(50);
        IEnumerator<int> randomInts = r.Ints(maxSize, 0, DocIdSetIterator.NO_MORE_DOCS - 1).Sorted().Distinct().GetEnumerator();
        return new AnonymousDocIdSetIterator(randomInts, maxSize);
    }

    private sealed class AnonymousDocIdSetIterator : DocIdSetIterator
    {
        private int doc = -1;
        public override int DocID()
        {
            return doc;
        }

        public override int NextDoc()
        {
            if (randomInts.MoveNext())
            {
                return doc = randomInts.Current;
            }
            else
            {
                return doc = DocIdSetIterator.NO_MORE_DOCS;
            }
        }

        public override int Advance(int target)
        {
            while (doc < target)
            {
                NextDoc();
            }

            return doc;
        }

        public override long Cost()
        {
            return maxSize;
        }

        private readonly IEnumerator<int> randomInts;
        private readonly int maxSize;
        public AnonymousDocIdSetIterator(IEnumerator<int> randomInts, int maxSize)
        {
            this.randomInts = randomInts;
            this.maxSize = maxSize;
        }
    }

    private class DummyQuery : Query
    {
        private static readonly AnonymousIntSupplier COUNTER = new AnonymousIntSupplier();
        private sealed class AnonymousIntSupplier : IntSupplier
        {
            internal int counter = 0;
            public int GetAsInt()
            {
                return counter++;
            }
        }

        private readonly int id;
        private readonly DocIdSetIterator disi;
        internal DummyQuery(DocIdSetIterator disi)
        {
            id = COUNTER.GetAsInt();
            this.disi = disi;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousConstantScoreWeight(this, boost, this, scoreMode);
        }

        private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
        {
            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                var scorer = new ConstantScoreScorer(Score(), scoreMode, this.pclass.disi);
                return new DefaultScorerSupplier(scorer);
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return true;
            }

            private readonly Lucene.Search.Query query;
            private readonly float boost;
            private readonly DummyQuery pclass;
            private readonly ScoreMode scoreMode;
            public AnonymousConstantScoreWeight(Lucene.Search.Query query, float boost, DummyQuery pclass, ScoreMode scoreMode) : base(query, boost)
            {
                this.boost = boost;
                this.pclass = pclass;
                this.scoreMode = scoreMode;
            }
        }

        public override string ToString(string field)
        {
            return "DummyQuery (" + id + ")";
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override bool Equals(Query other)
        {
            return SameClassAs(other) && id == ((DummyQuery)(other)).id;
        }

        public override int GetHashCode()
        {
            return id;
        }
    }
}
