using Lucene.Codecs.Lucene90;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Search;

[LuceneTestCase.SuppressCodecs("SimpleText")]
public class TestDoubleValuesSource : LuceneTestCase
{
    private static readonly double LeastDoubleValue = 45.72;
    private static Directory dir;
    private static IndexReader reader;
    private static IndexSearcher searcher;

    private static Directory skipIndexDir;
    private static DirectoryReader skipIndexReader;

    public TestDoubleValuesSource()
    {
        dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        int numDocs;
        if (TestNightly)
        {
            numDocs = TestUtil.NextInt(Random(), 2049, 4000);
        }
        else
        {
            numDocs = AtLeast(546);
        }

        for (int i = 0; i < numDocs; i++)
        {
            Document document = new Document();
            document.Add(NewTextField("english", English.IntToEnglish(i), Field.Store.No));
            document.Add(NewTextField("oddeven", (i % 2 == 0) ? "even" : "odd", Field.Store.No));
            document.Add(new NumericDocValuesField("int", Random().NextInt()));
            document.Add(new NumericDocValuesField("long", Random().NextLong()));
            document.Add(new FloatDocValuesField("float", Random().NextFloat()));
            document.Add(new DoubleDocValuesField("double", Random().NextDouble()));
            if (i == 545)
                document.Add(new DoubleDocValuesField("onefield", LeastDoubleValue));
            iw.AddDocument(document);
        }

        reader = iw.GetReader();
        iw.Dispose();
        searcher = NewSearcher(reader);

        skipIndexDir = IndexWithSkipIndex();
        skipIndexReader = new AssertingDirectoryReader(DirectoryReader.Open(skipIndexDir));
    }

    public override void Dispose()
    {
        base.Dispose();
        reader.Dispose();
        dir.Dispose();
        skipIndexReader.Dispose();
        skipIndexDir.Dispose();
        searcher = null;
        reader = null;
        dir = null;
        skipIndexReader = null;
        skipIndexDir = null;
    }

    public virtual void TestSortMissingZeroDefault()
    {
        DoubleValuesSource onefield = DoubleValuesSource.FromDoubleField("onefield");
        // sort decreasing
        TopDocs results = searcher.Search(MatchAllDocsQuery.Instance, 1, new Sort(onefield.GetSortField(true)));
        FieldDoc first = (FieldDoc)results.scoreDocs[0];
        AssertEquals(LeastDoubleValue, first.fields.GetValue(0));
        // sort increasing
        results = searcher.Search(MatchAllDocsQuery.Instance, 1, new Sort(onefield.GetSortField(false)));
        first = (FieldDoc)results.scoreDocs[0];
        AssertEquals(0D, first.fields.GetValue(0));
    }

    public virtual void TestSortMissingExplicit()
    {
        DoubleValuesSource onefield = DoubleValuesSource.FromDoubleField("onefield");
        // sort decreasing, missing last
        SortField oneFieldSort = onefield.GetSortField(true, double.Epsilon);
        TopDocs results = searcher.Search(MatchAllDocsQuery.Instance, 1, new Sort(oneFieldSort));
        FieldDoc first = (FieldDoc)results.scoreDocs[0];
        AssertEquals(LeastDoubleValue, first.fields.GetValue(0));
        // sort increasing, missing last
        oneFieldSort = onefield.GetSortField(false, double.MaxValue);
        results = searcher.Search(MatchAllDocsQuery.Instance, 1, new Sort(oneFieldSort));
        first = (FieldDoc)results.scoreDocs[0];
        AssertEquals(LeastDoubleValue, first.fields.GetValue(0));
    }

    public virtual void TestSimpleFieldEquivalences()
    {
        CheckSorts(MatchAllDocsQuery.Instance, new Sort(new SortField("int", SortFieldType.Int, Random().NextBoolean())));
        CheckSorts(MatchAllDocsQuery.Instance, new Sort(new SortField("long", SortFieldType.Long, Random().NextBoolean())));
        CheckSorts(MatchAllDocsQuery.Instance, new Sort(new SortField("float", SortFieldType.Float, Random().NextBoolean())));
        CheckSorts(MatchAllDocsQuery.Instance, new Sort(new SortField("double", SortFieldType.Double, Random().NextBoolean())));
    }

    public virtual void TestHashCodeAndEquals()
    {
        DoubleValuesSource vs1 = DoubleValuesSource.FromDoubleField("double");
        DoubleValuesSource vs2 = DoubleValuesSource.FromDoubleField("double");
        AssertEquals(vs1, vs2);
        AssertEquals(vs1.GetHashCode(), vs2.GetHashCode());
        DoubleValuesSource v3 = DoubleValuesSource.FromLongField("long");
        AssertFalse(vs1.Equals(v3));
        AssertEquals(DoubleValuesSource.Constant(5), DoubleValuesSource.Constant(5));
        AssertEquals(DoubleValuesSource.Constant(5).GetHashCode(), DoubleValuesSource.Constant(5).GetHashCode());
        AssertFalse(DoubleValuesSource.Constant(5).Equals(DoubleValuesSource.Constant(6)));
        AssertEquals(DoubleValuesSource.Scores, DoubleValuesSource.Scores);
        AssertFalse(DoubleValuesSource.Constant(5).Equals(DoubleValuesSource.Scores));
    }

