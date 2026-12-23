using Lucene.Index;
using Lucene.Queryparser.Surround.Parser;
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

namespace Lucene.Queryparser.Surround.Query;
public class BooleanQueryTestFacade
{
    internal string queryText;
    internal readonly int[] expectedDocNrs;
    internal SingleFieldTestDb dBase;
    internal string fieldName;
    internal DummyAssert testCase;
    internal BasicQueryFactory qf;
    internal bool verbose = true;
    public BooleanQueryTestFacade(string queryText, int[] expectedDocNrs, SingleFieldTestDb dBase, string fieldName, DummyAssert testCase, BasicQueryFactory qf)
    {
        this.queryText = queryText;
        this.expectedDocNrs = expectedDocNrs;
        this.dBase = dBase;
        this.fieldName = fieldName;
        this.testCase = testCase;
        this.qf = qf;
    }

    public virtual void SetVerbose(bool verbose)
    {
        this.verbose = verbose;
    }

    internal class TestCollector : SimpleCollector
    {
        internal int totalMatched;
        internal bool[] encountered;
        private Scorable scorer = null;
        private int docBase = 0;
        internal TestCollector(BooleanQueryTestFacade pclass)
        {
            this.pclass = pclass;
            totalMatched = 0;
            encountered = new bool[this.pclass.expectedDocNrs.Length];
        }

        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            docBase = context.docBase;
        }

        public override void Collect(int docNr)
        {
            float score = scorer.Score();
            docNr += docBase;
            /* System.out.println(docNr + " '" + dBase.getDocs()[docNr] + "': " + score); */
            DummyAssert.AssertTrue(this.pclass.queryText + ": positive score", score > 0.0);
            DummyAssert.AssertTrue(this.pclass.queryText + ": too many hits", totalMatched < this.pclass.expectedDocNrs.Length);
            int i;
            for (i = 0; i < this.pclass.expectedDocNrs.Length; i++)
            {
                if ((!encountered[i]) && (this.pclass.expectedDocNrs[i] == docNr))
                {
                    encountered[i] = true;
                    break;
                }
            }

            if (i == this.pclass.expectedDocNrs.Length)
            {
                DummyAssert.AssertTrue(this.pclass.queryText + ": doc nr for hit not expected: " + docNr, false);
            }

            totalMatched++;
        }

        public override ScoreMode ScoreMode()
        {
            return Search.ScoreMode.COMPLETE;
        }

        internal virtual void CheckNrHits()
        {
            DummyAssert.AssertEquals(this.pclass.queryText + ": nr of hits", this.pclass.expectedDocNrs.Length, totalMatched);
        }

        private readonly BooleanQueryTestFacade pclass;
    }

    public virtual void DoTest()
    {
        if (verbose)
        {
            DummySystem.@out.Println();
            DummySystem.@out.Println("Query: " + queryText);
        }

        SrndQuery lq = QueryParser.Parse(queryText);
        Search.Query query = lq.MakeLuceneQueryField(fieldName, qf);
        SetOnce<TestCollector> collector = new SetOnce<TestCollector>();
        using (IndexReader reader = DirectoryReader.Open(dBase.GetDb()))
        {
            IndexSearcher searcher = new IndexSearcher(reader);
            searcher.Search(query, new AnonymousCollectorManager(this, collector));
        }

        collector.TryGet(out TestCollector c);
        c.CheckNrHits();
    }

    private sealed class AnonymousCollectorManager(BooleanQueryTestFacade outer, SetOnce<TestCollector> collector) : CollectorManager<Collector, DummyVoid>
    {
        public Collector NewCollector()
        {
            TestCollector c = new TestCollector(outer);
            collector.Set(c);
            return c;
        }

        public DummyVoid Reduce(ICollection<Collector> collectors)
        {
            return null;
        }
    }
}