using Lucene.Document;
using static Lucene.Document.Field;
using Lucene.Index;
using static Lucene.Search.BooleanClause;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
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
using static Lucene.Search.BooleanClause.Occur;

namespace Lucene.Search;
public class TestBooleanQuery : LuceneTestCase
{
    public virtual void TestEquality()
    {
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(new TermQuery(new Term("field", "value1")), BooleanClause.Occur.SHOULD);
        bq1.Add(new TermQuery(new Term("field", "value2")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder nested1 = new BooleanQuery.Builder();
        nested1.Add(new TermQuery(new Term("field", "nestedvalue1")), BooleanClause.Occur.SHOULD);
        nested1.Add(new TermQuery(new Term("field", "nestedvalue2")), BooleanClause.Occur.SHOULD);
        bq1.Add(nested1.Build(), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(new TermQuery(new Term("field", "value1")), BooleanClause.Occur.SHOULD);
        bq2.Add(new TermQuery(new Term("field", "value2")), BooleanClause.Occur.SHOULD);
        BooleanQuery.Builder nested2 = new BooleanQuery.Builder();
        nested2.Add(new TermQuery(new Term("field", "nestedvalue1")), BooleanClause.Occur.SHOULD);
        nested2.Add(new TermQuery(new Term("field", "nestedvalue2")), BooleanClause.Occur.SHOULD);
        bq2.Add(nested2.Build(), BooleanClause.Occur.SHOULD);
        AssertEquals(bq1.Build(), bq2.Build());
    }

    public virtual void TestEqualityDoesNotDependOnOrder()
    {
        TermQuery[] queries = new TermQuery[]
        {
            new TermQuery(new Term("foo", "bar")),
            new TermQuery(new Term("foo", "baz"))
        };
        for (int iter = 0; iter < 10; ++iter)
        {
            IList<BooleanClause> clauses = new List<BooleanClause>();
            int numClauses = Random().NextInt(20);
            for (int i = 0; i < numClauses; ++i)
            {
                Query query = RandomPicks.RandomFrom(Random(), queries);
                if (Random().NextBoolean())
                {
                    query = new BoostQuery(query, Random().NextFloat());
                }

                Lucene.Search.BooleanClause.Occur occur = RandomPicks.RandomFrom(Random(), Enum.GetValues<Occur>());
                clauses.Add(new BooleanClause(query, occur));
            }

            int minShouldMatch = Random().NextInt(5);
            BooleanQuery.Builder bq1Builder = new BooleanQuery.Builder();
            bq1Builder.SetMinimumNumberShouldMatch(minShouldMatch);
            foreach (BooleanClause clause in clauses)
            {
                bq1Builder.Add(clause);
            }

            BooleanQuery bq1 = bq1Builder.Build();
            Collections.Shuffle(clauses, Random());
            BooleanQuery.Builder bq2Builder = new BooleanQuery.Builder();
            bq2Builder.SetMinimumNumberShouldMatch(minShouldMatch);
            foreach (BooleanClause clause in clauses)
            {
                bq2Builder.Add(clause);
            }

            BooleanQuery bq2 = bq2Builder.Build();
            QueryUtils.CheckEqual(bq1, bq2);
        }
    }

    public virtual void TestEqualityOnDuplicateShouldClauses()
    {
        BooleanQuery bq1 = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(Random().NextInt(2)).Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Build();
        BooleanQuery bq2 = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(bq1.GetMinimumNumberShouldMatch()).Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Add(new TermQuery(new Term("foo", "bar")), Occur.SHOULD).Build();
        QueryUtils.CheckUnequal(bq1, bq2);
    }

    public virtual void TestEqualityOnDuplicateMustClauses()
    {
        BooleanQuery bq1 = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(Random().NextInt(2)).Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Build();
        BooleanQuery bq2 = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(bq1.GetMinimumNumberShouldMatch()).Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Add(new TermQuery(new Term("foo", "bar")), Occur.MUST).Build();
        QueryUtils.CheckUnequal(bq1, bq2);
    }

    public virtual void TestEqualityOnDuplicateFilterClauses()
    {
        BooleanQuery bq1 = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(Random().NextInt(2)).Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Build();
        BooleanQuery bq2 = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(bq1.GetMinimumNumberShouldMatch()).Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Build();
        QueryUtils.CheckEqual(bq1, bq2);
    }

    public virtual void TestEqualityOnDuplicateMustNotClauses()
    {
        BooleanQuery bq1 = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(Random().NextInt(2)).Add(MatchAllDocsQuery.INSTANCE, Occur.MUST).Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Build();
        BooleanQuery bq2 = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(bq1.GetMinimumNumberShouldMatch()).Add(MatchAllDocsQuery.INSTANCE, Occur.MUST).Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Add(new TermQuery(new Term("foo", "bar")), Occur.FILTER).Build();
        QueryUtils.CheckEqual(bq1, bq2);
    }

    public virtual void TestHashCodeIsStable()
    {
        BooleanQuery bq = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", TestUtil.RandomSimpleString(Random()))), Occur.SHOULD).Add(new TermQuery(new Term("foo", TestUtil.RandomSimpleString(Random()))), Occur.SHOULD).Build();
        int hashCode = bq.GetHashCode();
        AssertEquals(hashCode, bq.GetHashCode());
    }

    public virtual void TestTooManyClauses()
    {
        // Bad code (such as in a Query.rewrite() impl) should be prevented from creating a BooleanQuery
        // that directly exceeds the maxClauseCount (prior to needing IndexSearcher.rewrite() to do a
        // full walk of the final result)
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        for (int i = 0; i < IndexSearcher.GetMaxClauseCount(); i++)
        {
            bq.Add(new TermQuery(new Term("foo", "bar-" + i)), Occur.SHOULD);
        }

        ExpectThrows<IndexSearcher.TooManyClauses>(typeof(IndexSearcher.TooManyClauses), (() =>
        {
            bq.Add(new TermQuery(new Term("foo", "bar-MAX")), Occur.SHOULD);
        }));
    }

    // LUCENE-1630
    public virtual void TestNullOrSubScorer()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("field", "a b c d", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r);
        // this test relies upon coord being the default implementation,
        // otherwise scores are different!
        s.SetSimilarity(new ClassicSimilarity());
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(new TermQuery(new Term("field", "a")), BooleanClause.Occur.SHOULD);
        // PhraseQuery w/ no terms added returns a null scorer
        PhraseQuery pq = new PhraseQuery("field", new string[0]);
        q.Add(pq, BooleanClause.Occur.SHOULD);
        AssertEquals(1, s.Search(q.Build(), 10).totalHits.value);
        // A required clause which returns null scorer should return null scorer to
        // IndexSearcher.
        q = new BooleanQuery.Builder();
        pq = new PhraseQuery("field", new string[0]);
        q.Add(new TermQuery(new Term("field", "a")), BooleanClause.Occur.SHOULD);
        q.Add(pq, BooleanClause.Occur.MUST);
        AssertEquals(0, s.Search(q.Build(), 10).totalHits.value);
        DisjunctionMaxQuery dmq = new DisjunctionMaxQuery(DummyArrays.AsList<Query>(new TermQuery(new Term("field", "a")), pq), 1.0F);
        AssertEquals(1, s.Search(dmq, 10).totalHits.value);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDeMorgan()
    {
        Lucene.Store.Directory dir1 = NewDirectory();
        RandomIndexWriter iw1 = new RandomIndexWriter(Random(), dir1);
        Lucene.Document.Document doc1 = new Lucene.Document.Document();
        doc1.Add(NewTextField("field", "foo bar", Field.Store.NO));
        iw1.AddDocument(doc1);
        IndexReader reader1 = iw1.GetReader();
        iw1.Dispose();
        Lucene.Store.Directory dir2 = NewDirectory();
        RandomIndexWriter iw2 = new RandomIndexWriter(Random(), dir2);
        Lucene.Document.Document doc2 = new Lucene.Document.Document();
        doc2.Add(NewTextField("field", "foo baz", Field.Store.NO));
        iw2.AddDocument(doc2);
        IndexReader reader2 = iw2.GetReader();
        iw2.Dispose();
        // Query: +foo -ba*
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term("field", "foo")), BooleanClause.Occur.MUST);
        WildcardQuery wildcardQuery = new WildcardQuery(new Term("field", "ba*"), MultiTermQuery.SCORING_BOOLEAN_REWRITE);
        query.Add(wildcardQuery, BooleanClause.Occur.MUST_NOT);
        MultiReader multireader = new MultiReader(reader1, reader2);
        IndexSearcher searcher = NewSearcher(multireader);
        AssertEquals(0, searcher.Search(query.Build(), 10).totalHits.value);
        ExecutorService es = Executors.NewCachedThreadPool(new NamedThreadFactory("NRT search threads"));
        searcher = new IndexSearcher(multireader, es);
        if (VERBOSE)
            DummySystem.@out.Println("rewritten form: " + searcher.Rewrite(query.Build()));
        AssertEquals(0, searcher.Search(query.Build(), 10).totalHits.value);
        es.Shutdown();
        es.AwaitTermination(1, TimeUnit.SECONDS);
        multireader.Dispose();
        reader1.Dispose();
        reader2.Dispose();
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestBS2DisjunctionNextVsAdvance()
    {
        Lucene.Store.Directory d = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), d);
        int numDocs = AtLeast(300);
        for (int docUpto = 0; docUpto < numDocs; docUpto++)
        {
            string contents = "a";
            if (Random().NextInt(20) <= 16)
            {
                contents += " b";
            }

            if (Random().NextInt(20) <= 8)
            {
                contents += " c";
            }

            if (Random().NextInt(20) <= 4)
            {
                contents += " d";
            }

            if (Random().NextInt(20) <= 2)
            {
                contents += " e";
            }

            if (Random().NextInt(20) <= 1)
            {
                contents += " f";
            }

            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new TextField("field", contents, Field.Store.NO));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r);
        w.Dispose();
        for (int iter = 0; iter < 10 * RANDOM_MULTIPLIER; iter++)
        {
            if (VERBOSE)
            {
                DummySystem.@out.Println("iter=" + iter);
            }

            IList<string> terms = new List<string>(DummyArrays.AsList("a", "b", "c", "d", "e", "f"));
            int numTerms = TestUtil.NextInt(Random(), 1, terms.Count);
            while (terms.Count > numTerms)
            {
                terms.Remove(Random().NextInt(terms.Count));
            }

            if (VERBOSE)
            {
                DummySystem.@out.Println("  terms=" + terms);
            }

            BooleanQuery.Builder q = new BooleanQuery.Builder();
            foreach (string term in terms)
            {
                q.Add(new BooleanClause(new TermQuery(new Term("field", term)), BooleanClause.Occur.SHOULD));
            }

            Weight weight = s.CreateWeight(s.Rewrite(q.Build()), ScoreMode.COMPLETE, 1);
            Scorer scorer = weight.Scorer(s.leafContexts[0]);
            // First pass: just use .nextDoc() to gather all hits
            IList<ScoreDoc> hits = new List<ScoreDoc>();
            while (scorer.GetEnumerator().NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
            {
                hits.Add(new ScoreDoc(scorer.DocID(), scorer.Score()));
            }

            if (VERBOSE)
            {
                DummySystem.@out.Println("  " + hits.Count + " hits");
            }

            // Now, randomly next/advance through the list and
            // verify exact match:
            for (int iter2 = 0; iter2 < 10; iter2++)
            {
                weight = s.CreateWeight(s.Rewrite(q.Build()), ScoreMode.COMPLETE, 1);
                scorer = weight.Scorer(s.leafContexts[0]);
                if (VERBOSE)
                {
                    DummySystem.@out.Println("  iter2=" + iter2);
                }

                int upto = -1;
                while (upto < hits.Count)
                {
                    int nextUpto;
                    int nextDoc;
                    int left = hits.Count - upto;
                    if (left == 1 || Random().NextBoolean())
                    {
                        // next
                        nextUpto = 1 + upto;
                        nextDoc = scorer.GetEnumerator().NextDoc();
                    }
                    else
                    {
                        // advance
                        int inc = TestUtil.NextInt(Random(), 1, left - 1);
                        nextUpto = inc + upto;
                        nextDoc = scorer.GetEnumerator().Advance(hits[nextUpto].doc);
                    }

                    if (nextUpto == hits.Count)
                    {
                        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, nextDoc);
                    }
                    else
                    {
                        ScoreDoc hit = hits[nextUpto];
                        AssertEquals(hit.doc, nextDoc);
                        // Test for precise float equality:
                        AssertTrue("doc " + hit.doc + " has wrong score: expected=" + hit.score + " actual=" + scorer.Score(), hit.score == scorer.Score());
                    }

                    upto = nextUpto;
                }
            }
        }