    public virtual void TestSimpleFieldSortables()
    {
        int n = AtLeast(4);
        for (int i = 0; i < n; i++)
        {
            Sort sort = RandomSort();
            CheckSorts(MatchAllDocsQuery.Instance, sort);
            CheckSorts(new TermQuery(new Term("english", "one")), sort);
        }
    }

    internal virtual Sort RandomSort()
    {
        bool reversed = Random().NextBoolean();
        SortField[] fields = new SortField[]
        {
            new SortField("int", SortFieldType.Int, reversed),
            new SortField("long", SortFieldType.Long, reversed),
            new SortField("float", SortFieldType.Float, reversed),
            new SortField("double", SortFieldType.Double, reversed),
            new SortField("score", SortFieldType.Score)
        };
        Collections.Shuffle(Arrays.AsList(fields), Random());
        int numSorts = TestUtil.NextInt(Random(), 1, fields.Length);
        return new Sort(ArrayUtil.CopyOfSubArray(fields, 0, numSorts));
    }

    // Take a Sort, and replace any field sorts with Sortables
    internal virtual Sort ConvertSortToSortable(Sort sort)
    {
        SortField[] original = sort.GetSort();
        SortField[] mutated = new SortField[original.Length];
        for (int i = 0; i < mutated.Length; i++)
        {
            if (Random().NextInt(3) > 0)
            {
                SortField s = original[i];
                bool reverse = s.GetType() == SortFieldType.Score || s.GetReverse();
                switch (s.GetType())
                {
                    case SortFieldType.Int:
                        mutated[i] = DoubleValuesSource.FromIntField(s.GetField()).GetSortField(reverse);
                        break;
                    case SortFieldType.Long:
                        mutated[i] = DoubleValuesSource.FromLongField(s.GetField()).GetSortField(reverse);
                        break;
                    case SortFieldType.Float:
                        mutated[i] = DoubleValuesSource.FromFloatField(s.GetField()).GetSortField(reverse);
                        break;
                    case SortFieldType.Double:
                        mutated[i] = DoubleValuesSource.FromDoubleField(s.GetField()).GetSortField(reverse);
                        break;
                    case SortFieldType.Score:
                        mutated[i] = DoubleValuesSource.Scores.GetSortField(reverse);
                        break;
                    case SortFieldType.Custom:
                    case SortFieldType.Doc:
                    case SortFieldType.Rewriteable:
                    case SortFieldType.String:
                    case SortFieldType.StringVal:
                    default:
                        mutated[i] = original[i];
                        break;
                }
            }
            else
            {
                mutated[i] = original[i];
            }
        }

        return new Sort(mutated);
    }

    internal virtual void CheckSorts(Query query, Sort sort)
    {
        int size = TestUtil.NextInt(Random(), 1, searcher.GetIndexReader().MaxDoc() / 5);
        TopDocs expected = searcher.Search(query, size, sort, Random().NextBoolean());
        Sort mutatedSort = ConvertSortToSortable(sort);
        TopDocs actual = searcher.Search(query, size, mutatedSort, Random().NextBoolean());
        CheckHits.CheckEqual(query, expected.scoreDocs, actual.scoreDocs);
        if (size < actual.totalHits.value)
        {
            expected = searcher.SearchAfter(expected.scoreDocs[size - 1], query, size, sort);
            actual = searcher.SearchAfter(actual.scoreDocs[size - 1], query, size, mutatedSort);
            CheckHits.CheckEqual(query, expected.scoreDocs, actual.scoreDocs);
        }
    }

    internal static readonly Query[] testQueries = new Query[]
    {
        MatchAllDocsQuery.Instance,
        new TermQuery(new Term("oddeven", "odd")),
        new BooleanQuery.Builder().Add(new TermQuery(new Term("english", "one")), Occur.Must).Add(new TermQuery(new Term("english", "two")), Occur.Must).Build()
    };
    public virtual void TestExplanations()
    {
        foreach (Query q in testQueries)
        {
            TestExplanations(q, DoubleValuesSource.FromQuery(new TermQuery(new Term("english", "one"))));
            TestExplanations(q, DoubleValuesSource.FromIntField("int"));
            TestExplanations(q, DoubleValuesSource.FromLongField("long"));
            TestExplanations(q, DoubleValuesSource.FromFloatField("float"));
            TestExplanations(q, DoubleValuesSource.FromDoubleField("double"));
            TestExplanations(q, DoubleValuesSource.FromDoubleField("onefield"));
            TestExplanations(q, DoubleValuesSource.Constant(5.45));
        }
    }

