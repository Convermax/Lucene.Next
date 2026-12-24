using J2N;
using Lucene.Document;
using Lucene.Index;
using Lucene.Search.Similarities;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Search.BooleanClause;

namespace Lucene.Search;

public class TestSynonymQuery : LuceneTestCase
{
    public virtual void TestEquals()
    {
        QueryUtils.CheckEqual(new SynonymQuery.Builder("foo").Build(), new SynonymQuery.Builder("foo").Build());
        QueryUtils.CheckEqual(new SynonymQuery.Builder("foo").AddTerm(new Term("foo", "bar")).Build(), new SynonymQuery.Builder("foo").AddTerm(new Term("foo", "bar")).Build());
        QueryUtils.CheckEqual(new SynonymQuery.Builder("a").AddTerm(new Term("a", "a")).AddTerm(new Term("a", "b")).Build(), new SynonymQuery.Builder("a").AddTerm(new Term("a", "b")).AddTerm(new Term("a", "a")).Build());
        QueryUtils.CheckEqual(new SynonymQuery.Builder("field").AddTerm(new Term("field", "b"), 0.4F).AddTerm(new Term("field", "c"), 0.2F).AddTerm(new Term("field", "d")).Build(), new SynonymQuery.Builder("field").AddTerm(new Term("field", "b"), 0.4F).AddTerm(new Term("field", "c"), 0.2F).AddTerm(new Term("field", "d")).Build());
        QueryUtils.CheckUnequal(new SynonymQuery.Builder("field").AddTerm(new Term("field", "a"), 0.4F).Build(), new SynonymQuery.Builder("field").AddTerm(new Term("field", "b"), 0.4F).Build());
        QueryUtils.CheckUnequal(new SynonymQuery.Builder("field").AddTerm(new Term("field", "a"), 0.2F).Build(), new SynonymQuery.Builder("field").AddTerm(new Term("field", "a"), 0.4F).Build());
        QueryUtils.CheckUnequal(new SynonymQuery.Builder("field1").AddTerm(new Term("field1", "b"), 0.4F).Build(), new SynonymQuery.Builder("field2").AddTerm(new Term("field2", "b"), 0.4F).Build());
    }

    public virtual void TestHashCode()
    {
        Query q0 = new SynonymQuery.Builder("field1").AddTerm(new Term("field1", "a"), 0.4F).Build();
        Query q1 = new SynonymQuery.Builder("field1").AddTerm(new Term("field1", "a"), 0.4F).Build();
        Query q2 = new SynonymQuery.Builder("field2").AddTerm(new Term("field2", "a"), 0.4F).Build();
        AssertEquals(q0.GetHashCode(), q1.GetHashCode());
        AssertNotEquals(q0.GetHashCode(), q2.GetHashCode());
    }

    public virtual void TestGetField()
    {
        SynonymQuery query = new SynonymQuery.Builder("field1").AddTerm(new Term("field1", "a")).Build();
        AssertEquals("field1", query.GetField());
    }

