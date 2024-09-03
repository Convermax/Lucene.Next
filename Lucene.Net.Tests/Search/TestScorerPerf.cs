using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Search;
public class TestScorerPerf : LuceneTestCase
{
    // set to false when doing performance testing
    private readonly bool validate = true;
    public virtual void CreateRandomTerms(int nDocs, int nTerms, double power, Org.Apache.Lucene.Store.Directory dir)
    {
        int[] freq = new int[nTerms];
        Term[] terms = new Term[nTerms];
        for (int i = 0; i < nTerms; i++)
        {
            // make first terms less frequent
            int f = (nTerms + 1) - i;
            freq[i] = (int)(Math.Ceil(Math.Pow(f, power)));
            terms[i] = new Term("f", Character.ToString((char)(('A' + i))));
        }

        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetOpenMode(OpenMode.CREATE));
        for (int i = 0; i < nDocs; i++)
        {
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            for (int j = 0; j < nTerms; j++)
            {
                if (Random().NextInt(freq[j]) == 0)
                {
                    d.Add(NewStringField("f", terms[j].Text(), Field.Store.NO));
                }
            }

            iw.AddDocument(d);
        }

        iw.ForceMerge(1);
        iw.Dispose();
    }

    public virtual FixedBitSet RandBitSet(int sz, int numBitsToSet)
    {
        FixedBitSet set = new FixedBitSet(sz);
        for (int i = 0; i < numBitsToSet; i++)
        {
            set.Set(Random().NextInt(sz));
        }

        return set;
    }

    public virtual FixedBitSet[] RandBitSets(int numSets, int setSize)
    {
        FixedBitSet[] sets = new FixedBitSet[numSets];
        for (int i = 0; i < sets.Length; i++)
        {
            sets[i] = RandBitSet(setSize, Random().NextInt(setSize));
        }

        return sets;
    }

    private sealed class CountingHitCollectorManager : CollectorManager<CountingHitCollector, CountingHitCollector>
    {
        private readonly bool validate;
        private readonly FixedBitSet result;
        internal CountingHitCollectorManager(bool validate, FixedBitSet result)
        {
            this.validate = validate;
            this.result = result;
        }

        public CountingHitCollector NewCollector()
        {
            return validate ? new MatchingHitCollector(result) : new CountingHitCollector();
        }

        public CountingHitCollector Reduce(Collection<CountingHitCollector> collectors)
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

    public class CountingHitCollector : SimpleCollector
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

        public virtual int GetSum()
        {
            return sum;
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

    public class MatchingHitCollector : CountingHitCollector
    {
        internal FixedBitSet answer;
        internal int pos = -1;
        public MatchingHitCollector(FixedBitSet answer)
        {
            this.answer = answer;
        }

        public virtual void Collect(int doc, float score)
        {
            pos = answer.NextSetBit(pos + 1);
            if (pos != doc + docBase)
            {
                throw new Exception("Expected doc " + pos + " but got " + (doc + docBase));
            }

            base.Collect(doc);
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

    internal virtual FixedBitSet AddClause(FixedBitSet[] sets, BooleanQuery.Builder bq, FixedBitSet result)
    {
        FixedBitSet rnd = sets[Random().NextInt(sets.Length)];
        Query q = new BitSetQuery(rnd);
        bq.Add(q, BooleanClause.Occur.MUST);
        if (validate)
        {
            if (result == null)
                result = rnd.Clone();
            else
                result.And(rnd);
        }

        return result;
    }

    public virtual int DoConjunctions(IndexSearcher s, FixedBitSet[] sets, int iter, int maxClauses)
    {
        int ret = 0;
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

            CountingHitCollector hc = s.Search(bq.Build(), new CountingHitCollectorManager(validate, result));
            ret += hc.GetSum();
            if (validate)
                AssertEquals(result.Cardinality(), hc.GetCount());
        }

        return ret;
    }

    public virtual int DoNestedConjunctions(IndexSearcher s, FixedBitSet[] sets, int iter, int maxOuterClauses, int maxClauses)
    {
        int ret = 0;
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

            CountingHitCollector hc = s.Search(oq.Build(), new CountingHitCollectorManager(validate, result));
            nMatches += hc.GetCount();
            ret += hc.GetSum();
            if (validate)
                AssertEquals(result.Cardinality(), hc.GetCount());
        }

        if (VERBOSE)
            Console.WriteLine("Average number of matches=" + (nMatches / iter));
        return ret;
    }

    public virtual int DoTermConjunctions(Term[] terms, IndexSearcher s, int termsInIndex, int maxClauses, int iter)
    {
        int ret = 0;
        long nMatches = 0;
        for (int i = 0; i < iter; i++)
        {
            // min 2 clauses
            int nClauses = Random().NextInt(maxClauses - 1) + 2;
            BooleanQuery.Builder bq = new BooleanQuery.Builder();
            Org.Apache.Lucene.Util.BitSet termflag = new Org.Apache.Lucene.Util.BitSet(termsInIndex);
            for (int j = 0; j < nClauses; j++)
            {
                int tnum;
                // don't pick same clause twice
                tnum = Random().NextInt(termsInIndex);
                if (termflag[tnum])
                    tnum = termflag.NextClearBit(tnum);
                if (tnum < 0 || tnum >= termsInIndex)
                    tnum = termflag.NextClearBit(0);
                termflag.Set(tnum);
                Query tq = new TermQuery(terms[tnum]);
                bq.Add(tq, BooleanClause.Occur.MUST);
            }

            CountingHitCollector hc = s.Search(bq.Build(), new CountingHitCollectorManager(false, null));
            nMatches += hc.GetCount();
            ret += hc.GetSum();
        }

        if (VERBOSE)
            Console.WriteLine("Average number of matches=" + (nMatches / iter));
        return ret;
    }

    public virtual int DoNestedTermConjunctions(IndexSearcher s, Term[] terms, int termsInIndex, int maxOuterClauses, int maxClauses, int iter)
    {
        int ret = 0;
        long nMatches = 0;
        for (int i = 0; i < iter; i++)
        {
            int oClauses = Random().NextInt(maxOuterClauses - 1) + 2;
            BooleanQuery.Builder oq = new BooleanQuery.Builder();
            for (int o = 0; o < oClauses; o++)
            {
                // min 2 clauses
                int nClauses = Random().NextInt(maxClauses - 1) + 2;
                BooleanQuery.Builder bq = new BooleanQuery.Builder();
                Org.Apache.Lucene.Util.BitSet termflag = new Org.Apache.Lucene.Util.BitSet(termsInIndex);
                for (int j = 0; j < nClauses; j++)
                {
                    int tnum;
                    // don't pick same clause twice
                    tnum = Random().NextInt(termsInIndex);
                    if (termflag[tnum])
                        tnum = termflag.NextClearBit(tnum);
                    if (tnum < 0 || tnum >= 25)
                        tnum = termflag.NextClearBit(0);
                    termflag.Set(tnum);
                    Query tq = new TermQuery(terms[tnum]);
                    bq.Add(tq, BooleanClause.Occur.MUST);
                }

                oq.Add(bq.Build(), BooleanClause.Occur.MUST);
            }

            CountingHitCollector hc = s.Search(oq.Build(), new CountingHitCollectorManager(false, null));
            nMatches += hc.GetCount();
            ret += hc.GetSum();
        }

        if (VERBOSE)
            Console.WriteLine("Average number of matches=" + (nMatches / iter));
        return ret;
    }

    public virtual int DoSloppyPhrase(IndexSearcher s, int termsInIndex, int maxClauses, int iter)
    {
        int ret = 0;
        for (int i = 0; i < iter; i++)
        {
            // min 2 clauses
            int nClauses = Random().NextInt(maxClauses - 1) + 2;
            PhraseQuery.Builder builder = new PhraseQuery.Builder();
            for (int j = 0; j < nClauses; j++)
            {
                int tnum = Random().NextInt(termsInIndex);
                builder.Add(new Term("f", Character.ToString((char)((tnum + 'A')))));
            }

            // slop could be random too
            builder.SetSlop(termsInIndex);
            PhraseQuery q = builder.Build();
            CountingHitCollector hc = s.Search(q, new CountingHitCollectorManager(false, null));
            ret += hc.GetSum();
        }

        return ret;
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