    private void TestExplanations(Query q, DoubleValuesSource vs)
    {
        DoubleValuesSource rewritten = vs.Rewrite(searcher);
        searcher.Search(q, new AnonymousCollectorManager(vs, rewritten, q));
    }

    private sealed class AnonymousSimpleCollector : SimpleCollector
    {
        internal DoubleValues v;
        internal LeafReaderContext ctx;
        private DoubleValuesSource vs;
        private DoubleValuesSource rewritten;
        private readonly Query q;

        public AnonymousSimpleCollector(DoubleValuesSource vs, DoubleValuesSource rewritten, Query q)
        {
            this.vs = vs;
            this.rewritten = rewritten;
            this.q = q;
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            this.ctx = context;
        }

        public override void SetScorer(Scorable scorer)
        {
            this.v = rewritten.GetValues(this.ctx, DoubleValuesSource.FromScorer(scorer));
        }

        public override void Collect(int doc)
        {
            Explanation scoreExpl = searcher.Explain(q, ctx.docBase + doc);
            if (this.v.AdvanceExact(doc))
            {
                CheckHits.VerifyExplanation("", doc, (float)v.DoubleValue(), true, rewritten.Explain(ctx, doc, scoreExpl));
            }
            else
            {
                AssertFalse(rewritten.Explain(ctx, doc, scoreExpl).IsMatch());
            }
        }

        public override ScoreMode ScoreMode()
        {
            return vs.NeedsScores() ? Search.ScoreMode.Complete : Search.ScoreMode.CompleteNoScores;
        }
    }

    private sealed class AnonymousCollectorManager : ICollectorManager<SimpleCollector, JavaVoid>
    {
        private DoubleValuesSource vs;
        private DoubleValuesSource rewritten;
        private readonly Query q;

        public AnonymousCollectorManager(DoubleValuesSource vs, DoubleValuesSource rewritten, Query q)
        {
            this.vs = vs;
            this.rewritten = rewritten;
            this.q = q;
        }

        public SimpleCollector NewCollector()
        {
            return new AnonymousSimpleCollector(vs, rewritten, q);
        }

        public JavaVoid Reduce(ICollection<SimpleCollector> collectors)
        {
            return null;
        }
    }

    public virtual void TestQueryDoubleValuesSource()
    {
        Query iteratingQuery = new TermQuery(new Term("english", "two"));
        Query approximatingQuery = new PhraseQuery.Builder().Add(new Term("english", "hundred"), 0).Add(new Term("english", "one"), 1).Build();
        DoTestQueryDoubleValuesSources(iteratingQuery);
        DoTestQueryDoubleValuesSources(approximatingQuery);
    }

    public virtual void TestRewriteSame()
    {
        SortField doubleField = DoubleValuesSource.Constant(1.0).GetSortField(false);
        AssertSame(doubleField, doubleField.Rewrite(searcher));
    }

    private void DoTestQueryDoubleValuesSources(Query q)
    {
        DoubleValuesSource vs = DoubleValuesSource.FromQuery(q).Rewrite(searcher);
        searcher.Search(q, new AnonymousCollectorManager1(vs));
    }

    private sealed class AnonymousSimpleCollector1 : SimpleCollector
    {
        internal DoubleValues v;
        internal Scorable scorer;
        internal LeafReaderContext ctx;
        private DoubleValuesSource vs;

        public AnonymousSimpleCollector1(DoubleValuesSource vs)
        {
            this.vs = vs;
        }

        protected override void DoSetNextReader(LeafReaderContext context)
        {
            this.ctx = context;
        }

        public override void SetScorer(Scorable scorer)
        {
            this.scorer = scorer;
            this.v = vs.GetValues(this.ctx, DoubleValuesSource.FromScorer(scorer));
        }

        public override void Collect(int doc)
        {
            AssertTrue(v.AdvanceExact(doc));
            AssertEquals(scorer.Score(), v.DoubleValue(), 0.00001);
        }

        public override ScoreMode ScoreMode()
        {
            return Search.ScoreMode.Complete;
        }
    }

    private sealed class AnonymousCollectorManager1 : ICollectorManager<SimpleCollector, JavaVoid>
    {
        private DoubleValuesSource vs;

        public AnonymousCollectorManager1(DoubleValuesSource vs)
        {
            this.vs = vs;
        }

        public SimpleCollector NewCollector()
        {
            return new AnonymousSimpleCollector1(vs);
        }

        public JavaVoid Reduce(ICollection<SimpleCollector> collectors)
        {
            return null;
        }
    }

