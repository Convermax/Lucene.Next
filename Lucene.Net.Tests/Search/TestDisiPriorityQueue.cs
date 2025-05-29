using Org.Apache.Lucene.Index;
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
public class TestDisiPriorityQueue : LuceneTestCase
{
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

        DisiPriorityQueue pq = new DisiPriorityQueue(size);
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
            DummyArrays.Sort(all, Comparator.ComparingInt(((w) => w.doc)));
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
        return new DisiWrapper(s);
    }

    private static DocIdSetIterator RandomDisi(Random r)
    {
        int maxSize = r.NextInt(50);
        OfInt randomInts = r.Ints(maxSize, 0, DocIdSetIterator.NO_MORE_DOCS - 1).Sorted().Distinct().GetEnumerator();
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
            if (randomInts.HasNext())
            {
                return doc = randomInts.NextInt();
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

        private readonly OfInt randomInts;
        private readonly int maxSize;
        public AnonymousDocIdSetIterator(OfInt randomInts, int maxSize)
        {
            this.randomInts = randomInts;
            this.maxSize = maxSize;
        }
    }

    private class DummyQuery : Query
    {
        private static int COUNTER = 0;
        private readonly int id;
        private readonly DocIdSetIterator disi;
        internal DummyQuery(DocIdSetIterator disi)
        {
            id = COUNTER++;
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

            private readonly Org.Apache.Lucene.Search.Query query;
            private readonly float boost;
            private readonly DummyQuery pclass;
            private readonly ScoreMode scoreMode;
            public AnonymousConstantScoreWeight(Org.Apache.Lucene.Search.Query query, float boost, DummyQuery pclass, ScoreMode scoreMode) : base(query, boost)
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

        public override bool Equals(object other)
        {
            return SameClassAs(other) && id == ((DummyQuery)(other)).id;
        }

        public override int GetHashCode()
        {
            return id;
        }
    }
}
