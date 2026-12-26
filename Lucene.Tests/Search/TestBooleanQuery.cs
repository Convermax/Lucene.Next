using Lucene.Documents;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search;

public class TestBooleanQuery : LuceneTestCase
{
    public virtual void TestEquality()
    {
        BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
        bq1.Add(new TermQuery(new Term("field", "value1")), Occur.Should);
        bq1.Add(new TermQuery(new Term("field", "value2")), Occur.Should);
        BooleanQuery.Builder nested1 = new BooleanQuery.Builder();
        nested1.Add(new TermQuery(new Term("field", "nestedvalue1")), Occur.Should);
        nested1.Add(new TermQuery(new Term("field", "nestedvalue2")), Occur.Should);
        bq1.Add(nested1.Build(), Occur.Should);
        BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
        bq2.Add(new TermQuery(new Term("field", "value1")), Occur.Should);
        bq2.Add(new TermQuery(new Term("field", "value2")), Occur.Should);
        BooleanQuery.Builder nested2 = new BooleanQuery.Builder();
        nested2.Add(new TermQuery(new Term("field", "nestedvalue1")), Occur.Should);
        nested2.Add(new TermQuery(new Term("field", "nestedvalue2")), Occur.Should);
        bq2.Add(nested2.Build(), Occur.Should);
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

                Occur occur = RandomPicks.RandomFrom(Random(), Enum.GetValues<Occur>());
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
        BooleanQuery bq1 = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(Random().NextInt(2)).Add(new TermQuery(new Term("foo", "bar")), Occur.Should).Build();
        BooleanQuery bq2 = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(bq1.MinimumNumberShouldMatch).Add(new TermQuery(new Term("foo", "bar")), Occur.Should).Add(new TermQuery(new Term("foo", "bar")), Occur.Should).Build();
        QueryUtils.CheckUnequal(bq1, bq2);
    }

    public virtual void TestEqualityOnDuplicateMustClauses()
    {
        BooleanQuery bq1 = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(Random().NextInt(2)).Add(new TermQuery(new Term("foo", "bar")), Occur.Must).Build();
        BooleanQuery bq2 = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(bq1.MinimumNumberShouldMatch).Add(new TermQuery(new Term("foo", "bar")), Occur.Must).Add(new TermQuery(new Term("foo", "bar")), Occur.Must).Build();
        QueryUtils.CheckUnequal(bq1, bq2);
    }

    public virtual void TestEqualityOnDuplicateFilterClauses()
    {
        BooleanQuery bq1 = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(Random().NextInt(2)).Add(new TermQuery(new Term("foo", "bar")), Occur.Filter).Build();
        BooleanQuery bq2 = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(bq1.MinimumNumberShouldMatch).Add(new TermQuery(new Term("foo", "bar")), Occur.Filter).Add(new TermQuery(new Term("foo", "bar")), Occur.Filter).Build();
        QueryUtils.CheckEqual(bq1, bq2);
    }

    public virtual void TestEqualityOnDuplicateMustNotClauses()
    {
        BooleanQuery bq1 = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(Random().NextInt(2)).Add(MatchAllDocsQuery.Instance, Occur.Must).Add(new TermQuery(new Term("foo", "bar")), Occur.Filter).Build();
        BooleanQuery bq2 = new BooleanQuery.Builder().SetMinimumNumberShouldMatch(bq1.MinimumNumberShouldMatch).Add(MatchAllDocsQuery.Instance, Occur.Must).Add(new TermQuery(new Term("foo", "bar")), Occur.Filter).Add(new TermQuery(new Term("foo", "bar")), Occur.Filter).Build();
        QueryUtils.CheckEqual(bq1, bq2);
    }

    public virtual void TestHashCodeIsStable()
    {
        BooleanQuery bq = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", TestUtil.RandomSimpleString(Random()))), Occur.Should).Add(new TermQuery(new Term("foo", TestUtil.RandomSimpleString(Random()))), Occur.Should).Build();
        int hashCode = bq.GetHashCode();
        AssertEquals(hashCode, bq.GetHashCode());
    }

    public virtual void TestTooManyClauses()
    {
        // Bad code (such as in a Query.rewrite() impl) should be prevented from creating a BooleanQuery
        // that directly exceeds the maxClauseCount (prior to needing IndexSearcher.rewrite() to do a
        // full walk of the final result)
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        for (int i = 0; i < IndexSearcher.MaxClauseCount; i++)
        {
            bq.Add(new TermQuery(new Term("foo", "bar-" + i)), Occur.Should);
        }

        ExpectThrows<IndexSearcher.TooManyClauses>(typeof(IndexSearcher.TooManyClauses), () =>
        {
            bq.Add(new TermQuery(new Term("foo", "bar-MAX")), Occur.Should);
        });
    }

