using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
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
public class TestScorerPerf : LuceneTestCase
{
    // set to false when doing performance testing
    private readonly bool validate = true;
    private static FixedBitSet RandBitSet(int sz, int numBitsToSet)
    {
        FixedBitSet set = new FixedBitSet(sz);
        for (int i = 0; i < numBitsToSet; i++)
        {
            set.Set(Random().NextInt(sz));
        }

        return set;
    }

    private static FixedBitSet[] RandBitSets(int numSets, int setSize)
    {
        FixedBitSet[] sets = new FixedBitSet[numSets];
        for (int i = 0; i < sets.Length; i++)
        {
            sets[i] = RandBitSet(setSize, Random().NextInt(setSize));
        }

        return sets;
    }

    private record CountingHitCollectorManager() : CollectorManager<CountingHitCollector, CountingHitCollector>
    {
        public virtual CountingHitCollector NewCollector()
        {
            return new CountingHitCollector();
        }

        public virtual CountingHitCollector Reduce(Collection<CountingHitCollector> collectors)
        {
            CountingHitCollector result = new CountingHitCollector();
            foreach (CountingHitCollector collector in collectors)
            {
                result.count += collector.count;
                result.sum += collector.sum;
            }

            return result;
        }
    }

    private class CountingHitCollector : SimpleCollector
    {
        internal int count = 0;
        internal int sum = 0;
        protected int docBase = 0;
        public override void Collect(int doc)
        {
            count++;
            // use it to avoid any possibility of being eliminated by hotspot
            sum += docBase + doc;
        }

        public virtual int GetCount()
        {
            return count;
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            docBase = context.docBase;
        }

        public override ScoreMode ScoreMode()
        {
            return ScoreMode.COMPLETE_NO_SCORES;
        }
    }

    private class BitSetQuery : Query
    {
        private readonly FixedBitSet docs;
        internal BitSetQuery(FixedBitSet docs)
        {
            this.docs = docs;
        }

        public override Weight CreateWeight(IndexSearcher searcher, ScoreMode scoreMode, float boost)
        {
            return new AnonymousConstantScoreWeight(this, boost, this, scoreMode);
        }

        private sealed class AnonymousConstantScoreWeight : ConstantScoreWeight
        {
            public override ScorerSupplier ScorerSupplier(LeafReaderContext context)
            {
                var scorer = new ConstantScoreScorer(Score(), scoreMode, new BitSetIterator(this.pclass.docs, this.pclass.docs.ApproximateCardinality()));
                return new DefaultScorerSupplier(scorer);
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return false;
            }

            private readonly Org.Apache.Lucene.Search.Query query;
            private readonly float boost;
            private readonly BitSetQuery pclass;
            private readonly ScoreMode scoreMode;
            public AnonymousConstantScoreWeight(Org.Apache.Lucene.Search.Query query, float boost, BitSetQuery pclass, ScoreMode scoreMode) : base(query, boost)
            {
                this.boost = boost;
                this.pclass = pclass;
                this.scoreMode = scoreMode;
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override string ToString(string field)
        {
            return "randomBitSetFilter";
        }

        public override bool Equals(object other)
        {
            return SameClassAs(other) && docs.Equals(((BitSetQuery)(other)).docs);
        }

        public override int GetHashCode()
        {
            return 31 * ClassHash() + docs.GetHashCode();
        }
    }

    private FixedBitSet AddClause(FixedBitSet[] sets, BooleanQuery.Builder bq, FixedBitSet result)
    {
        FixedBitSet rnd = sets[Random().NextInt(sets.Length)];
        Query q = new BitSetQuery(rnd);
        bq.Add(q, BooleanClause.Occur.MUST);
        if (validate)
        {
            if (result == null)
            {
                result = rnd.Clone();
            }
            else
            {
                result.And(rnd);
            }
        }

        return result;
    }

    private void DoConjunctions(IndexSearcher s, FixedBitSet[] sets, int iter, int maxClauses)
    {
        for (int i = 0; i < iter; i++)
        {
            // min 2 clauses
            int nClauses = Random().NextInt(maxClauses - 1) + 2;
            BooleanQuery.Builder bq = new BooleanQuery.Builder();
            FixedBitSet result = null;
            for (int j = 0; j < nClauses; j++)
            {
                result = AddClause(sets, bq, result);
            }

            CountingHitCollector hc = s.Search(bq.Build(), new CountingHitCollectorManager());
            if (validate)
            {
                AssertEquals(result.Cardinality(), hc.GetCount());
            }
        }
    }

    private void DoNestedConjunctions(IndexSearcher s, FixedBitSet[] sets, int iter, int maxOuterClauses, int maxClauses)
    {
        long nMatches = 0;
        for (int i = 0; i < iter; i++)
        {
            int oClauses = Random().NextInt(maxOuterClauses - 1) + 2;
            BooleanQuery.Builder oq = new BooleanQuery.Builder();
            FixedBitSet result = null;
            for (int o = 0; o < oClauses; o++)
            {
                // min 2 clauses
                int nClauses = Random().NextInt(maxClauses - 1) + 2;
                BooleanQuery.Builder bq = new BooleanQuery.Builder();
                for (int j = 0; j < nClauses; j++)
                {
                    result = AddClause(sets, bq, result);
                }

                oq.Add(bq.Build(), BooleanClause.Occur.MUST);
            }

            CountingHitCollector hc = s.Search(oq.Build(), new CountingHitCollectorManager());
            nMatches += hc.GetCount();
            if (validate)
            {
                AssertEquals(result.Cardinality(), hc.GetCount());
            }
        }

        if (VERBOSE)
        {
            System.@out.Println("Average number of matches=" + (nMatches / iter));
        }
    }

    public virtual void TestConjunctions()
    {
        // test many small sets... the bugs will be found on boundary conditions
        using (Org.Apache.Lucene.Store.Directory d = NewDirectory())
        {
            Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(d, NewIndexWriterConfig(new MockAnalyzer(Random())));
            iw.AddDocument(new Org.Apache.Lucene.Document.Document());
            iw.Dispose();
            using (Org.Apache.Lucene.Index.DirectoryReader r = DirectoryReader.Open(d))
            {
                IndexSearcher s = NewSearcher(r);
                s.SetQueryCache(null);
                FixedBitSet[] sets = RandBitSets(AtLeast(1000), AtLeast(10));
                int iterations = TEST_NIGHTLY ? AtLeast(10000) : AtLeast(500);
                DoConjunctions(s, sets, iterations, AtLeast(5));
                DoNestedConjunctions(s, sets, iterations, AtLeast(3), AtLeast(3));
            }
        }
    }
}