    public virtual void TestBogusParams()
    {
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new SynonymQuery.Builder("field1").AddTerm(new Term("field1", "a")).AddTerm(new Term("field2", "b"));
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new SynonymQuery.Builder("field1").AddTerm(new Term("field1", "a"), 1.3F);
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new SynonymQuery.Builder("field1").AddTerm(new Term("field1", "a"), float.NaN);
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new SynonymQuery.Builder("field1").AddTerm(new Term("field1", "a"), float.PositiveInfinity);
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new SynonymQuery.Builder("field1").AddTerm(new Term("field1", "a"), float.NegativeInfinity);
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new SynonymQuery.Builder("field1").AddTerm(new Term("field1", "a"), -0.3F);
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new SynonymQuery.Builder("field1").AddTerm(new Term("field1", "a"), 0F);
        }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            new SynonymQuery.Builder("field1").AddTerm(new Term("field1", "a"), -0F);
        }));
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), (() => new SynonymQuery.Builder(null).AddTerm(new Term("field1", "a"), -0F)));
        ExpectThrows<NullReferenceException>(typeof(NullReferenceException), (() => new SynonymQuery.Builder(null).Build()));
    }

    public virtual void TestToString()
    {
        AssertEquals("Synonym()", new SynonymQuery.Builder("foo").Build().ToString());
        Term t1 = new Term("foo", "bar");
        AssertEquals("Synonym(foo:bar)", new SynonymQuery.Builder("foo").AddTerm(t1).Build().ToString());
        Term t2 = new Term("foo", "baz");
        AssertEquals("Synonym(foo:bar foo:baz)", new SynonymQuery.Builder("foo").AddTerm(t1).AddTerm(t2).Build().ToString());
    }

    public virtual void TestScores()
    {
        DoTestScores(1);
        DoTestScores(int.MaxValue);
    }

    private void DoTestScores(int totalHitsThreshold)
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("f", "a", Field.Store.NO));
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("f", "b", Field.Store.NO));
        for (int i = 0; i < 10; ++i)
        {
            w.AddDocument(doc);
        }

        float boost = Random().NextBoolean() ? Random().NextFloat() : 1F;
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        SynonymQuery query = new SynonymQuery.Builder("f").AddTerm(new Term("f", "a"), boost == 0 ? 1F : boost).AddTerm(new Term("f", "b"), boost == 0 ? 1F : boost).Build();
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(Math.Min(reader.NumDocs(), totalHitsThreshold), totalHitsThreshold);
        TopDocs topDocs = searcher.Search(query, collectorManager);
        if (topDocs.totalHits.value < totalHitsThreshold)
        {
            AssertEquals(new TotalHits(11, TotalHits.Relation.EQUAL_TO), topDocs.totalHits);
        }

        // All docs must have the same score
        for (int i = 0; i < topDocs.scoreDocs.Length; ++i)
        {
            AssertEquals(topDocs.scoreDocs[0].score, topDocs.scoreDocs[i].score, 0.0F);
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestBoosts()
    {
        DoTestBoosts(1);
        DoTestBoosts(int.MaxValue);
    }

    public virtual void DoTestBoosts(int totalHitsThreshold)
    {
        Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetOmitNorms(true);
        doc.Add(new Lucene.Document.Field("f", "c", ft));
        w.AddDocument(doc);
        for (int i = 0; i < 10; ++i)
        {
            doc.Clear();
            doc.Add(new Lucene.Document.Field("f", "a a a a", ft));
            w.AddDocument(doc);
            if (i % 2 == 0)
            {
                doc.Clear();
                doc.Add(new Lucene.Document.Field("f", "b b", ft));
                w.AddDocument(doc);
            }
            else
            {
                doc.Clear();
                doc.Add(new Lucene.Document.Field("f", "a a b", ft));
                w.AddDocument(doc);
            }
        }

        doc.Clear();
        doc.Add(new Lucene.Document.Field("f", "c", ft));
        w.AddDocument(doc);
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        SynonymQuery query = new SynonymQuery.Builder("f").AddTerm(new Term("f", "a"), 0.25F).AddTerm(new Term("f", "b"), 0.5F).AddTerm(new Term("f", "c")).Build();
        TopScoreDocCollectorManager collectorManager = new TopScoreDocCollectorManager(Math.Min(reader.NumDocs(), totalHitsThreshold), totalHitsThreshold);
        TopDocs topDocs = searcher.Search(query, collectorManager);
        if (topDocs.totalHits.value < totalHitsThreshold)
        {
            AssertEquals(TotalHits.Relation.EQUAL_TO, topDocs.totalHits.relation);
            AssertEquals(22, topDocs.totalHits.value);
        }
        else if (searcher.GetSlices().Length == 1)
        {
            // The relation changes only once a single collector has counted more hits than the
            // threshold. With several slices each collector may see too few hits for that, and the
            // count then stays exact.
            AssertEquals(TotalHits.Relation.GREATER_THAN_OR_EQUAL_TO, topDocs.totalHits.relation);
        }

        // All docs must have the same score
        for (int i = 0; i < topDocs.scoreDocs.Length; ++i)
        {
            AssertEquals(topDocs.scoreDocs[0].score, topDocs.scoreDocs[i].score, 0.0F);
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    public virtual void TestMergeImpacts()
    {
        DummyImpactsEnum impacts1 = new DummyImpactsEnum();
        impacts1.Reset(42, new Lucene.Codecs.Impact[][] { new Lucene.Codecs.Impact[] { new Lucene.Codecs.Impact(3, 10), new Lucene.Codecs.Impact(5, 12), new Lucene.Codecs.Impact(8, 13) }, new Lucene.Codecs.Impact[] { new Lucene.Codecs.Impact(5, 11), new Lucene.Codecs.Impact(8, 13), new Lucene.Codecs.Impact(12, 14) } }, new int[] { 110, 945 });
        DummyImpactsEnum impacts2 = new DummyImpactsEnum();
        impacts2.Reset(45, new Lucene.Codecs.Impact[][] { new Lucene.Codecs.Impact[] { new Lucene.Codecs.Impact(2, 10), new Lucene.Codecs.Impact(6, 13) }, new Lucene.Codecs.Impact[] { new Lucene.Codecs.Impact(3, 9), new Lucene.Codecs.Impact(5, 11), new Lucene.Codecs.Impact(7, 13) } }, new int[] { 90, 1000 });
        ImpactsSource mergedImpacts = SynonymQuery.MergeImpacts(new ImpactsEnum[] { impacts1, impacts2 }, new float[] { 1F, 1F });
        AssertEquals(new Lucene.Codecs.Impact[][] { new Lucene.Codecs.Impact[] { new Lucene.Codecs.Impact(5, 10), new Lucene.Codecs.Impact(7, 12), new Lucene.Codecs.Impact(14, 13) }, new Lucene.Codecs.Impact[] { new Lucene.Codecs.Impact(int.MaxValue, 1) } }, new int[] { 90, 1000 }, mergedImpacts.GetImpacts());
        ImpactsSource mergedBoostedImpacts = SynonymQuery.MergeImpacts(new ImpactsEnum[] { impacts1, impacts2 }, new float[] { 0.3F, 0.9F });
        AssertEquals(new Lucene.Codecs.Impact[][] { new Lucene.Codecs.Impact[] { new Lucene.Codecs.Impact(3, 10), new Lucene.Codecs.Impact(4, 12), new Lucene.Codecs.Impact(9, 13) }, new Lucene.Codecs.Impact[] { new Lucene.Codecs.Impact(int.MaxValue, 1) } }, new int[] { 90, 1000 }, mergedBoostedImpacts.GetImpacts());
        // docID is > the first doIdUpTo of impacts1
        impacts2.Reset(112, new Lucene.Codecs.Impact[][] { new Lucene.Codecs.Impact[] { new Lucene.Codecs.Impact(2, 10), new Lucene.Codecs.Impact(6, 13) }, new Lucene.Codecs.Impact[] { new Lucene.Codecs.Impact(3, 9), new Lucene.Codecs.Impact(5, 11), new Lucene.Codecs.Impact(7, 13) } }, new int[] { 150, 1000 });
        AssertEquals(new Lucene.Codecs.Impact[][] { new Lucene.Codecs.Impact[] { new Lucene.Codecs.Impact(3, 10), new Lucene.Codecs.Impact(5, 12), new Lucene.Codecs.Impact(8, 13) }, new Lucene.Codecs.Impact[] { new Lucene.Codecs.Impact(3, 9), new Lucene.Codecs.Impact(10, 11), new Lucene.Codecs.Impact(15, 13), new Lucene.Codecs.Impact(19, 14) } }, new int[] { 110, 945 }, mergedImpacts.GetImpacts());
        AssertEquals(new Lucene.Codecs.Impact[][] { new Lucene.Codecs.Impact[] { new Lucene.Codecs.Impact(1, 10), new Lucene.Codecs.Impact(2, 12), new Lucene.Codecs.Impact(3, 13) }, new Lucene.Codecs.Impact[] { new Lucene.Codecs.Impact(3, 9), new Lucene.Codecs.Impact(7, 11), new Lucene.Codecs.Impact(10, 13), new Lucene.Codecs.Impact(11, 14) } }, new int[] { 110, 945 }, mergedBoostedImpacts.GetImpacts());
    }

    private static void AssertEquals(Lucene.Codecs.Impact[][] impacts, int[] docIdUpTo, Impacts actual)
    {
        AssertEquals(impacts.Length, actual.NumLevels());
        for (int i = 0; i < impacts.Length; ++i)
        {
            AssertEquals(docIdUpTo[i], actual.GetDocIdUpTo(i));
            AssertEquals(DummyArrays.AsList(impacts[i]), CopyOf(actual.GetImpacts(i)));
        }
    }

    private static IList<Lucene.Codecs.Impact> CopyOf(FreqAndNormBuffer buffer)
    {
        IList<Lucene.Codecs.Impact> copy = new List<Lucene.Codecs.Impact>();
        for (int i = 0; i < buffer.size; ++i)
        {
            copy.Add(new Lucene.Codecs.Impact(buffer.freqs[i], buffer.norms[i]));
        }

        return copy;
    }

    private class DummyImpactsEnum : ImpactsEnum
    {
        private int docID;
        private Lucene.Codecs.Impact[][] impacts;
        private int[] docIdUpTo;
        internal virtual void Reset(int docID, Lucene.Codecs.Impact[][] impacts, int[] docIdUpTo)
        {
            this.docID = docID;
            this.impacts = impacts;
            this.docIdUpTo = docIdUpTo;
        }

        public override void AdvanceShallow(int target)
        {
            throw new NotSupportedException();
        }

        public override Impacts GetImpacts()
        {
            return new AnonymousImpacts(this);
        }

        private sealed class AnonymousImpacts : Impacts
        {
            public override int NumLevels()
            {
                return this.pclass.impacts.Length;
            }

            public override int GetDocIdUpTo(int level)
            {
                return this.pclass.docIdUpTo[level];
            }

            public override FreqAndNormBuffer GetImpacts(int level)
            {
                FreqAndNormBuffer buffer = new FreqAndNormBuffer();
                DummyArrays.Stream(this.pclass.impacts[level]).ForEach(((impact) => buffer.Add(impact.freq, impact.norm)));
                return buffer;
            }

            private readonly DummyImpactsEnum pclass;
            public AnonymousImpacts(DummyImpactsEnum pclass)
            {
                this.pclass = pclass;
            }
        }

        public override int Freq()
        {
            throw new NotSupportedException();
        }

        public override int NextPosition()
        {
            throw new NotSupportedException();
        }

        public override int StartOffset()
        {
            throw new NotSupportedException();
        }

        public override int EndOffset()
        {
            throw new NotSupportedException();
        }

        public override BytesRef GetPayload()
        {
            throw new NotSupportedException();
        }

        public override int DocID()
        {
            return docID;
        }

        public override int NextDoc()
        {
            throw new NotSupportedException();
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override long Cost()
        {
            throw new NotSupportedException();
        }
    }

    public virtual void TestRandomTopDocs()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        int numDocs = TEST_NIGHTLY ? AtLeast(128 * 8 * 8 * 3) : AtLeast(100); // at night, make sure some terms have skip data
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            int numValues = Random().NextInt(1 << Random().NextInt(5));
            int start = Random().NextInt(10);
            for (int j = 0; j < numValues; ++j)
            {
                int freq = TestUtil.NextInt(Random(), 1, 1 << Random().NextInt(3));
                for (int k = 0; k < freq; ++k)
                {
                    doc.Add(new TextField("foo", Convert.ToString(start + j), Field.Store.NO));
                }
            }

            w.AddDocument(doc);
        }

        IndexReader reader = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        for (int term1 = 0; term1 < 15; ++term1)
        {
            int term2;
            do
            {
                term2 = Random().NextInt(15);
            }
            while (term1 == term2);
            float boost1 = Random().NextBoolean() ? Math.Max(Random().NextFloat(), Float.MIN_NORMAL) : 1F;
            float boost2 = Random().NextBoolean() ? Math.Max(Random().NextFloat(), Float.MIN_NORMAL) : 1F;
            Query query = new SynonymQuery.Builder("foo").AddTerm(new Term("foo", Convert.ToString(term1)), boost1).AddTerm(new Term("foo", Convert.ToString(term2)), boost2).Build();
            TopScoreDocCollectorManager completeManager = new TopScoreDocCollectorManager(10, int.MaxValue); // COMPLETE
            TopScoreDocCollectorManager topScoresManager = new TopScoreDocCollectorManager(10, 1); // TOP_SCORES
            TopDocs complete = searcher.Search(query, completeManager);
            TopDocs topScores = searcher.Search(query, topScoresManager);
            CheckHits.CheckEqual(query, complete.scoreDocs, topScores.scoreDocs);
            int filterTerm = Random().NextInt(15);
            Query filteredQuery = new BooleanQuery.Builder().Add(query, Occur.MUST).Add(new TermQuery(new Term("foo", Convert.ToString(filterTerm))), Occur.FILTER).Build();
            // COMPLETE
            completeManager = new TopScoreDocCollectorManager(10, int.MaxValue);
            // TOP_SCORES
            topScoresManager = new TopScoreDocCollectorManager(10, 1);
            complete = searcher.Search(filteredQuery, completeManager);
            topScores = searcher.Search(filteredQuery, topScoresManager);
            CheckHits.CheckEqual(query, complete.scoreDocs, topScores.scoreDocs);
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRewrite()
    {
        IndexSearcher searcher = new IndexSearcher(new MultiReader());
        // zero length SynonymQuery is rewritten
        SynonymQuery q = new SynonymQuery.Builder("f").Build();
        AssertTrue(q.GetTerms().IsEmpty());
        AssertEquals(searcher.Rewrite(q), MatchNoDocsQuery.INSTANCE);
        // non-boosted single term SynonymQuery is rewritten
        q = new SynonymQuery.Builder("f").AddTerm(new Term("f"), 1F).Build();
        AssertEquals(q.GetTerms().Count, 1);
        AssertEquals(searcher.Rewrite(q), new TermQuery(new Term("f")));
        // boosted single term SynonymQuery is not rewritten
        q = new SynonymQuery.Builder("f").AddTerm(new Term("f"), 0.8F).Build();
        AssertEquals(q.GetTerms().Count, 1);
        AssertEquals(searcher.Rewrite(q), q);
        // multiple term SynonymQuery is not rewritten
        q = new SynonymQuery.Builder("f").AddTerm(new Term("f"), 1F).AddTerm(new Term("f"), 1F).Build();
        AssertEquals(q.GetTerms().Count, 2);
        AssertEquals(searcher.Rewrite(q), q);
    }

    public virtual void TestSingleTermInSegmentExposesImpacts()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (DirectoryReader reader = IndexSingleTermBlocks(dir))
        {
            IndexSearcher searcher = NewSearcher(reader);
            // The pseudo term gets the stats of "a", so BM25 scores both queries the same way
            searcher.SetSimilarity(new BM25Similarity());
            LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
            // "b" is not indexed, so "a" is the only synonym in the segment
            Query query = new SynonymQuery.Builder("f").AddTerm(new Term("f", "a")).AddTerm(new Term("f", "b")).Build();
            // Weight#scorer doesn't mark the scorer as top-level, like for a clause of a BooleanQuery
            Scorer scorer = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TOP_SCORES, 1F).Scorer(context);
            Scorer termScorer = searcher.CreateWeight(new TermQuery(new Term("f", "a")), ScoreMode.TOP_SCORES, 1F).Scorer(context);
            int upTo = -1;
            do
            {
                int target = upTo + 1;
                upTo = termScorer.AdvanceShallow(target);
                AssertEquals(upTo, scorer.AdvanceShallow(target));
                AssertEquals(termScorer.GetMaxScore(upTo), scorer.GetMaxScore(upTo), 0F);
            }
            while (upTo != DocIdSetIterator.NO_MORE_DOCS);
        }
    }

    public virtual void TestSingleTermInSegmentSkipsNonCompetitiveBlocks()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (DirectoryReader reader = IndexSingleTermBlocks(dir))
        {
            IndexSearcher searcher = NewSearcher(reader);
            searcher.SetSimilarity(new BM25Similarity());
            LeafReaderContext context = searcher.GetIndexReader().Leaves()[0];
            int docFreq = context.Reader().DocFreq(new Term("f", "a"));
            // A boost below 1 wraps the term scorer in FreqBoostTermScorer
            foreach (float boost in new float[] { 1F, 0.5F })
            {
                Query query = new SynonymQuery.Builder("f").AddTerm(new Term("f", "a"), boost).AddTerm(new Term("f", "b")).Build();
                Weight weight = searcher.CreateWeight(searcher.Rewrite(query), ScoreMode.TOP_SCORES, 1F);
                ScorerSupplier supplier = weight.ScorerSupplier(context);
                supplier.SetTopLevelScoringClause();
                Scorer scorer = supplier.Get(long.MaxValue);
                DocIdSetIterator iterator = scorer.GetEnumerator();
                AssertEquals(0, iterator.NextDoc());
                // Doc 0 has the top score, so the blocks where every doc has "a" once can't compete
                scorer.SetMinCompetitiveScore(MathUtils.NextUp(scorer.Score()));
                int numVisited = 1;
                while (iterator.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
                {
                    numVisited++;
                }

                AssertTrue("visited " + numVisited + " of " + docFreq + " docs", numVisited < docFreq);

                CheckHits.CheckTopScores(Random(), query, searcher);
            }
        }
    }

    // The 2048 docs that contain "a" make 8 full postings blocks with the default codec. The first
    // 10 docs contain "a" 10 times and all others once, so only the first block has top hits.
    private static DirectoryReader IndexSingleTermBlocks(Lucene.Store.Directory dir)
    {
        // Without norms, scores only depend on the frequency of "a"
        FieldType ft = new FieldType(TextField.TYPE_NOT_STORED);
        ft.SetOmitNorms(true);
        // The default codec writes impacts for every block, unlike some random postings formats.
        // LogMergePolicy keeps docs in insertion order when merging down to one segment.
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig().SetCodec(TestUtil.GetDefaultCodec()).SetMergePolicy(NewLogMergePolicy());
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc))
        {
            for (int i = 0; i < 2048; ++i)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new Lucene.Document.Field("f", i < 10 ? "a ".Repeat(10) : "a", ft));
                w.AddDocument(doc);
            }

            w.ForceMerge(1);
        }

        return DirectoryReader.Open(dir);
    }
}