    // LUCENE-1630
    public virtual void TestNullOrSubScorer()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        doc.Add(NewTextField("field", "a b c d", Field.Store.No));
        w.AddDocument(doc);
        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r);
        // this test relies upon coord being the default implementation,
        // otherwise scores are different!
        s.Similarity = new ClassicSimilarity();
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(new TermQuery(new Term("field", "a")), Occur.Should);
        // PhraseQuery w/ no terms added returns a null scorer
        PhraseQuery pq = new PhraseQuery("field", new string[0]);
        q.Add(pq, Occur.Should);
        AssertEquals(1, s.Search(q.Build(), 10).TotalHits.Value);
        // A required clause which returns null scorer should return null scorer to
        // IndexSearcher.
        q = new BooleanQuery.Builder();
        pq = new PhraseQuery("field", new string[0]);
        q.Add(new TermQuery(new Term("field", "a")), Occur.Should);
        q.Add(pq, Occur.Must);
        AssertEquals(0, s.Search(q.Build(), 10).TotalHits.Value);
        DisjunctionMaxQuery dmq = new DisjunctionMaxQuery(Arrays.AsList<Query>(new TermQuery(new Term("field", "a")), pq), 1.0F);
        AssertEquals(1, s.Search(dmq, 10).TotalHits.Value);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDeMorgan()
    {
        Directory dir1 = NewDirectory();
        RandomIndexWriter iw1 = new RandomIndexWriter(Random(), dir1);
        Document doc1 = new Document();
        doc1.Add(NewTextField("field", "foo bar", Field.Store.No));
        iw1.AddDocument(doc1);
        IndexReader reader1 = iw1.GetReader();
        iw1.Dispose();
        Directory dir2 = NewDirectory();
        RandomIndexWriter iw2 = new RandomIndexWriter(Random(), dir2);
        Document doc2 = new Document();
        doc2.Add(NewTextField("field", "foo baz", Field.Store.No));
        iw2.AddDocument(doc2);
        IndexReader reader2 = iw2.GetReader();
        iw2.Dispose();
        // Query: +foo -ba*
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term("field", "foo")), Occur.Must);
        WildcardQuery wildcardQuery = new WildcardQuery(new Term("field", "ba*"), MultiTermQuery.ScoringBooleanRewrite);
        query.Add(wildcardQuery, Occur.MustNot);
        MultiReader multireader = new MultiReader(reader1, reader2);
        IndexSearcher searcher = NewSearcher(multireader);
        AssertEquals(0, searcher.Search(query.Build(), 10).TotalHits.Value);
        ExecutorService es = Executors.NewCachedThreadPool(new NamedThreadFactory("NRT search threads"));
        searcher = new IndexSearcher(multireader, es);
        if (Verbose)
            JavaSystem.Out.Println("rewritten form: " + searcher.Rewrite(query.Build()));
        AssertEquals(0, searcher.Search(query.Build(), 10).TotalHits.Value);
        es.Shutdown();
        es.AwaitTermination(1, TimeUnit.Seconds);
        multireader.Dispose();
        reader1.Dispose();
        reader2.Dispose();
        dir1.Dispose();
        dir2.Dispose();
    }

    public virtual void TestBS2DisjunctionNextVsAdvance()
    {
        Directory d = NewDirectory();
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

            Document doc = new Document();
            doc.Add(new TextField("field", contents, Field.Store.No));
            w.AddDocument(doc);
        }

        w.ForceMerge(1);
        IndexReader r = w.GetReader();
        IndexSearcher s = NewSearcher(r);
        w.Dispose();
        for (int iter = 0; iter < 10 * RandomMultiplier; iter++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("iter=" + iter);
            }

            IList<string> terms = new List<string>(Arrays.AsList("a", "b", "c", "d", "e", "f"));
            int numTerms = TestUtil.NextInt(Random(), 1, terms.Count);
            while (terms.Count > numTerms)
            {
                terms.Remove(Random().NextInt(terms.Count));
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("  terms=" + JavaText.Format(terms));
            }

            BooleanQuery.Builder q = new BooleanQuery.Builder();
            foreach (string term in terms)
            {
                q.Add(new BooleanClause(new TermQuery(new Term("field", term)), Occur.Should));
            }

            Weight weight = s.CreateWeight(s.Rewrite(q.Build()), ScoreMode.Complete, 1);
            Scorer scorer = weight.GetScorer(s.leafContexts[0]);
            // First pass: just use .nextDoc() to gather all hits
            IList<ScoreDoc> hits = new List<ScoreDoc>();
            while (scorer.GetIterator().NextDoc() != DocIdSetIterator.NoMoreDocs)
            {
                hits.Add(new ScoreDoc(scorer.DocID, scorer.Score()));
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("  " + hits.Count + " hits");
            }

            // Now, randomly next/advance through the list and
            // verify exact match:
            for (int iter2 = 0; iter2 < 10; iter2++)
            {
                weight = s.CreateWeight(s.Rewrite(q.Build()), ScoreMode.Complete, 1);
                scorer = weight.GetScorer(s.leafContexts[0]);
                if (Verbose)
                {
                    JavaSystem.Out.Println("  iter2=" + iter2);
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
                        nextDoc = scorer.GetIterator().NextDoc();
                    }
                    else
                    {
                        // advance
                        int inc = TestUtil.NextInt(Random(), 1, left - 1);
                        nextUpto = inc + upto;
                        nextDoc = scorer.GetIterator().Advance(hits[nextUpto].Doc);
                    }

                    if (nextUpto == hits.Count)
                    {
                        AssertEquals(DocIdSetIterator.NoMoreDocs, nextDoc);
                    }
                    else
                    {
                        ScoreDoc hit = hits[nextUpto];
                        AssertEquals(hit.Doc, nextDoc);
                        // Test for precise float equality:
                        AssertTrue("doc " + hit.Doc + " has wrong score: expected=" + hit.Score + " actual=" + scorer.Score(), hit.Score == scorer.Score());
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
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        doc.Add(NewTextField("field", "a b c d", Field.Store.No));
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        IndexSearcher s = NewSearcher(r);
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term("field", "a")), Occur.Should);
        bq.Add(new TermQuery(new Term("field", "b")), Occur.Should);
        // No doc can match: BQ has only 2 clauses and we are asking for minShouldMatch=4
        bq.SetMinimumNumberShouldMatch(4);
        AssertEquals(0, s.Search(bq.Build(), 1).TotalHits.Value);
        r.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private static FixedBitSet GetMatches(IndexSearcher searcher, Query query)
    {
        return searcher.Search(query, FixedBitSetCollector.CreateManager(searcher.reader.MaxDoc));
    }

    public virtual void TestFILTERClauseBehavesLikeMUST()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        Field f = NewTextField("field", "a b c d", Field.Store.No);
        doc.Add(f);
        w.AddDocument(doc);
        f.SetStringValue("b d");
        w.AddDocument(doc);
        f.SetStringValue("d");
        w.AddDocument(doc);
        w.Commit();
        DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        foreach (IList<string> requiredTerms in Arrays.AsList<IList<string>>(Arrays.AsList("a", "d"), Arrays.AsList("a", "b", "d"), Arrays.AsList("d"), Arrays.AsList("e"), Arrays.AsList<string>()))
        {
            BooleanQuery.Builder bq1 = new BooleanQuery.Builder();
            BooleanQuery.Builder bq2 = new BooleanQuery.Builder();
            foreach (string term in requiredTerms)
            {
                Query q = new TermQuery(new Term("field", term));
                bq1.Add(q, Occur.Must);
                bq2.Add(q, Occur.Filter);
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
            if (c.Occur != Occur.Filter)
            {
                bq2Builder.Add(c);
            }
        }

        bq2Builder.SetMinimumNumberShouldMatch(bq.MinimumNumberShouldMatch);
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
            docBase = context.DocBase;
        }

        public override ScoreMode ScoreMode => Lucene.Search.ScoreMode.Complete;

        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
        }

        public override void Collect(int doc)
        {
            float actualScore = scorer.Score();
            float expectedScore = searcher.Explain(bq2, docBase + doc).Value.FloatValue;
            AssertEquals(expectedScore, actualScore, 10E-5);
            matched.Set(true);
        }
    }

    private sealed class AnonymousCollectorManager : ICollectorManager<SimpleCollector, JavaVoid>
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

        public JavaVoid Reduce(ICollection<SimpleCollector> collectors)
        {
            return null;
        }
    }

    public virtual void TestFilterClauseDoesNotImpactScore()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        Field f = NewTextField("field", "a b c d", Field.Store.No);
        doc.Add(f);
        w.AddDocument(doc);
        f.SetStringValue("b d");
        w.AddDocument(doc);
        f.SetStringValue("a d");
        w.AddDocument(doc);
        w.Commit();
        DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        BooleanQuery.Builder qBuilder = new BooleanQuery.Builder();
        qBuilder.Add(new TermQuery(new Term("field", "a")), Occur.Filter);
        // With a single clause, we will rewrite to the underlying
        // query. Make sure that it returns null scores
        AssertSameScoresWithoutFilters(searcher, qBuilder.Build());
        // Now with two clauses, we will get a conjunction scorer
        // Make sure it returns null scores
        qBuilder.Add(new TermQuery(new Term("field", "b")), Occur.Filter);
        BooleanQuery q = qBuilder.Build();
        AssertSameScoresWithoutFilters(searcher, q);
        // Now with a scoring clause, we need to make sure that
        // the boolean scores are the same as those from the term
        // query
        qBuilder.Add(new TermQuery(new Term("field", "c")), Occur.Should);
        q = qBuilder.Build();
        AssertSameScoresWithoutFilters(searcher, q);
        // FILTER and empty SHOULD
        qBuilder = new BooleanQuery.Builder();
        qBuilder.Add(new TermQuery(new Term("field", "a")), Occur.Filter);
        qBuilder.Add(new TermQuery(new Term("field", "e")), Occur.Should);
        q = qBuilder.Build();
        AssertSameScoresWithoutFilters(searcher, q);
        // mix of FILTER and MUST
        qBuilder = new BooleanQuery.Builder();
        qBuilder.Add(new TermQuery(new Term("field", "a")), Occur.Filter);
        qBuilder.Add(new TermQuery(new Term("field", "d")), Occur.Must);
        q = qBuilder.Build();
        AssertSameScoresWithoutFilters(searcher, q);
        // FILTER + minShouldMatch
        qBuilder = new BooleanQuery.Builder();
        qBuilder.Add(new TermQuery(new Term("field", "b")), Occur.Filter);
        qBuilder.Add(new TermQuery(new Term("field", "a")), Occur.Should);
        qBuilder.Add(new TermQuery(new Term("field", "d")), Occur.Should);
        qBuilder.SetMinimumNumberShouldMatch(1);
        q = qBuilder.Build();
        AssertSameScoresWithoutFilters(searcher, q);
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestConjunctionPropagatesApproximations()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        Field f = NewTextField("field", "a b c", Field.Store.No);
        doc.Add(f);
        w.AddDocument(doc);
        w.Commit();
        DirectoryReader reader = w.GetReader();
        // not LuceneTestCase.newSearcher to not have the asserting wrappers
        // and do instanceof checks
        IndexSearcher searcher = new IndexSearcher(reader);
        // to still have approximations
        searcher.QueryCache = null;
        PhraseQuery pq = new PhraseQuery("field", "a", "b");
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(pq, Occur.Must);
        q.Add(new TermQuery(new Term("field", "c")), Occur.Filter);
        Weight weight = searcher.CreateWeight(searcher.Rewrite(q.Build()), ScoreMode.Complete, 1);
        Scorer scorer = weight.GetScorer(searcher.IndexReader.Leaves[0]);
        AssertTrue(scorer is ConjunctionScorer);
        AssertNotNull(scorer.GetTwoPhaseIterator());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestDisjunctionPropagatesApproximations()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        Field f = NewTextField("field", "a b c", Field.Store.No);
        doc.Add(f);
        w.AddDocument(doc);
        w.Commit();
        DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        // to still have approximations
        searcher.QueryCache = null;
        PhraseQuery pq = new PhraseQuery("field", "a", "b");
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(pq, Occur.Should);
        q.Add(new TermQuery(new Term("field", "c")), Occur.Should);
        Weight weight = searcher.CreateWeight(searcher.Rewrite(q.Build()), ScoreMode.Complete, 1);
        Scorer scorer = weight.GetScorer(reader.Leaves[0]);
        AssertTrue(scorer is DisjunctionScorer);
        AssertNotNull(scorer.GetTwoPhaseIterator());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestBoostedScorerPropagatesApproximations()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        Field f = NewTextField("field", "a b c", Field.Store.No);
        doc.Add(f);
        w.AddDocument(doc);
        w.Commit();
        DirectoryReader reader = w.GetReader();
        // not LuceneTestCase.newSearcher to not have the asserting wrappers
        // and do instanceof checks
        IndexSearcher searcher = new IndexSearcher(reader);
        // to still have approximations
        searcher.QueryCache = null;
        PhraseQuery pq = new PhraseQuery("field", "a", "b");
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(pq, Occur.Should);
        q.Add(new TermQuery(new Term("field", "d")), Occur.Should);
        Weight weight = searcher.CreateWeight(searcher.Rewrite(q.Build()), ScoreMode.Complete, 1);
        Scorer scorer = weight.GetScorer(searcher.IndexReader.Leaves[0]);
        AssertTrue(scorer is PhraseScorer);
        AssertNotNull(scorer.GetTwoPhaseIterator());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestExclusionPropagatesApproximations()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        Field f = NewTextField("field", "a b c", Field.Store.No);
        doc.Add(f);
        w.AddDocument(doc);
        w.Commit();
        DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        // to still have approximations
        searcher.QueryCache = null;
        PhraseQuery pq = new PhraseQuery("field", "a", "b");
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(pq, Occur.Should);
        q.Add(new TermQuery(new Term("field", "c")), Occur.MustNot);
        Weight weight = searcher.CreateWeight(searcher.Rewrite(q.Build()), ScoreMode.Complete, 1);
        Scorer scorer = weight.GetScorer(reader.Leaves[0]);
        AssertTrue(scorer is ReqExclScorer);
        AssertNotNull(scorer.GetTwoPhaseIterator());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestReqOptPropagatesApproximations()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Document doc = new Document();
        Field f = NewTextField("field", "a b c", Field.Store.No);
        doc.Add(f);
        w.AddDocument(doc);
        w.Commit();
        DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        // to still have approximations
        searcher.QueryCache = null;
        PhraseQuery pq = new PhraseQuery("field", "a", "b");
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(pq, Occur.Must);
        q.Add(new TermQuery(new Term("field", "c")), Occur.Should);
        Weight weight = searcher.CreateWeight(searcher.Rewrite(q.Build()), ScoreMode.Complete, 1);
        Scorer scorer = weight.GetScorer(reader.Leaves[0]);
        AssertTrue(scorer is ReqOptSumScorer);
        AssertNotNull(scorer.GetTwoPhaseIterator());
        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    // LUCENE-9620 Add Weight#count(LeafReaderContext)
    public virtual void TestQueryMatchesCount()
    {
        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        int randomNumDocs = TestUtil.NextInt(Random(), 10, 100);
        int numMatchingDocs = 0;
        for (int i = 0; i < randomNumDocs; i++)
        {
            Document doc = new Document();
            Field f;
            if (Random().NextBoolean())
            {
                f = NewTextField("field", "a b c " + Random().NextInt(), Field.Store.No);
                numMatchingDocs++;
            }
            else
            {
                f = NewTextField("field", Convert.ToString(Random().NextInt()), Field.Store.No);
            }

            doc.Add(f);
            w.AddDocument(doc);
        }

        w.Commit();
        DirectoryReader reader = w.GetReader();
        IndexSearcher searcher = new IndexSearcher(reader);
        BooleanQuery.Builder q = new BooleanQuery.Builder();
        q.Add(new PhraseQuery("field", "a", "b"), Occur.Should);
        q.Add(new TermQuery(new Term("field", "c")), Occur.Should);
        Query builtQuery = q.Build();
        AssertEquals(searcher.Count(builtQuery), numMatchingDocs);
        IOUtils.Dispose(reader, w, dir);
    }

    public virtual void TestConjunctionMatchesCount()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig());
        Document doc = new Document();
        LongPoint longPoint = new LongPoint("long", 3L);
        doc.Add(longPoint);
        StringField stringField = new StringField("string", "abc", Field.Store.No);
        doc.Add(stringField);
        writer.AddDocument(doc);
        longPoint.SetLongValue(10);
        stringField.SetStringValue("xyz");
        writer.AddDocument(doc);
        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = new IndexSearcher(reader);
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "abc")), Occur.Must).Add(LongPoint.NewExactQuery("long", 3L), Occur.Filter).Build();
        Weight weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        // Both queries match a single doc, BooleanWeight can't figure out the count of the conjunction
        AssertEquals(-1, weight.Count(reader.Leaves[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "missing")), Occur.Must).Add(LongPoint.NewExactQuery("long", 3L), Occur.Filter).Build();
        weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        // One query has a count of 0, the conjunction has a count of 0 too
        AssertEquals(0, weight.Count(reader.Leaves[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "abc")), Occur.Must).Add(LongPoint.NewExactQuery("long", 5L), Occur.Filter).Build();
        weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        // One query has a count of 0, the conjunction has a count of 0 too
        AssertEquals(0, weight.Count(reader.Leaves[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "abc")), Occur.Must).Add(LongPoint.NewRangeQuery("long", 0L, 10L), Occur.Filter).Build();
        // One query matches all docs, the count of the conjunction is the count of the other query
        weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        AssertEquals(1, weight.Count(reader.Leaves[0]));
        query = new BooleanQuery.Builder().Add(MatchAllDocsQuery.Instance, Occur.Must).Add(LongPoint.NewRangeQuery("long", 1L, 5L), Occur.Filter).Build();
        // One query matches all docs, the count of the conjunction is the count of the other query
        weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        AssertEquals(1, weight.Count(reader.Leaves[0]));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDisjunctionMatchesCount()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig());
        Document doc = new Document();
        LongPoint longPoint = new LongPoint("long", 3L);
        LongPoint longPoint3dim = new LongPoint("long3dim", 3L, 4L, 5L);
        doc.Add(longPoint);
        doc.Add(longPoint3dim);
        StringField stringField = new StringField("string", "abc", Field.Store.No);
        doc.Add(stringField);
        writer.AddDocument(doc);
        longPoint.SetLongValue(10);
        longPoint3dim.SetLongValues(10L, 11L, 12L);
        stringField.SetStringValue("xyz");
        writer.AddDocument(doc);
        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = new IndexSearcher(reader);
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "abc")), Occur.Should).Add(LongPoint.NewExactQuery("long", 3L), Occur.Should).Build();
        Weight weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        // Both queries match a single doc, BooleanWeight can't figure out the count of the disjunction
        AssertEquals(-1, weight.Count(reader.Leaves[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "missing")), Occur.Should).Add(LongPoint.NewExactQuery("long", 3L), Occur.Should).Build();
        weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        // One query has a count of 0, the disjunction count is the other count
        AssertEquals(1, weight.Count(reader.Leaves[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "abc")), Occur.Should).Add(LongPoint.NewExactQuery("long", 5L), Occur.Should).Build();
        weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        // One query has a count of 0, the disjunction count is the other count
        AssertEquals(1, weight.Count(reader.Leaves[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "abc")), Occur.Should).Add(LongPoint.NewRangeQuery("long", 0L, 10L), Occur.Should).Build();
        // One query matches all docs, the count of the disjunction is the number of docs
        weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        AssertEquals(2, weight.Count(reader.Leaves[0]));
        query = new BooleanQuery.Builder().Add(MatchAllDocsQuery.Instance, Occur.Should).Add(LongPoint.NewRangeQuery("long", 1L, 5L), Occur.Should).Build();
        // One query matches all docs, the count of the disjunction is the number of docs
        weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        AssertEquals(2, weight.Count(reader.Leaves[0]));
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
        if (Asserts.Enabled && !(reader.Leaves.Count == 1))
            throw new InvalidOperationException("reader.Leaves().Count==1");
        if (Asserts.Enabled && !(searcher.CreateWeight(unknownCountQuery, ScoreMode.Complete, 1F).Count(reader.Leaves[0]) == -1))
            throw new InvalidOperationException("searcher.CreateWeight(unknownCountQuery,ScoreMode.COMPLETE,1F).Count(reader.Leaves()[0])==-1");
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "xyz")), Occur.Must).Add(unknownCountQuery, Occur.MustNot).Add(MatchAllDocsQuery.Instance, Occur.MustNot).Build();
        weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        // count of the first MustNot clause is unknown, but the second MustNot clause matches all
        // docs
        AssertEquals(0, weight.Count(reader.Leaves[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "xyz")), Occur.Must).Add(unknownCountQuery, Occur.MustNot).Add(new TermQuery(new Term("string", "abc")), Occur.MustNot).Build();
        weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        // count of the first MustNot clause is unknown, though the second MustNot clause matches one
        // doc, we can't figure out the number of
        // docs
        AssertEquals(-1, weight.Count(reader.Leaves[0]));
        // test pure disjunction
        query = new BooleanQuery.Builder().Add(unknownCountQuery, Occur.Should).Add(MatchAllDocsQuery.Instance, Occur.Should).Build();
        weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        // count of the first SHOULD clause is unknown, but the second SHOULD clause matches all docs
        AssertEquals(2, weight.Count(reader.Leaves[0]));
        query = new BooleanQuery.Builder().Add(unknownCountQuery, Occur.Should).Add(new TermQuery(new Term("string", "abc")), Occur.Should).Build();
        weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        // count of the first MustNot clause is unknown, though the second MustNot clause matches one
        // doc, we can't figure out the number of
        // docs
        AssertEquals(-1, weight.Count(reader.Leaves[0]));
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

        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = NewLogMergePolicy();
            using (IndexWriter w = new IndexWriter(dir, iwc))
            {
                foreach (string[] values in docContent)
                {
                    Document doc = new Document();
                    foreach (string value in values)
                    {
                        doc.Add(new StringField("foo", value, Field.Store.No));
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
                    BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "no match")), Occur.Should).Add(new TermQuery(new Term("foo", "also no match")), Occur.Should).Build();
                    AssertEquals(0, countingIndexSearcher.Count(query));
                    AssertEquals(3, countInvocations[0]);
                }

                {
                    // Test match no match in first term
                    countInvocations[0] = 0;
                    BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "no match")), Occur.Should).Add(new TermQuery(new Term("foo", "small")), Occur.Should).Build();
                    AssertEquals(smallerTermCount, countingIndexSearcher.Count(query));
                    AssertEquals(3, countInvocations[0]);
                }

                {
                    // Test match no match in second term
                    countInvocations[0] = 0;
                    BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "small")), Occur.Should).Add(new TermQuery(new Term("foo", "no match")), Occur.Should).Build();
                    AssertEquals(smallerTermCount, countingIndexSearcher.Count(query));
                    AssertEquals(3, countInvocations[0]);
                }

                {
                    // Test match in both terms that hits optimization threshold with small term first
                    countInvocations[0] = 0;
                    BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "small")), Occur.Should).Add(new TermQuery(new Term("foo", "large")), Occur.Should).Build();
                    int count = countingIndexSearcher.Count(query);
                    AssertEquals(largerTermCount + smallerTermCount, count);
                    AssertEquals(4, countInvocations[0]);
                    AssertTrue(query.IsTwoClausePureDisjunctionWithTerms);
                    Query[] queries = query.RewriteTwoClauseDisjunctionWithTermsForCount(countingIndexSearcher);
                    AssertEquals(queries.Length, 3);
                    AssertEquals(smallerTermCount, countingIndexSearcher.Count(queries[0]));
                    AssertEquals(largerTermCount, countingIndexSearcher.Count(queries[1]));
                }

                {
                    // Test match in both terms that hits optimization threshold with large term first
                    countInvocations[0] = 0;
                    BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "large")), Occur.Should).Add(new TermQuery(new Term("foo", "small")), Occur.Should).Build();
                    int count = countingIndexSearcher.Count(query);
                    AssertEquals(largerTermCount + smallerTermCount, count);
                    AssertEquals(4, countInvocations[0]);
                    AssertTrue(query.IsTwoClausePureDisjunctionWithTerms);
                    Query[] queries = query.RewriteTwoClauseDisjunctionWithTermsForCount(countingIndexSearcher);
                    AssertEquals(queries.Length, 3);
                    AssertEquals(largerTermCount, countingIndexSearcher.Count(queries[0]));
                    AssertEquals(smallerTermCount, countingIndexSearcher.Count(queries[1]));
                }

                {
                    // Test match in both terms that doesn't hit optimization threshold
                    countInvocations[0] = 0;
                    BooleanQuery query = new BooleanQuery.Builder().Add(new TermQuery(new Term("foo", "small")), Occur.Should).Add(new TermQuery(new Term("foo", "also small")), Occur.Should).Build();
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
        IList<string[]> docContent = Arrays.AsList(new string[] { "A", "B" }, new string[] { "A" }, new string[] { }, new string[] { "A", "B", "C" }, new string[] { "B" }, new string[] { "B", "C" });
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
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = NewLogMergePolicy();
            using (IndexWriter w = new IndexWriter(dir, iwc))
            {
                foreach (string[] values in docContent)
                {
                    Document doc = new Document();
                    foreach (string value in values)
                    {
                        doc.Add(new StringField("foo", value, Field.Store.No));
                    }

                    w.AddDocument(doc);
                }

                w.ForceMerge(1);
            }

            using (IndexReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher searcher = NewSearcher(reader);
                Query query = new BooleanQuery.Builder().Add(new BoostQuery(new ConstantScoreQuery(new TermQuery(new Term("foo", "A"))), 2), Occur.Should).Add(new ConstantScoreQuery(new TermQuery(new Term("foo", "B"))), Occur.Should).Build();
                TopDocs topDocs = searcher.Search(query, 10);
                for (int i = 0; i < topDocs.ScoreDocs.Length; i++)
                {
                    ScoreDoc scoreDoc = topDocs.ScoreDocs[i];
                    AssertEquals(matchDocScore[i][0], scoreDoc.Doc);
                    AssertEquals(matchDocScore[i][1], scoreDoc.Score, 0);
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

        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.MergePolicy = NewLogMergePolicy();
            using (IndexWriter w = new IndexWriter(dir, iwc))
            {
                for (int i = 0; i < numFieldValue; i++)
                {
                    for (int j = 0; j < numDocsPerFieldValue[i]; j++)
                    {
                        Document doc = new Document();
                        doc.Add(new StringField("field", Convert.ToString(i), Field.Store.No));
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
                        builder.Add(new TermQuery(new Term("field", Convert.ToString(i))), Occur.Should);
                    }
                }

                Query query = builder.Build();
                TopDocs topDocs = searcher.Search(query, allDocsCount);
                AssertEquals(matchedDocsCount, topDocs.ScoreDocs.Length);
            }
        }
    }

    public virtual void TestProhibitedMatchesCount()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig());
        Document doc = new Document();
        LongPoint longPoint = new LongPoint("long", 3L);
        doc.Add(longPoint);
        StringField stringField = new StringField("string", "abc", Field.Store.No);
        doc.Add(stringField);
        writer.AddDocument(doc);
        longPoint.SetLongValue(10);
        stringField.SetStringValue("xyz");
        writer.AddDocument(doc);
        IndexReader reader = DirectoryReader.Open(writer);
        writer.Dispose();
        IndexSearcher searcher = new IndexSearcher(reader);
        Query query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "abc")), Occur.Must).Add(LongPoint.NewExactQuery("long", 3L), Occur.MustNot).Build();
        Weight weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        // Both queries match a single doc, BooleanWeight can't figure out the count of the query
        AssertEquals(-1, weight.Count(reader.Leaves[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "missing")), Occur.Must).Add(LongPoint.NewExactQuery("long", 3L), Occur.MustNot).Build();
        weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        // the positive clause doesn't match any docs, so the overall query doesn't either
        AssertEquals(0, weight.Count(reader.Leaves[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "abc")), Occur.Must).Add(LongPoint.NewExactQuery("long", 5L), Occur.MustNot).Build();
        weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        // the negative clause doesn't match any docs, so the overall count is the count of the positive
        // clause
        AssertEquals(1, weight.Count(reader.Leaves[0]));
        query = new BooleanQuery.Builder().Add(new TermQuery(new Term("string", "abc")), Occur.Must).Add(LongPoint.NewRangeQuery("long", 0L, 10L), Occur.MustNot).Build();
        // the negative clause matches all docs, so the query doesn't match any docs
        weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        AssertEquals(0, weight.Count(reader.Leaves[0]));
        query = new BooleanQuery.Builder().Add(LongPoint.NewRangeQuery("long", 0L, 10L), Occur.Must).Add(new TermQuery(new Term("string", "abc")), Occur.MustNot).Build();
        // The positive clause matches all docs, so we can subtract the number of matches of the
        // negative clause
        weight = searcher.CreateWeight(query, ScoreMode.Complete, 1F);
        AssertEquals(1, weight.Count(reader.Leaves[0]));
        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandomBooleanQueryMatchesCount()
    {
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig());
        Document doc = new Document();
        LongPoint longPoint = new LongPoint("long", 3L);
        doc.Add(longPoint);
        StringField stringField = new StringField("string", "abc", Field.Store.No);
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
                        query = MatchAllDocsQuery.Instance;
                        break;
                    default:
                        query = LongPoint.NewRangeQuery("long", 0L, 10L);
                        break;
                }

                Occur occur = RandomPicks.RandomFrom(Random(), Enum.GetValues<Occur>());
                if (occur == Occur.Should)
                {
                    numShouldClauses++;
                }

                builder.Add(query, occur);
            }

            builder.SetMinimumNumberShouldMatch(TestUtil.NextInt(Random(), 0, numShouldClauses));
            Query booleanQuery = builder.Build();
            AssertEquals((int)searcher.Search(booleanQuery, DummyTotalHitCountCollector.CreateManager()), searcher.Count(booleanQuery));
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestToString()
    {
        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(new TermQuery(new Term("field", "a")), Occur.Should);
        bq.Add(new TermQuery(new Term("field", "b")), Occur.Must);
        bq.Add(new TermQuery(new Term("field", "c")), Occur.MustNot);
        bq.Add(new TermQuery(new Term("field", "d")), Occur.Filter);
        AssertEquals("a +b -c #d", bq.Build().ToString("field"));
    }

    public virtual void TestQueryVisitor()
    {
        Term a = new Term("f", "a");
        Term b = new Term("f", "b");
        Term c = new Term("f", "c");
        Term d = new Term("f", "d");
        BooleanQuery.Builder bqBuilder = new BooleanQuery.Builder();
        bqBuilder.Add(new TermQuery(a), Occur.Should);
        bqBuilder.Add(new TermQuery(b), Occur.Must);
        bqBuilder.Add(new TermQuery(c), Occur.Filter);
        bqBuilder.Add(new TermQuery(d), Occur.MustNot);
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

        public override QueryVisitor GetSubVisitor(Occur occur, Query parent)
        {
            switch (occur)
            {
                case Occur.Should:
                    expected = a;
                    break;
                case Occur.Must:
                    expected = b;
                    break;
                case Occur.Filter:
                    expected = c;
                    break;
                case Occur.MustNot:
                    expected = d;
                    break;
                default:
                    throw new InvalidOperationException();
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
        bqBuilder.Add(new TermQuery(a), Occur.Should);
        bqBuilder.Add(new TermQuery(a), Occur.Should);
        bqBuilder.Add(new TermQuery(b), Occur.Must);
        bqBuilder.Add(new TermQuery(b), Occur.Must);
        bqBuilder.Add(new TermQuery(c), Occur.Filter);
        bqBuilder.Add(new TermQuery(c), Occur.Filter);
        bqBuilder.Add(new TermQuery(d), Occur.MustNot);
        bqBuilder.Add(new TermQuery(d), Occur.MustNot);
        BooleanQuery bq = bqBuilder.Build();
        // should and must are not deduplicated
        AssertEquals(2, bq.GetClauses(Occur.Should).Count);
        AssertEquals(2, bq.GetClauses(Occur.Must).Count);
        // filter and must not are deduplicated
        AssertEquals(1, bq.GetClauses(Occur.Filter).Count);
        AssertEquals(1, bq.GetClauses(Occur.MustNot).Count);
        // check immutability
        foreach (var occur in Enum.GetValues<Occur>())
        {
            AssertThrows(typeof(NotSupportedException), () => bq.GetClauses(occur).Add(MatchNoDocsQuery.Instance));
        }

        AssertThrows(typeof(NotSupportedException), () => bq.Clauses.Add(new BooleanClause(MatchNoDocsQuery.Instance, Occur.Should)));
    }
}