        r.Dispose();
        d.Dispose();
    }

    public virtual void TestMinShouldMatchLeniency()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewTextField("field", "a b c d", Field.Store.NO));
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        IndexSearcher s = NewSearcher(r);
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term("field", "a")), BooleanClause.Occur.SHOULD);
        bq.Add(new TermQuery(new Term("field", "b")), BooleanClause.Occur.SHOULD);
        // No doc can match: BQ has only 2 clauses and we are asking for minShouldMatch=4
        bq.SetMinimumNumberShouldMatch(4);
        AssertEquals(0, s.Search(bq.Build(), 1).totalHits.value);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private static FixedBitSet GetMatches(IndexSearcher searcher, Query query)
    {
        return searcher.Search(query, FixedBitSetCollector.CreateManager(searcher.reader.MaxDoc()));
    }

    public virtual void TestFILTERClauseBehavesLikeMUST()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field f = NewTextField("field", "a b c d", Field.Store.NO);
        doc.Add(f);
        w.AddDocument(doc);
        f.SetStringValue("b d");
        w.AddDocument(doc);
        f.SetStringValue("d");
        w.AddDocument(doc);
        w.Commit();
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        foreach (IList<string> requiredTerms in DummyArrays.AsList<IList<string>>(DummyArrays.AsList("a", "d"), DummyArrays.AsList("a", "b", "d"), DummyArrays.AsList("d"), DummyArrays.AsList("e"), DummyArrays.AsList<string>()))
        {
            BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
            BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
            foreach (string term in requiredTerms)
            {
                Query q = new TermQuery(new Term("field", term));
                bq1.Add(q, Occur.MUST);
                bq2.Add(q, Occur.FILTER);
            }

            FixedBitSet matches1 = GetMatches(searcher, bq1.Build());
            FixedBitSet matches2 = GetMatches(searcher, bq2.Build());
            AssertEquals(matches1, matches2);
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private void AssertSameScoresWithoutFilters(IndexSearcher searcher, BooleanQuery bq)
    {
        BooleanQuery.Builder bq2Builder = new BooleanQuery.Builder();
        foreach (BooleanClause c in bq)
        {
            if (c.occur != Occur.FILTER)
            {
                bq2Builder.Add(c);
            }
        }

        bq2Builder.SetMinimumNumberShouldMatch(bq.GetMinimumNumberShouldMatch());
        BooleanQuery bq2 = bq2Builder.Build();
        AtomicBoolean matched = new AtomicBoolean();
        searcher.Search(bq, new AnonymousCollectorManager(searcher, matched, bq2));
        AssertTrue(matched.Get());
    }

    private sealed class AnonymousSimpleCollector : SimpleCollector
    {
        internal int docBase;
        internal Scorable scorer;
        private IndexSearcher searcher;
        private AtomicBoolean matched;
        private BooleanQuery bq2;

        public AnonymousSimpleCollector(IndexSearcher searcher, AtomicBoolean matched, BooleanQuery bq2)
        {
            this.searcher = searcher;
            this.matched = matched;
            this.bq2 = bq2;
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            base.DoSetNextReader(context);
            docBase = context.docBase;
        }

        public override ScoreMode ScoreMode()
        {
            return Lucene.Search.ScoreMode.COMPLETE;
        }

        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public override void Collect(int doc)
        {
            float actualScore = scorer.Score();
            float expectedScore = searcher.Explain(bq2, docBase + doc).GetValue().FloatValue();
            AssertEquals(expectedScore, actualScore, 10E-5);
            matched.Set(true);
        }
    }

    private sealed class AnonymousCollectorManager : CollectorManager<SimpleCollector, DummyVoid>
    {
        private IndexSearcher searcher;
        private AtomicBoolean matched;
        private BooleanQuery bq2;

        public AnonymousCollectorManager(IndexSearcher searcher, AtomicBoolean matched, BooleanQuery bq2)
        {
            this.searcher = searcher;
            this.matched = matched;
            this.bq2 = bq2;
        }

        public SimpleCollector NewCollector()
        {
            return new AnonymousSimpleCollector(searcher, matched, bq2);
        }

        public DummyVoid Reduce(ICollection<SimpleCollector> collectors)
        {
            return null;
        }
    }

    public virtual void TestFilterClauseDoesNotImpactScore()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field f = NewTextField("field", "a b c d", Field.Store.NO);
        doc.Add(f);
        w.AddDocument(doc);
        f.SetStringValue("b d");
        w.AddDocument(doc);
        f.SetStringValue("a d");
        w.AddDocument(doc);
        w.Commit();
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        BooleanQuery.Builder qBuilder = new BooleanQuery.Builder();
        qBuilder.Add(new TermQuery(new Term("field", "a")), Occur.FILTER);
        // With a single clause, we will rewrite to the underlying
        // query. Make sure that it returns null scores
        AssertSameScoresWithoutFilters(searcher, qBuilder.Build());
        // Now with two clauses, we will get a conjunction scorer
        // Make sure it returns null scores
        qBuilder.Add(new TermQuery(new Term("field", "b")), Occur.FILTER);
        BooleanQuery q = qBuilder.Build();
        AssertSameScoresWithoutFilters(searcher, q);
        // Now with a scoring clause, we need to make sure that
        // the boolean scores are the same as those from the term
        // query
        qBuilder.Add(new TermQuery(new Term("field", "c")), Occur.SHOULD);
        q = qBuilder.Build();
        AssertSameScoresWithoutFilters(searcher, q);
        // FILTER and empty SHOULD
        qBuilder = new BooleanQuery.Builder();
        qBuilder.Add(new TermQuery(new Term("field", "a")), Occur.FILTER);
        qBuilder.Add(new TermQuery(new Term("field", "e")), Occur.SHOULD);
        q = qBuilder.Build();
        AssertSameScoresWithoutFilters(searcher, q);
        // mix of FILTER and MUST
        qBuilder = new BooleanQuery.Builder();
        qBuilder.Add(new TermQuery(new Term("field", "a")), Occur.FILTER);
        qBuilder.Add(new TermQuery(new Term("field", "d")), Occur.MUST);
        q = qBuilder.Build();
        AssertSameScoresWithoutFilters(searcher, q);
        // FILTER + minShouldMatch
        qBuilder = new BooleanQuery.Builder();
        qBuilder.Add(new TermQuery(new Term("field", "b")), Occur.FILTER);
        qBuilder.Add(new TermQuery(new Term("field", "a")), Occur.SHOULD);
        qBuilder.Add(new TermQuery(new Term("field", "d")), Occur.SHOULD);
        qBuilder.SetMinimumNumberShouldMatch(1);
        q = qBuilder.Build();
        AssertSameScoresWithoutFilters(searcher, q);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestConjunctionPropagatesApproximations()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field f = NewTextField("field", "a b c", Field.Store.NO);
        doc.Add(f);
        w.AddDocument(doc);
        w.Commit();
        Lucene.Index.DirectoryReader reader = w.GetReader();
        // not LuceneTestCase.newSearcher to not have the asserting wrappers
        // and do instanceof checks
        IndexSearcher searcher = new IndexSearcher(reader);
        // to still have approximations
        searcher.SetQueryCache(null);
        PhraseQuery pq = new PhraseQuery("field", "a", "b");
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(pq, Occur.MUST);
        q.Add(new TermQuery(new Term("field", "c")), Occur.FILTER);
        Weight weight = searcher.CreateWeight(searcher.Rewrite(q.Build()), ScoreMode.COMPLETE, 1);
        Scorer scorer = weight.Scorer(searcher.GetIndexReader().Leaves()[0]);
        AssertTrue(scorer is ConjunctionScorer);
        AssertNotNull(scorer.TwoPhaseIterator());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDisjunctionPropagatesApproximations()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field f = NewTextField("field", "a b c", Field.Store.NO);
        doc.Add(f);
        w.AddDocument(doc);
        w.Commit();
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        // to still have approximations
        searcher.SetQueryCache(null);
        PhraseQuery pq = new PhraseQuery("field", "a", "b");
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(pq, Occur.SHOULD);
        q.Add(new TermQuery(new Term("field", "c")), Occur.SHOULD);
        Weight weight = searcher.CreateWeight(searcher.Rewrite(q.Build()), ScoreMode.COMPLETE, 1);
        Scorer scorer = weight.Scorer(reader.Leaves()[0]);
        AssertTrue(scorer is DisjunctionScorer);
        AssertNotNull(scorer.TwoPhaseIterator());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestBoostedScorerPropagatesApproximations()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field f = NewTextField("field", "a b c", Field.Store.NO);
        doc.Add(f);
        w.AddDocument(doc);
        w.Commit();
        Lucene.Index.DirectoryReader reader = w.GetReader();
        // not LuceneTestCase.newSearcher to not have the asserting wrappers
        // and do instanceof checks
        IndexSearcher searcher = new IndexSearcher(reader);
        // to still have approximations
        searcher.SetQueryCache(null);
        PhraseQuery pq = new PhraseQuery("field", "a", "b");
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(pq, Occur.SHOULD);
        q.Add(new TermQuery(new Term("field", "d")), Occur.SHOULD);
        Weight weight = searcher.CreateWeight(searcher.Rewrite(q.Build()), ScoreMode.COMPLETE, 1);
        Scorer scorer = weight.Scorer(searcher.GetIndexReader().Leaves()[0]);
        AssertTrue(scorer is PhraseScorer);
        AssertNotNull(scorer.TwoPhaseIterator());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestExclusionPropagatesApproximations()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field f = NewTextField("field", "a b c", Field.Store.NO);
        doc.Add(f);
        w.AddDocument(doc);
        w.Commit();
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        // to still have approximations
        searcher.SetQueryCache(null);
        PhraseQuery pq = new PhraseQuery("field", "a", "b");
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(pq, Occur.SHOULD);
        q.Add(new TermQuery(new Term("field", "c")), Occur.MUST_NOT);
        Weight weight = searcher.CreateWeight(searcher.Rewrite(q.Build()), ScoreMode.COMPLETE, 1);
        Scorer scorer = weight.Scorer(reader.Leaves()[0]);
        AssertTrue(scorer is ReqExclScorer);
        AssertNotNull(scorer.TwoPhaseIterator());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestReqOptPropagatesApproximations()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field f = NewTextField("field", "a b c", Field.Store.NO);
        doc.Add(f);
        w.AddDocument(doc);
        w.Commit();
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        // to still have approximations
        searcher.SetQueryCache(null);
        PhraseQuery pq = new PhraseQuery("field", "a", "b");
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(pq, Occur.MUST);
        q.Add(new TermQuery(new Term("field", "c")), Occur.SHOULD);
        Weight weight = searcher.CreateWeight(searcher.Rewrite(q.Build()), ScoreMode.COMPLETE, 1);
        Scorer scorer = weight.Scorer(reader.Leaves()[0]);
        AssertTrue(scorer is ReqOptSumScorer);
        AssertNotNull(scorer.TwoPhaseIterator());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    // LUCENE-9620 Add Weight#count(LeafReaderContext)
    public virtual void TestQueryMatchesCount()
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int randomNumDocs = TestUtil.NextInt(Random(), 10, 100);
        int numMatchingDocs = 0;
        for (int i = 0; i < randomNumDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            Lucene.Document.Field f;
            if (Random().NextBoolean())
            {
                f = NewTextField("field", "a b c " + Random().NextInt(), Field.Store.NO);
                numMatchingDocs++;
            }
            else
            {
                f = NewTextField("field", Convert.ToString(Random().NextInt()), Field.Store.NO);
            }

            doc.Add(f);
            w.AddDocument(doc);
        }

        w.Commit();
        Lucene.Index.DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(new PhraseQuery("field", "a", "b"), Occur.SHOULD);
        q.Add(new TermQuery(new Term("field", "c")), Occur.SHOULD);
        Query builtQuery = q.Build();
        AssertEquals(searcher.Count(builtQuery), numMatchingDocs);
        IOUtils.Dispose(reader, w, dir);
    }

    public virtual void TestConjunctionMatchesCount()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        LongPoint longPoint = new LongPoint("long", 3L);
        doc.Add(longPoint);
        StringField stringField = new StringField("string", "abc", Field.Store.NO);
        doc.Add(stringField);
        writer.AddDocument(doc);
        longPoint.SetLongValue(10);
        stringField.SetStringValue("xyz");
        writer.AddDocument(doc);
        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = new IndexSearcher(reader);
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "abc")), Occur.MUST).Add(LongPoint.NewExactQuery("long", 3L), Occur.FILTER).Build();
        Weight weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        // Both queries match a single doc, BooleanWeight can't figure out the count of the conjunction
        AssertEquals(-1, weight.Count(reader.Leaves()[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "missing")), Occur.MUST).Add(LongPoint.NewExactQuery("long", 3L), Occur.FILTER).Build();
        weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        // One query has a count of 0, the conjunction has a count of 0 too
        AssertEquals(0, weight.Count(reader.Leaves()[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "abc")), Occur.MUST).Add(LongPoint.NewExactQuery("long", 5L), Occur.FILTER).Build();
        weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        // One query has a count of 0, the conjunction has a count of 0 too
        AssertEquals(0, weight.Count(reader.Leaves()[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "abc")), Occur.MUST).Add(LongPoint.NewRangeQuery("long", 0L, 10L), Occur.FILTER).Build();
        // One query matches all docs, the count of the conjunction is the count of the other query
        weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        AssertEquals(1, weight.Count(reader.Leaves()[0]));
        query = new BooleanQuery.Builder().Add(MatchAllDocsQuery.INSTANCE, Occur.MUST).Add(LongPoint.NewRangeQuery("long", 1L, 5L), Occur.FILTER).Build();
        // One query matches all docs, the count of the conjunction is the count of the other query
        weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        AssertEquals(1, weight.Count(reader.Leaves()[0]));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDisjunctionMatchesCount()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        LongPoint longPoint = new LongPoint("long", 3L);
        LongPoint longPoint3dim = new LongPoint("long3dim", 3L, 4L, 5L);
        doc.Add(longPoint);
        doc.Add(longPoint3dim);
        StringField stringField = new StringField("string", "abc", Field.Store.NO);
        doc.Add(stringField);
        writer.AddDocument(doc);
        longPoint.SetLongValue(10);
        longPoint3dim.SetLongValues(10L, 11L, 12L);
        stringField.SetStringValue("xyz");
        writer.AddDocument(doc);
        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = new IndexSearcher(reader);
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "abc")), Occur.SHOULD).Add(LongPoint.NewExactQuery("long", 3L), Occur.SHOULD).Build();
        Weight weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        // Both queries match a single doc, BooleanWeight can't figure out the count of the disjunction
        AssertEquals(-1, weight.Count(reader.Leaves()[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "missing")), Occur.SHOULD).Add(LongPoint.NewExactQuery("long", 3L), Occur.SHOULD).Build();
        weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        // One query has a count of 0, the disjunction count is the other count
        AssertEquals(1, weight.Count(reader.Leaves()[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "abc")), Occur.SHOULD).Add(LongPoint.NewExactQuery("long", 5L), Occur.SHOULD).Build();
        weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        // One query has a count of 0, the disjunction count is the other count
        AssertEquals(1, weight.Count(reader.Leaves()[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "abc")), Occur.SHOULD).Add(LongPoint.NewRangeQuery("long", 0L, 10L), Occur.SHOULD).Build();
        // One query matches all docs, the count of the disjunction is the number of docs
        weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        AssertEquals(2, weight.Count(reader.Leaves()[0]));
        query = new BooleanQuery.Builder().Add(MatchAllDocsQuery.INSTANCE, Occur.SHOULD).Add(LongPoint.NewRangeQuery("long", 1L, 5L), Occur.SHOULD).Build();
        // One query matches all docs, the count of the disjunction is the number of docs
        weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        AssertEquals(2, weight.Count(reader.Leaves()[0]));
        long[] lower = new long[]
        {
            4L,
            5L,
            6L
        };
        long[] upper = new long[]
        {
            9L,
            10L,
            11L
        };
        Query unknownCountQuery = LongPoint.NewRangeQuery("long3dim", lower, upper);
        if (!(reader.Leaves().Count == 1))
            throw new InvalidOperationException("reader.Leaves().Count==1");
        if (!(searcher.CreateWeight(unknownCountQuery, ScoreMode.COMPLETE, 1F).Count(reader.Leaves()[0]) == -1))
            throw new InvalidOperationException("searcher.CreateWeight(unknownCountQuery,ScoreMode.COMPLETE,1F).Count(reader.Leaves()[0])==-1");
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "xyz")), Occur.MUST).Add(unknownCountQuery, Occur.MUST_NOT).Add(MatchAllDocsQuery.INSTANCE, Occur.MUST_NOT).Build();
            throw new InvalidOperationException("searcher.CreateWeight(unknownCountQuery,ScoreMode.COMPLETE,1F).Count(reader.Leaves()[0])==-1");
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "xyz")), Occur.MUST).Add(unknownCountQuery, Occur.MUST_NOT).Add(new MatchAllDocsQuery(), Occur.MUST_NOT).Build();
        weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        // count of the first MUST_NOT clause is unknown, but the second MUST_NOT clause matches all
        // docs
        AssertEquals(0, weight.Count(reader.Leaves()[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "xyz")), Occur.MUST).Add(unknownCountQuery, Occur.MUST_NOT).Add(new TermQuery(new Term("string", "abc")), Occur.MUST_NOT).Build();
        weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        // count of the first MUST_NOT clause is unknown, though the second MUST_NOT clause matches one
        // doc, we can't figure out the number of
        // docs
        AssertEquals(-1, weight.Count(reader.Leaves()[0]));
        // test pure disjunction
        query = new BooleanQuery.Builder().Add(unknownCountQuery, Occur.SHOULD).Add(MatchAllDocsQuery.INSTANCE, Occur.SHOULD).Build();
        weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        // count of the first SHOULD clause is unknown, but the second SHOULD clause matches all docs
        AssertEquals(2, weight.Count(reader.Leaves()[0]));
        query = new BooleanQuery.Builder().Add(unknownCountQuery, Occur.SHOULD).Add(new TermQuery(new Term("string", "abc")), Occur.SHOULD).Build();
        weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        // count of the first MUST_NOT clause is unknown, though the second MUST_NOT clause matches one
        // doc, we can't figure out the number of
        // docs
        AssertEquals(-1, weight.Count(reader.Leaves()[0]));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestTwoClauseTermDisjunctionCountOptimization()
    {
        int largerTermCount = RandomNumbers.RandomIntBetween(Random(), 11, 100);
        int smallerTermCount = RandomNumbers.RandomIntBetween(Random(), 1, (largerTermCount - 1) / 10);
        IList<string[]> docContent = new List<string[]>(largerTermCount + smallerTermCount);
        for (int i = 0; i < largerTermCount; i++)
        {
            docContent.Add(new string[] { "large" });
        }

        for (int i = 0; i < smallerTermCount; i++)
        {
            docContent.Add(new string[] { "small", "also small" });
        }

        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
            {
                foreach (string[] values in docContent)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    foreach (string value in values)
                    {
                        doc.Add(new StringField("foo", value, Field.Store.NO));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                int[] countInvocations = new int[]
                {
                    0
                };
                IndexSearcher countingIndexSearcher = new AnonymousIndexSearcher(reader, countInvocations);
                {
                    // Test no matches in either term
                    countInvocations[0] = 0;
                    BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "no match")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term("foo", "also no match")), BooleanClause.Occur.SHOULD).Build();
                    AssertEquals(0, countingIndexSearcher.Count(query));
                    AssertEquals(3, countInvocations[0]);
                }

                {
                    // Test match no match in first term
                    countInvocations[0] = 0;
                    BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "no match")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term("foo", "small")), BooleanClause.Occur.SHOULD).Build();
                    AssertEquals(smallerTermCount, countingIndexSearcher.Count(query));
                    AssertEquals(3, countInvocations[0]);
                }

                {
                    // Test match no match in second term
                    countInvocations[0] = 0;
                    BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "small")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term("foo", "no match")), BooleanClause.Occur.SHOULD).Build();
                    AssertEquals(smallerTermCount, countingIndexSearcher.Count(query));
                    AssertEquals(3, countInvocations[0]);
                }

                {
                    // Test match in both terms that hits optimization threshold with small term first
                    countInvocations[0] = 0;
                    BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "small")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term("foo", "large")), BooleanClause.Occur.SHOULD).Build();
                    int count = countingIndexSearcher.Count(query);
                    AssertEquals(largerTermCount + smallerTermCount, count);
                    AssertEquals(4, countInvocations[0]);
                    AssertTrue(query.IsTwoClausePureDisjunctionWithTerms());
                    Query[] queries = query.RewriteTwoClauseDisjunctionWithTermsForCount(countingIndexSearcher);
                    AssertEquals(queries.Length, 3);
                    AssertEquals(smallerTermCount, countingIndexSearcher.Count(queries[0]));
                    AssertEquals(largerTermCount, countingIndexSearcher.Count(queries[1]));
                }

                {
                    // Test match in both terms that hits optimization threshold with large term first
                    countInvocations[0] = 0;
                    BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "large")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term("foo", "small")), BooleanClause.Occur.SHOULD).Build();
                    int count = countingIndexSearcher.Count(query);
                    AssertEquals(largerTermCount + smallerTermCount, count);
                    AssertEquals(4, countInvocations[0]);
                    AssertTrue(query.IsTwoClausePureDisjunctionWithTerms());
                    Query[] queries = query.RewriteTwoClauseDisjunctionWithTermsForCount(countingIndexSearcher);
                    AssertEquals(queries.Length, 3);
                    AssertEquals(largerTermCount, countingIndexSearcher.Count(queries[0]));
                    AssertEquals(smallerTermCount, countingIndexSearcher.Count(queries[1]));
                }

                {
                    // Test match in both terms that doesn't hit optimization threshold
                    countInvocations[0] = 0;
                    BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "small")), BooleanClause.Occur.SHOULD).Add(new TermQuery(new Term("foo", "also small")), BooleanClause.Occur.SHOULD).Build();
                    int count = countingIndexSearcher.Count(query);
                    AssertEquals(smallerTermCount, count);
                    AssertEquals(3, countInvocations[0]);
                }
            }
        }
    }

    private sealed class AnonymousIndexSearcher : IndexSearcher
    {
        public override int Count(Query query)
        {
            countInvocations[0]++;
            return base.Count(query);
        }

        private readonly int[] countInvocations;
        public AnonymousIndexSearcher(IndexReader reader, int[] countInvocations) : base(reader)
        {
            this.countInvocations = countInvocations;
        }
    }

    // test BlockMaxMaxscoreScorer
    public virtual void TestDisjunctionTwoClausesMatchesCountAndScore()
    {
        IList<string[]> docContent = DummyArrays.AsList(new string[] { "A", "B" }, new string[] { "A" }, new string[] { }, new string[] { "A", "B", "C" }, new string[] { "B" }, new string[] { "B", "C" });
        // result sorted by score
        int[][] matchDocScore = new[]
        {
            new[]
            {
                0,
                2 + 1
            },
            new[]
            {
                3,
                2 + 1
            },
            new[]
            {
                1,
                2
            },
            new[]
            {
                4,
                1
            },
            new[]
            {
                5,
                1
            }
        };
        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
            {
                foreach (string[] values in docContent)
                {
                    Lucene.Document.Document doc = new Lucene.Document.Document();
                    foreach (string value in values)
                    {
                        doc.Add(new StringField("foo", value, Field.Store.NO));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), BooleanClause.Occur.SHOULD).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), BooleanClause.Occur.SHOULD).Build();
                TopDocs topDocs = searcher.Search(query, 10);
                for (int i = 0; i < topDocs.scoreDocs.Length; i++)
                {
                    ScoreDoc scoreDoc = topDocs.scoreDocs[i];
                    AssertEquals(matchDocScore[i][0], scoreDoc.doc);
                    AssertEquals(matchDocScore[i][1], scoreDoc.score, 0);
                }
            }
        }
    }

    public virtual void TestDisjunctionRandomClausesMatchesCount()
    {
        int numFieldValue = RandomNumbers.RandomIntBetween(Random(), 1, 10);
        int[] numDocsPerFieldValue = new int[numFieldValue];
        int allDocsCount = 0;
        for (int i = 0; i < numDocsPerFieldValue.Length; i++)
        {
            int numDocs = RandomNumbers.RandomIntBetween(Random(), 10, 50);
            numDocsPerFieldValue[i] = numDocs;
            allDocsCount += numDocs;
        }

        using (Lucene.Store.Directory dir = NewDirectory())
        {
            using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMergePolicy(NewLogMergePolicy())))
            {
                for (int i = 0; i < numFieldValue; i++)
                {
                    for (int j = 0; j < numDocsPerFieldValue[i]; j++)
                    {
                        Lucene.Document.Document doc = new Lucene.Document.Document();
                        doc.Add(new StringField("field", Convert.ToString(i), Field.Store.NO));
                        w.AddDocument(doc);
                    }
                }

                w.ForceMerge(1);
            }

            int matchedDocsCount = 0;
            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                BooleanQuery.Builder builder = new BooleanQuery.Builder();
                for (int i = 0; i < numFieldValue; i++)
                {
                    if (RandomBoolean())
                    {
                        matchedDocsCount += numDocsPerFieldValue[i];
                        builder.Add(new TermQuery(new Term("field", Convert.ToString(i))), BooleanClause.Occur.SHOULD);
                    }
                }

                Query query = builder.Build();
                TopDocs topDocs = searcher.Search(query, allDocsCount);
                AssertEquals(matchedDocsCount, topDocs.scoreDocs.Length);
            }
        }
    }

    public virtual void TestProhibitedMatchesCount()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        LongPoint longPoint = new LongPoint("long", 3L);
        doc.Add(longPoint);
        StringField stringField = new StringField("string", "abc", Field.Store.NO);
        doc.Add(stringField);
        writer.AddDocument(doc);
        longPoint.SetLongValue(10);
        stringField.SetStringValue("xyz");
        writer.AddDocument(doc);
        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = new IndexSearcher(reader);
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "abc")), Occur.MUST).Add(LongPoint.NewExactQuery("long", 3L), Occur.MUST_NOT).Build();
        Weight weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        // Both queries match a single doc, BooleanWeight can't figure out the count of the query
        AssertEquals(-1, weight.Count(reader.Leaves()[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "missing")), Occur.MUST).Add(LongPoint.NewExactQuery("long", 3L), Occur.MUST_NOT).Build();
        weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        // the positive clause doesn't match any docs, so the overall query doesn't either
        AssertEquals(0, weight.Count(reader.Leaves()[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "abc")), Occur.MUST).Add(LongPoint.NewExactQuery("long", 5L), Occur.MUST_NOT).Build();
        weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        // the negative clause doesn't match any docs, so the overall count is the count of the positive
        // clause
        AssertEquals(1, weight.Count(reader.Leaves()[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "abc")), Occur.MUST).Add(LongPoint.NewRangeQuery("long", 0L, 10L), Occur.MUST_NOT).Build();
        // the negative clause matches all docs, so the query doesn't match any docs
        weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        AssertEquals(0, weight.Count(reader.Leaves()[0]));
        query = new BooleanQuery.Builder().Add(LongPoint.NewRangeQuery("long", 0L, 10L), Occur.MUST).Add(new TermQuery(new Term("string", "abc")), Occur.MUST_NOT).Build();
        // The positive clause matches all docs, so we can subtract the number of matches of the
        // negative clause
        weight = searcher.CreateWeight(query, ScoreMode.COMPLETE, 1F);
        AssertEquals(1, weight.Count(reader.Leaves()[0]));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandomBooleanQueryMatchesCount()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig());
        Lucene.Document.Document doc = new Lucene.Document.Document();
        LongPoint longPoint = new LongPoint("long", 3L);
        doc.Add(longPoint);
        StringField stringField = new StringField("string", "abc", Field.Store.NO);
        doc.Add(stringField);
        writer.AddDocument(doc);
        longPoint.SetLongValue(10);
        stringField.SetStringValue("xyz");
        writer.AddDocument(doc);
        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = new IndexSearcher(reader);
        for (int iter = 0; iter < 1000; ++iter)
        {
            int numClauses = TestUtil.NextInt(Random(), 2, 5);
            BooleanQuery.Builder builder = new BooleanQuery.Builder();
            int numShouldClauses = 0;
            for (int i = 0; i < numClauses; ++i)
            {
                Query query;
                switch (Random().NextInt(6))
                {
                    case 0:
                        query = new TermQuery(new Term("string", "abc"));
                        break;
                    case 1:
                        query = LongPoint.NewExactQuery("long", 3L);
                        break;
                    case 2:
                        query = new TermQuery(new Term("string", "missing"));
                        break;
                    case 3:
                        query = LongPoint.NewExactQuery("long", 5L);
                        break;
                    case 4:
                        query = MatchAllDocsQuery.INSTANCE;
                        break;
                    default:
                        query = LongPoint.NewRangeQuery("long", 0L, 10L);
                        break;
                }

                Lucene.Search.BooleanClause.Occur occur = RandomPicks.RandomFrom(Random(), Enum.GetValues<Occur>());
                if (occur == Occur.SHOULD)
                {
                    numShouldClauses++;
                }

                builder.Add(query, occur);
            }

            builder.SetMinimumNumberShouldMatch(TestUtil.NextInt(Random(), 0, numShouldClauses));
            Query booleanQuery = builder.Build();
            AssertEquals((int)(searcher.Search(booleanQuery, DummyTotalHitCountCollector.CreateManager())), searcher.Count(booleanQuery));
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestToString()
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term("field", "a")), Occur.SHOULD);
        bq.Add(new TermQuery(new Term("field", "b")), Occur.MUST);
        bq.Add(new TermQuery(new Term("field", "c")), Occur.MUST_NOT);
        bq.Add(new TermQuery(new Term("field", "d")), Occur.FILTER);
        AssertEquals("a +b -c #d", bq.Build().ToString("field"));
    }

    public virtual void TestQueryVisitor()
    {
        Term a = new Term("f", "a");
        Term b = new Term("f", "b");
        Term c = new Term("f", "c");
        Term d = new Term("f", "d");
        BooleanQuery.Builder bqBuilder = new BooleanQuery.Builder();
        bqBuilder.Add(new TermQuery(a), Occur.SHOULD);
        bqBuilder.Add(new TermQuery(b), Occur.MUST);
        bqBuilder.Add(new TermQuery(c), Occur.FILTER);
        bqBuilder.Add(new TermQuery(d), Occur.MUST_NOT);
        BooleanQuery bq = bqBuilder.Build();
        bq.Visit(new AnonymousQueryVisitor(a, b, c, d));
    }

    private sealed class AnonymousQueryVisitor : QueryVisitor
    {
        internal Term expected;
        private Term a;
        private Term b;
        private Term c;
        private Term d;

        public AnonymousQueryVisitor(Term a, Term b, Term c, Term d)
        {
            this.a = a;
            this.b = b;
            this.c = c;
            this.d = d;
        }

        public override QueryVisitor GetSubVisitor(Lucene.Search.BooleanClause.Occur occur, Query parent)
        {
            switch (occur)
            {
                case SHOULD:
                    expected = a;
                    break;
                case MUST:
                    expected = b;
                    break;
                case FILTER:
                    expected = c;
                    break;
                case MUST_NOT:
                    expected = d;
                    break;
                default:
                    throw new InvalidOperationException();
                    break;
            }

            return this;
        }

        public override void ConsumeTerms(Query query, params Term[] terms)
        {
            AssertEquals(expected, terms[0]);
        }
    }

    public virtual void TestClauseSetsImmutability()
    {
        Term a = new Term("f", "a");
        Term b = new Term("f", "b");
        Term c = new Term("f", "c");
        Term d = new Term("f", "d");
        BooleanQuery.Builder bqBuilder = new BooleanQuery.Builder();
        bqBuilder.Add(new TermQuery(a), Occur.SHOULD);
        bqBuilder.Add(new TermQuery(a), Occur.SHOULD);
        bqBuilder.Add(new TermQuery(b), Occur.MUST);
        bqBuilder.Add(new TermQuery(b), Occur.MUST);
        bqBuilder.Add(new TermQuery(c), Occur.FILTER);
        bqBuilder.Add(new TermQuery(c), Occur.FILTER);
        bqBuilder.Add(new TermQuery(d), Occur.MUST_NOT);
        bqBuilder.Add(new TermQuery(d), Occur.MUST_NOT);
        BooleanQuery bq = bqBuilder.Build();
        // should and must are not deduplicated
        AssertEquals(2, bq.GetClauses(Occur.SHOULD).Count);
        AssertEquals(2, bq.GetClauses(Occur.MUST).Count);
        // filter and must not are deduplicated
        AssertEquals(1, bq.GetClauses(Occur.FILTER).Count);
        AssertEquals(1, bq.GetClauses(Occur.MUST_NOT).Count);
        // check immutability
        foreach (var occur in Enum.GetValues<Occur>())
        {
            AssertThrows(typeof(NotSupportedException), (() => bq.GetClauses(occur).Add(MatchNoDocsQuery.INSTANCE)));
        }

        AssertThrows(typeof(NotSupportedException), (() => bq.Clauses().Add(new BooleanClause(MatchNoDocsQuery.INSTANCE, Occur.SHOULD))));
    }
}