    private static Directory IndexWithSkipIndex()
    {
        Directory directory = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig();
        conf.SetCodec(TestUtil.AlwaysDocValuesFormat(new Lucene90DocValuesFormat(16)));
        conf.SetMergePolicy(NewLogMergePolicy()); // we rely on docids following indexing order
        using (IndexWriter writer = new IndexWriter(directory, conf))
        {
            for (int i = 0; i < 200; i++)
            {
                Document doc = new Document();
                doc.Add(NumericDocValuesField.IndexedField("field", i));
                writer.AddDocument(doc);
            }

            writer.ForceMerge(1);
        }

        return directory;
    }

    private static DoubleValues SkipIndexValues()
    {
        LeafReaderContext context = skipIndexReader.Leaves()[0];
        return DoubleValuesSource.FromLongField("field").GetValues(context, null);
    }

    public virtual void TestAdvanceShallow()
    {
        DoubleValues values = SkipIndexValues();
        int blockEnd = values.AdvanceShallow(0);
        AssertEquals(blockEnd, values.AdvanceShallow(blockEnd));
        AssertTrue(values.AdvanceShallow(blockEnd + 1) > blockEnd);
    }

    public virtual void TestMaxScoreBeyondTheCurrentBlock()
    {
        DoubleValues values = SkipIndexValues();
        int upTo = values.AdvanceShallow(0) + 1;
        AssertTrue(values.AdvanceExact(upTo));
        double score = values.DoubleValue();
        AssertTrue(values.GetMinScore(upTo) <= score);
        AssertTrue(score <= values.GetMaxScore(upTo));

        AssertEquals(float.PositiveInfinity, values.GetMaxScore(DocIdSetIterator.NoMoreDocs), 0f);
        AssertEquals(float.NegativeInfinity, values.GetMinScore(DocIdSetIterator.NoMoreDocs), 0f);
    }

    public virtual void TestMaxScoreOfValueNotRepresentableAsFloat()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig conf = NewIndexWriterConfig();
            conf.SetCodec(TestUtil.AlwaysDocValuesFormat(new Lucene90DocValuesFormat(16)));
            using (IndexWriter writer = new IndexWriter(dir, conf))
            {
                Document doc = new Document();
                // the nearest float to 2^24 + 1 is 2^24, which is less than the value
                doc.Add(NumericDocValuesField.IndexedField("field", (1L << 24) + 1));
                writer.AddDocument(doc);
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                DoubleValues values = DoubleValuesSource.FromLongField("field").GetValues(reader.Leaves()[0], null);
                int upTo = values.AdvanceShallow(0);
                AssertTrue(values.AdvanceExact(0));
                double value = values.DoubleValue();
                float maxScore = values.GetMaxScore(upTo);
                AssertTrue("value=" + JavaText.Format(value) + " maxScore=" + JavaText.Format(maxScore), value <= maxScore);
            }
        }
    }

    public virtual void TestMaxScoreWithDefaultValue()
    {
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig conf = NewIndexWriterConfig();
            conf.SetCodec(TestUtil.AlwaysDocValuesFormat(new Lucene90DocValuesFormat(16)));
            conf.SetMergePolicy(NewLogMergePolicy());
            using (IndexWriter writer = new IndexWriter(dir, conf))
            {
                for (int i = 0; i < 3; i++)
                {
                    Document doc = new Document();
                    if (i != 1)
                    {
                        doc.Add(NumericDocValuesField.IndexedField("field", 5));
                    }

                    writer.AddDocument(doc);
                }

                writer.ForceMerge(1);
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                DoubleValues values = DoubleValues.WithDefault(DoubleValuesSource.FromLongField("field").GetValues(reader.Leaves()[0], null), 1000);
                values.AdvanceShallow(0);
                float maxScore = values.GetMaxScore(2);
                for (int doc = 0; doc < 3; ++doc)
                {
                    AssertTrue(values.AdvanceExact(doc));
                    double value = values.DoubleValue();
                    AssertTrue("doc=" + doc + " value=" + JavaText.Format(value) + " maxScore=" + JavaText.Format(maxScore), value <= maxScore);
                }
            }
        }
    }

    public virtual void TestMaxScoreAfterTheSkipperIsExhausted()
    {
        DoubleValues values = SkipIndexValues();
        values.AdvanceShallow(0);

        AssertEquals(DocIdSetIterator.NoMoreDocs, values.AdvanceShallow(DocIdSetIterator.NoMoreDocs));
        AssertEquals(float.PositiveInfinity, values.GetMaxScore(DocIdSetIterator.NoMoreDocs), 0f);
        AssertEquals(float.NegativeInfinity, values.GetMinScore(DocIdSetIterator.NoMoreDocs), 0f);
    }
}
