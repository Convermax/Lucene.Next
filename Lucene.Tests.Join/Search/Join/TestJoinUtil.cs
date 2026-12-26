using System.Globalization;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Packed;

namespace Lucene.Search.Join;

public class TestJoinUtil : LuceneTestCase
{
    public virtual void TestSimple()
    {
        string idField = "id";
        string toField = "productId";

        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);

        // 0
        Document doc = new Document();
        doc.Add(new TextField("description", "random text", Field.Store.No));
        doc.Add(new TextField("name", "name1", Field.Store.No));
        doc.Add(new TextField(idField, "1", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("1")));
        w.AddDocument(doc);

        // 1
        doc = new Document();
        doc.Add(new TextField("price", "10.0", Field.Store.No));
        doc.Add(new TextField(idField, "2", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("2")));
        doc.Add(new TextField(toField, "1", Field.Store.No));
        doc.Add(new SortedDocValuesField(toField, new BytesRef("1")));
        w.AddDocument(doc);

        // 2
        doc = new Document();
        doc.Add(new TextField("price", "20.0", Field.Store.No));
        doc.Add(new TextField(idField, "3", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("3")));
        doc.Add(new TextField(toField, "1", Field.Store.No));
        doc.Add(new SortedDocValuesField(toField, new BytesRef("1")));
        w.AddDocument(doc);

        // 3
        doc = new Document();
        doc.Add(new TextField("description", "more random text", Field.Store.No));
        doc.Add(new TextField("name", "name2", Field.Store.No));
        doc.Add(new TextField(idField, "4", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("4")));
        w.AddDocument(doc);
        w.Commit();

        // 4
        doc = new Document();
        doc.Add(new TextField("price", "10.0", Field.Store.No));
        doc.Add(new TextField(idField, "5", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("5")));
        doc.Add(new TextField(toField, "4", Field.Store.No));
        doc.Add(new SortedDocValuesField(toField, new BytesRef("4")));
        w.AddDocument(doc);

        // 5
        doc = new Document();
        doc.Add(new TextField("price", "20.0", Field.Store.No));
        doc.Add(new TextField(idField, "6", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("6")));
        doc.Add(new TextField(toField, "4", Field.Store.No));
        doc.Add(new SortedDocValuesField(toField, new BytesRef("4")));
        w.AddDocument(doc);

        IndexSearcher indexSearcher = new IndexSearcher(w.GetReader());
        w.Dispose();

        // Search for product
        Query joinQuery = JoinUtil.CreateJoinQuery(idField, false, toField, new TermQuery(new Term("name", "name2")), indexSearcher, ScoreMode.None);

        TopDocs result = indexSearcher.Search(joinQuery, 10);
        AssertEquals(2, result.TotalHits.Value);
        AssertEquals(4, result.ScoreDocs[0].Doc);
        AssertEquals(5, result.ScoreDocs[1].Doc);

        joinQuery = JoinUtil.CreateJoinQuery(idField, false, toField, new TermQuery(new Term("name", "name1")), indexSearcher, ScoreMode.None);
        result = indexSearcher.Search(joinQuery, 10);
        AssertEquals(2, result.TotalHits.Value);
        AssertEquals(1, result.ScoreDocs[0].Doc);
        AssertEquals(2, result.ScoreDocs[1].Doc);

        // Search for offer
        joinQuery = JoinUtil.CreateJoinQuery(toField, false, idField, new TermQuery(new Term("id", "5")), indexSearcher, ScoreMode.None);
        result = indexSearcher.Search(joinQuery, 10);
        AssertEquals(1, result.TotalHits.Value);
        AssertEquals(3, result.ScoreDocs[0].Doc);

        indexSearcher.IndexReader.Dispose();
        dir.Dispose();
    }

    public virtual void TestSimpleOrdinalsJoin()
    {
        string idField = "id";
        string productIdField = "productId";
        // A field indicating to what type a document belongs, which is then used to distinguish between
        // documents during joining.
        string typeField = "type";
        // A single sorted doc values field that holds the join values for all document types.
        // Typically during indexing a schema will automatically create this field with the values
        string joinField = idField + productIdField;

        Directory dir = NewDirectory();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));

        // 0
        Document doc = new Document();
        doc.Add(new TextField(idField, "1", Field.Store.No));
        doc.Add(new TextField(typeField, "product", Field.Store.No));
        doc.Add(new TextField("description", "random text", Field.Store.No));
        doc.Add(new TextField("name", "name1", Field.Store.No));
        doc.Add(new SortedDocValuesField(joinField, new BytesRef("1")));
        w.AddDocument(doc);

        // 1
        doc = new Document();
        doc.Add(new TextField(productIdField, "1", Field.Store.No));
        doc.Add(new TextField(typeField, "price", Field.Store.No));
        doc.Add(new TextField("price", "10.0", Field.Store.No));
        doc.Add(new SortedDocValuesField(joinField, new BytesRef("1")));
        w.AddDocument(doc);

        // 2
        doc = new Document();
        doc.Add(new TextField(productIdField, "1", Field.Store.No));
        doc.Add(new TextField(typeField, "price", Field.Store.No));
        doc.Add(new TextField("price", "20.0", Field.Store.No));
        doc.Add(new SortedDocValuesField(joinField, new BytesRef("1")));
        w.AddDocument(doc);

        // 3
        doc = new Document();
        doc.Add(new TextField(idField, "2", Field.Store.No));
        doc.Add(new TextField(typeField, "product", Field.Store.No));
        doc.Add(new TextField("description", "more random text", Field.Store.No));
        doc.Add(new TextField("name", "name2", Field.Store.No));
        doc.Add(new SortedDocValuesField(joinField, new BytesRef("2")));
        w.AddDocument(doc);
        w.Commit();

        // 4
        doc = new Document();
        doc.Add(new TextField(productIdField, "2", Field.Store.No));
        doc.Add(new TextField(typeField, "price", Field.Store.No));
        doc.Add(new TextField("price", "10.0", Field.Store.No));
        doc.Add(new SortedDocValuesField(joinField, new BytesRef("2")));
        w.AddDocument(doc);

        // 5
        doc = new Document();
        doc.Add(new TextField(productIdField, "2", Field.Store.No));
        doc.Add(new TextField(typeField, "price", Field.Store.No));
        doc.Add(new TextField("price", "20.0", Field.Store.No));
        doc.Add(new SortedDocValuesField(joinField, new BytesRef("2")));
        w.AddDocument(doc);

        IndexSearcher indexSearcher = NewSearcher(w.GetReader());
        w.Dispose();

        IndexReader r = indexSearcher.IndexReader;
        SortedDocValues[] values = new SortedDocValues[r.Leaves.Count];
        for (int i = 0; i < values.Length; i++)
        {
            LeafReader leafReader = r.Leaves[i].Reader;
            values[i] = DocValues.GetSorted(leafReader, joinField);
        }

        OrdinalMap ordinalMap = OrdinalMap.Build(null, values, PackedInts.Default);

        Query toQuery = new TermQuery(new Term(typeField, "price"));
        Query fromQuery = new TermQuery(new Term("name", "name2"));
        // Search for product and return prices
        Query joinQuery = JoinUtil.CreateJoinQuery(joinField, fromQuery, toQuery, indexSearcher, ScoreMode.None, ordinalMap);
        TopDocs result = indexSearcher.Search(joinQuery, 10);
        AssertEquals(2, result.TotalHits.Value);
        AssertEquals(4, result.ScoreDocs[0].Doc);
        AssertEquals(5, result.ScoreDocs[1].Doc);

        fromQuery = new TermQuery(new Term("name", "name1"));
        joinQuery = JoinUtil.CreateJoinQuery(joinField, fromQuery, toQuery, indexSearcher, ScoreMode.None, ordinalMap);
        result = indexSearcher.Search(joinQuery, 10);
        AssertEquals(2, result.TotalHits.Value);
        AssertEquals(1, result.ScoreDocs[0].Doc);
        AssertEquals(2, result.ScoreDocs[1].Doc);

        // Search for prices and return products
        fromQuery = new TermQuery(new Term("price", "20.0"));
        toQuery = new TermQuery(new Term(typeField, "product"));
        joinQuery = JoinUtil.CreateJoinQuery(joinField, fromQuery, toQuery, indexSearcher, ScoreMode.None, ordinalMap);
        result = indexSearcher.Search(joinQuery, 10);
        AssertEquals(2, result.TotalHits.Value);
        AssertEquals(0, result.ScoreDocs[0].Doc);
        AssertEquals(3, result.ScoreDocs[1].Doc);

        indexSearcher.IndexReader.Dispose();
        dir.Dispose();
    }

    public virtual void TestOrdinalsJoinExplainNoMatches()
    {
        string idField = "id";
        string productIdField = "productId";
        // A field indicating to what type a document belongs, which is then used to distinguish between
        // documents during joining.
        string typeField = "type";
        // A single sorted doc values field that holds the join values for all document types.
        // Typically during indexing a schema will automatically create this field with the values
        string joinField = idField + productIdField;

        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));

        // 0
        Document doc = new Document();
        doc.Add(new TextField(idField, "1", Field.Store.No));
        doc.Add(new TextField(typeField, "product", Field.Store.No));
        doc.Add(new TextField("description", "random text", Field.Store.No));
        doc.Add(new TextField("name", "name1", Field.Store.No));
        doc.Add(new SortedDocValuesField(joinField, new BytesRef("1")));
        w.AddDocument(doc);

        // 1
        doc = new Document();
        doc.Add(new TextField(idField, "2", Field.Store.No));
        doc.Add(new TextField(typeField, "product", Field.Store.No));
        doc.Add(new TextField("description", "random text", Field.Store.No));
        doc.Add(new TextField("name", "name2", Field.Store.No));
        doc.Add(new SortedDocValuesField(joinField, new BytesRef("2")));
        w.AddDocument(doc);

        // 2
        doc = new Document();
        doc.Add(new TextField(productIdField, "1", Field.Store.No));
        doc.Add(new TextField(typeField, "price", Field.Store.No));
        doc.Add(new TextField("price", "10.0", Field.Store.No));
        doc.Add(new SortedDocValuesField(joinField, new BytesRef("1")));
        w.AddDocument(doc);

        // 3
        doc = new Document();
        doc.Add(new TextField(productIdField, "2", Field.Store.No));
        doc.Add(new TextField(typeField, "price", Field.Store.No));
        doc.Add(new TextField("price", "20.0", Field.Store.No));
        doc.Add(new SortedDocValuesField(joinField, new BytesRef("1")));
        w.AddDocument(doc);

        if (Random().NextBoolean())
        {
            w.Flush();
        }

        // 4
        doc = new Document();
        doc.Add(new TextField(productIdField, "3", Field.Store.No));
        doc.Add(new TextField(typeField, "price", Field.Store.No));
        doc.Add(new TextField("price", "5.0", Field.Store.No));
        doc.Add(new SortedDocValuesField(joinField, new BytesRef("2")));
        w.AddDocument(doc);

        // 5
        doc = new Document();
        doc.Add(new TextField("field", "value", Field.Store.No));
        w.AddDocument(doc);

        IndexReader r = DirectoryReader.Open(w);
        IndexSearcher indexSearcher = NewSearcher(r);
        SortedDocValues[] values = new SortedDocValues[r.Leaves.Count];
        for (int i = 0; i < values.Length; i++)
        {
            LeafReader leafReader = r.Leaves[i].Reader;
            values[i] = DocValues.GetSorted(leafReader, joinField);
        }

        OrdinalMap ordinalMap = OrdinalMap.Build(null, values, PackedInts.Default);

        Query toQuery = new TermQuery(new Term("price", "5.0"));
        Query fromQuery = new TermQuery(new Term("name", "name2"));

        foreach (ScoreMode scoreMode in Enum.GetValues<ScoreMode>())
        {
            Query joinQuery = JoinUtil.CreateJoinQuery(joinField, fromQuery, toQuery, indexSearcher, scoreMode, ordinalMap);
            TopDocs result = indexSearcher.Search(joinQuery, 10);
            AssertEquals(1, result.TotalHits.Value);
            AssertEquals(4, result.ScoreDocs[0].Doc); // doc with price: 5.0
            Explanation explanation = indexSearcher.Explain(joinQuery, 4);
            AssertTrue(explanation.IsMatch);
            AssertEquals(explanation.Description, "A match, join value 2");

            explanation = indexSearcher.Explain(joinQuery, 3);
            AssertFalse(explanation.IsMatch);
            AssertEquals(explanation.Description, "Not a match, join value 1");

            explanation = indexSearcher.Explain(joinQuery, 5);
            AssertFalse(explanation.IsMatch);
            AssertEquals(explanation.Description, "Not a match");
        }

        w.Dispose();
        indexSearcher.IndexReader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandomOrdinalsJoin()
    {
        int nDocs = AtLeast(100);
        IndexIterationContext context = CreateContext(nDocs, false, true);
        int searchIters = AtLeast(1);
        IndexSearcher indexSearcher = context.searcher;
        for (int i = 0; i < searchIters; i++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("search iter=" + i);
            }

            int r = Random().NextInt(context.randomUniqueValues.Length);
            bool from = context.randomFrom[r];
            string randomValue = context.randomUniqueValues[r];
            BitSet expectedResult = CreateExpectedResult(randomValue, from, indexSearcher.IndexReader, context);
            Query actualQuery = new TermQuery(new Term("value", randomValue));
            if (Verbose)
            {
                JavaSystem.Out.Println("actualQuery=" + actualQuery);
            }

            ScoreMode scoreMode = Enum.GetValues<ScoreMode>()[Random().NextInt(Enum.GetValues<ScoreMode>().Length)];
            if (Verbose)
            {
                JavaSystem.Out.Println("scoreMode=" + scoreMode.Name());
            }

            Query joinQuery;
            if (from)
            {
                BooleanQuery.Builder fromQuery = new BooleanQuery.Builder();
                fromQuery.Add(new TermQuery(new Term("type", "from")), Occur.Filter);
                fromQuery.Add(actualQuery, Occur.Must);
                Query toQuery = new TermQuery(new Term("type", "to"));
                joinQuery = JoinUtil.CreateJoinQuery("join_field", fromQuery.Build(), toQuery, indexSearcher, scoreMode, context.ordinalMap);
            }
            else
            {
                BooleanQuery.Builder fromQuery = new BooleanQuery.Builder();
                fromQuery.Add(new TermQuery(new Term("type", "to")), Occur.Filter);
                fromQuery.Add(actualQuery, Occur.Must);
                Query toQuery = new TermQuery(new Term("type", "from"));
                joinQuery = JoinUtil.CreateJoinQuery("join_field", fromQuery.Build(), toQuery, indexSearcher, scoreMode, context.ordinalMap);
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("joinQuery=" + joinQuery);
            }

            object[] searchResults = indexSearcher.Search(joinQuery, new MultiCollectorManager(WrapManager(FixedBitSetCollector.CreateManager(indexSearcher.IndexReader.MaxDoc)), WrapManager(new TopScoreDocCollectorManager(10, null, int.MaxValue))));
            BitSet actualResult = (BitSet)searchResults[0];
            AssertBitSet(expectedResult, actualResult, indexSearcher);
            TopDocs expectedTopDocs = CreateExpectedTopDocs(randomValue, from, scoreMode, context);
            TopDocs actualTopDocs = (TopDocs)searchResults[1];
            AssertTopDocs(expectedTopDocs, actualTopDocs, scoreMode, indexSearcher, joinQuery);
        }

        context.Dispose();
    }

    public virtual void TestGlobalOrdinalsJoinWithSegmentPartitions()
    {
        // Sometimes use more keys than one block of the collector's per-block locks.
        int numKeys;
        int docsPerKey;
        if (Random().NextInt(4) == 0)
        {
            numKeys = TestUtil.NextInt(Random(), 4097, 9000);
            docsPerKey = TestUtil.NextInt(Random(), 2, 3);
        }
        else
        {
            numKeys = TestUtil.NextInt(Random(), 1, 64);
            docsPerKey = TestUtil.NextInt(Random(), 16, 128);
        }

        int numDocs = numKeys * docsPerKey;
        int numPartitions = TestUtil.NextInt(Random(), 2, 6);
        using Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewLogMergePolicy();
        using (IndexWriter w = new IndexWriter(dir, iwc))
        {
            for (int i = 0; i < numDocs; i++)
            {
                w.AddDocument(new List<IIndexableField> { new SortedDocValuesField("key", new BytesRef(JavaText.Format(i % numKeys))), new NumericDocValuesField("score", TestUtil.NextInt(Random(), 1, 1000)) });
            }

            w.ForceMerge(1);
            TaskScheduler executor = TestTaskSchedulers.CreateLimited(4);
            using (DirectoryReader reader = DirectoryReader.Open(w))
            {
                AssertEquals(1, reader.Leaves.Count);
                // Partitions of the single segment, searched concurrently.
                IndexSearcher concurrent = new AnonymousIndexSearcher(numDocs, numPartitions, reader, executor);
                AssertTrue(concurrent.Slices.Length > 1);
                IndexSearcher sequential = new IndexSearcher(reader);
                Query from = NumericDocValuesScoreQuery("score");
                Query to = MatchAllDocsQuery.Instance;
                foreach (ScoreMode mode in Enum.GetValues<ScoreMode>())
                {
                    // Exact occurrence bounds: every key must be counted exactly docsPerKey times.
                    foreach (int min in new int[] { 0, docsPerKey })
                    {
                        int max = min == 0 ? int.MaxValue : docsPerKey;
                        Query expectedJoin = JoinUtil.CreateJoinQuery("key", from, to, sequential, mode, null, min, max);
                        Query actualJoin = JoinUtil.CreateJoinQuery("key", from, to, concurrent, mode, null, min, max);
                        TopDocs expected = sequential.Search(expectedJoin, numDocs, Sort.Indexorder, true);
                        TopDocs actual = concurrent.Search(actualJoin, numDocs, Sort.Indexorder, true);
                        AssertEquals(numDocs, expected.ScoreDocs.Length);
                        AssertEquals(mode.ToString() + " min=" + min, numDocs, actual.ScoreDocs.Length);
                        for (int i = 0; i < numDocs; i++)
                        {
                            AssertEquals(expected.ScoreDocs[i].Doc, actual.ScoreDocs[i].Doc);
                            if (mode != ScoreMode.None)
                            {
                                AssertEquals(mode.ToString() + " min=" + min, ((FieldDoc)expected.ScoreDocs[i]).Score, ((FieldDoc)actual.ScoreDocs[i]).Score, 0F);
                            }
                        }
                    }
                }
            }
        }
    }

    private sealed class AnonymousIndexSearcher(int numDocs, int numPartitions, DirectoryReader reader, TaskScheduler executor) : IndexSearcher(reader, executor)
    {
        protected override LeafSlice[] GetSlices(IList<LeafReaderContext> leaves)
        {
            return IndexSearcher.GetSlices(leaves, (numDocs + numPartitions - 1) / numPartitions, 1, true);
        }
    }

    public virtual void TestMinMaxScore()
    {
        string priceField = "price";
        Query priceQuery = NumericDocValuesScoreQuery(priceField);

        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Keyword, false));
        iwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);

        Dictionary<string, float> lowestScoresPerParent = new Dictionary<string, float>();
        Dictionary<string, float> highestScoresPerParent = new Dictionary<string, float>();
        int numParents = RandomNumbers.RandomIntBetween(Random(), 16, 64);
        for (int p = 0; p < numParents; p++)
        {
            string parentId = JavaText.Format(p);
            Document parentDoc = new Document();
            parentDoc.Add(new StringField("id", parentId, Field.Store.Yes));
            parentDoc.Add(new StringField("type", "to", Field.Store.No));
            parentDoc.Add(new SortedDocValuesField("join_field", new BytesRef(parentId)));
            iw.AddDocument(parentDoc);
            int numChildren = RandomNumbers.RandomIntBetween(Random(), 2, 16);
            int lowest = int.MaxValue;
            int highest = int.MinValue;
            for (int c = 0; c < numChildren; c++)
            {
                string childId = JavaText.Format(p + c);
                Document childDoc = new Document();
                childDoc.Add(new StringField("id", childId, Field.Store.Yes));
                childDoc.Add(new StringField("type", "from", Field.Store.No));
                childDoc.Add(new SortedDocValuesField("join_field", new BytesRef(parentId)));
                int price = Random().NextInt(1000);
                childDoc.Add(new NumericDocValuesField(priceField, price));
                iw.AddDocument(childDoc);
                lowest = Math.Min(lowest, price);
                highest = Math.Max(highest, price);
            }

            lowestScoresPerParent.Put(parentId, (float)lowest);
            highestScoresPerParent.Put(parentId, (float)highest);
        }

        iw.Dispose();

        IndexSearcher searcher = new IndexSearcher(DirectoryReader.Open(dir));
        SortedDocValues[] values = new SortedDocValues[searcher.IndexReader.Leaves.Count];
        foreach (LeafReaderContext leadContext in searcher.IndexReader.Leaves)
        {
            values[leadContext.Ord] = DocValues.GetSorted(leadContext.Reader, "join_field");
        }

        OrdinalMap ordinalMap = OrdinalMap.Build(null, values, PackedInts.Default);
        BooleanQuery.Builder fromQuery = new BooleanQuery.Builder();
        fromQuery.Add(priceQuery, Occur.Must);
        Query toQuery = new TermQuery(new Term("type", "to"));
        Query joinQuery = JoinUtil.CreateJoinQuery("join_field", fromQuery.Build(), toQuery, searcher, ScoreMode.Min, ordinalMap);
        TopDocs topDocs = searcher.Search(joinQuery, numParents);
        AssertEquals(numParents, topDocs.TotalHits.Value);
        for (int i = 0; i < topDocs.ScoreDocs.Length; i++)
        {
            ScoreDoc scoreDoc = topDocs.ScoreDocs[i];
            string id = searcher.GetStoredFields().GetDocument(scoreDoc.Doc).Get("id");
            AssertEquals(lowestScoresPerParent[id], scoreDoc.Score, 0F);
        }

        CheckBoost(joinQuery, searcher);

        joinQuery = JoinUtil.CreateJoinQuery("join_field", fromQuery.Build(), toQuery, searcher, ScoreMode.Max, ordinalMap);
        topDocs = searcher.Search(joinQuery, numParents);
        AssertEquals(numParents, topDocs.TotalHits.Value);
        for (int i = 0; i < topDocs.ScoreDocs.Length; i++)
        {
            ScoreDoc scoreDoc = topDocs.ScoreDocs[i];
            string id = searcher.GetStoredFields().GetDocument(scoreDoc.Doc).Get("id");
            AssertEquals(highestScoresPerParent[id], scoreDoc.Score, 0F);
        }

        CheckBoost(joinQuery, searcher);

        searcher.IndexReader.Dispose();
        dir.Dispose();
    }

    // FunctionQuery would be helpful, but join module doesn't depend on queries module.
    internal static Query NumericDocValuesScoreQuery(string field)
    {
        return new AnonymousQuery(field);
    }

    private sealed class AnonymousQuery(string field) : Query
    {
        private readonly Query fieldQuery = new FieldExistsQuery(field);

        public override Weight CreateWeight(IndexSearcher searcher, Lucene.Search.ScoreMode scoreMode, float boost)
        {
            Weight fieldWeight = fieldQuery.CreateWeight(searcher, Lucene.Search.ScoreMode.CompleteNoScores, boost);
            return new AnonymousWeight(this, field, fieldWeight);
        }

        private sealed class AnonymousWeight(Query pclass, string field, Weight fieldWeight) : Weight(pclass)
        {
            public override Explanation Explain(LeafReaderContext context, int doc)
            {
                return null;
            }

            public override ScorerSupplier GetScorerSupplier(LeafReaderContext context)
            {
                Scorer fieldScorer = fieldWeight.GetScorer(context);
                if (fieldScorer == null)
                {
                    return null;
                }

                NumericDocValues price = context.Reader.GetNumericDocValues(field);
                var scorer = new AnonymousFilterScorer(price, fieldScorer);
                return new DefaultScorerSupplier(scorer);
            }

            private sealed class AnonymousFilterScorer(NumericDocValues price, Scorer fieldScorer) : FilterScorer(fieldScorer)
            {
                public override float Score()
                {
                    AssertEquals(@in.DocID, price.Advance(@in.DocID));
                    return (float)price.LongValue;
                }

                public override float GetMaxScore(int upTo)
                {
                    return float.PositiveInfinity;
                }
            }

            public override bool IsCacheable(LeafReaderContext ctx)
            {
                return false;
            }
        }

        public override void Visit(QueryVisitor visitor)
        {
        }

        public override string ToString(string field)
        {
            return fieldQuery.ToString(field);
        }

        public override bool Equals(Query o)
        {
            return o == this;
        }

        public override int GetHashCode()
        {
            return JavaSystem.IdentityHashCode(this);
        }
    }

    public virtual void TestMinMaxDocs()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.Keyword, false));
        iwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir, iwc);

        int minChildDocsPerParent = 2;
        int maxChildDocsPerParent = 16;
        int numParents = RandomNumbers.RandomIntBetween(Random(), 16, 64);
        int[] childDocsPerParent = new int[numParents];
        for (int p = 0; p < numParents; p++)
        {
            string parentId = JavaText.Format(p);
            Document parentDoc = new Document();
            parentDoc.Add(new StringField("id", parentId, Field.Store.Yes));
            parentDoc.Add(new StringField("type", "to", Field.Store.No));
            parentDoc.Add(new SortedDocValuesField("join_field", new BytesRef(parentId)));
            iw.AddDocument(parentDoc);
            int numChildren = RandomNumbers.RandomIntBetween(Random(), minChildDocsPerParent, maxChildDocsPerParent);
            childDocsPerParent[p] = numChildren;
            for (int c = 0; c < numChildren; c++)
            {
                string childId = JavaText.Format(p + c);
                Document childDoc = new Document();
                childDoc.Add(new StringField("id", childId, Field.Store.Yes));
                childDoc.Add(new StringField("type", "from", Field.Store.No));
                childDoc.Add(new SortedDocValuesField("join_field", new BytesRef(parentId)));
                iw.AddDocument(childDoc);
            }
        }

        iw.Dispose();

        IndexSearcher searcher = new IndexSearcher(DirectoryReader.Open(dir));
        SortedDocValues[] values = new SortedDocValues[searcher.IndexReader.Leaves.Count];
        foreach (LeafReaderContext leadContext in searcher.IndexReader.Leaves)
        {
            values[leadContext.Ord] = DocValues.GetSorted(leadContext.Reader, "join_field");
        }

        OrdinalMap ordinalMap = OrdinalMap.Build(null, values, PackedInts.Default);
        Query fromQuery = new TermQuery(new Term("type", "from"));
        Query toQuery = new TermQuery(new Term("type", "to"));

        int iters = RandomNumbers.RandomIntBetween(Random(), 3, 9);
        for (int i = 1; i <= iters; i++)
        {
            ScoreMode scoreMode = Enum.GetValues<ScoreMode>()[Random().NextInt(Enum.GetValues<ScoreMode>().Length)];
            int min = RandomNumbers.RandomIntBetween(Random(), minChildDocsPerParent, maxChildDocsPerParent - 1);
            int max = RandomNumbers.RandomIntBetween(Random(), min, maxChildDocsPerParent);
            if (Verbose)
            {
                JavaSystem.Out.Println("iter=" + i);
                JavaSystem.Out.Println("scoreMode=" + scoreMode.Name());
                JavaSystem.Out.Println("min=" + min);
                JavaSystem.Out.Println("max=" + max);
            }

            Query joinQuery = JoinUtil.CreateJoinQuery("join_field", fromQuery, toQuery, searcher, scoreMode, ordinalMap, min, max);
            int totalHits = searcher.Count(joinQuery);
            int expectedCount = 0;
            foreach (int numChildDocs in childDocsPerParent)
            {
                if (numChildDocs >= min && numChildDocs <= max)
                {
                    expectedCount++;
                }
            }

            AssertEquals(expectedCount, totalHits);
            CheckBoost(joinQuery, searcher);
        }

        searcher.IndexReader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRewrite()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);
        Document doc = new Document();
        doc.Add(new SortedDocValuesField("join_field", new BytesRef("abc")));
        w.AddDocument(doc);
        doc = new Document();
        doc.Add(new SortedDocValuesField("join_field", new BytesRef("abd")));
        w.AddDocument(doc);
        IndexReader reader = w.GetReader();
        IndexSearcher searcher = NewSearcher(reader);
        OrdinalMap ordMap = OrdinalMap.Build(null, new SortedDocValues[0], 0F);
        {
            Query joinQuery = JoinUtil.CreateJoinQuery("join_field", MatchNoDocsQuery.Instance, MatchNoDocsQuery.Instance, searcher, RandomPicks.RandomFrom(Random(), Enum.GetValues<ScoreMode>()), ordMap, 0, int.MaxValue);
            searcher.Search(joinQuery, 1); // no exception due to missing rewrites
        }

        {
            Query joinQuery = JoinUtil.CreateJoinQuery("join_field", MatchNoDocsQuery.Instance, MatchNoDocsQuery.Instance, searcher, ScoreMode.None, ordMap, 1, int.MaxValue);
            Query rewritten = searcher.Rewrite(joinQuery);
            // should simplify to GlobalOrdinalsQuery since min is set to 1
            AssertTrue(rewritten is GlobalOrdinalsQuery);
            searcher.Search(joinQuery, 1); // no exception due to missing rewrites
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// ScoreMode.None with min/max filtering scores a match as 1, same as the unfiltered None join.
    /// </summary>
    public virtual void TestScoreModeNoneWithMinMaxScoresConstant()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance));
        // Parent "a" is referred to by two children, parent "b" by one. Two segments, so the join
        // goes through the ordinal map.
        AddJoinDoc(w, "a", "to");
        AddJoinDoc(w, "a", "from");
        w.Commit();
        AddJoinDoc(w, "a", "from");
        AddJoinDoc(w, "b", "to");
        AddJoinDoc(w, "b", "from");
        w.Commit();

        DirectoryReader reader = DirectoryReader.Open(w);
        w.Dispose();
        IndexSearcher searcher = NewSearcher(reader);
        SortedDocValues[] values = new SortedDocValues[reader.Leaves.Count];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = DocValues.GetSorted(reader.Leaves[i].Reader, "join");
        }

        OrdinalMap ordinalMap = OrdinalMap.Build(null, values, PackedInts.Default);
        Query fromQuery = new TermQuery(new Term("type", "from"));
        Query toQuery = new TermQuery(new Term("type", "to"));
        Query joinQuery = JoinUtil.CreateJoinQuery("join", fromQuery, toQuery, searcher, ScoreMode.None, ordinalMap, 2, int.MaxValue);
        TopDocs result = searcher.Search(joinQuery, 10);
        AssertEquals(1, result.TotalHits.Value);
        AssertEquals(1F, result.ScoreDocs[0].Score, 0F);
        CheckBoost(joinQuery, searcher);

        reader.Dispose();
        dir.Dispose();
    }

    private static void AddJoinDoc(IndexWriter w, string joinValue, string type)
    {
        Document doc = new Document();
        doc.Add(new StringField("type", type, Field.Store.No));
        doc.Add(new SortedDocValuesField("join", new BytesRef(joinValue)));
        w.AddDocument(doc);
    }

    // TermsWithScoreCollector.MV.Avg forgets to grow beyond
    // TermsWithScoreCollector.INITIAL_ARRAY_SIZE
    public virtual void TestOverflowTermsWithScoreCollector()
    {
        Test300spartans(true, ScoreMode.Avg);
    }

    public virtual void TestOverflowTermsWithScoreCollectorRandom()
    {
        Test300spartans(Random().NextBoolean(), Enum.GetValues<ScoreMode>()[Random().NextInt(Enum.GetValues<ScoreMode>().Length)]);
    }

    internal virtual void Test300spartans(bool multipleValues, ScoreMode scoreMode)
    {
        string idField = "id";
        string toField = "productId";

        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);

        // 0
        Document doc = new Document();
        doc.Add(new TextField("description", "random text", Field.Store.No));
        doc.Add(new TextField("name", "name1", Field.Store.No));
        doc.Add(new TextField(idField, "0", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("0")));
        w.AddDocument(doc);

        doc = new Document();
        doc.Add(new TextField("price", "10.0", Field.Store.No));

        if (multipleValues)
        {
            for (int i = 0; i < 300; i++)
            {
                doc.Add(new SortedSetDocValuesField(toField, new BytesRef("" + i)));
            }
        }
        else
        {
            doc.Add(new SortedDocValuesField(toField, new BytesRef("0")));
        }

        w.AddDocument(doc);

        IndexSearcher indexSearcher = new IndexSearcher(w.GetReader());
        w.Dispose();

        // Search for product
        Query joinQuery = JoinUtil.CreateJoinQuery(toField, multipleValues, idField, new TermQuery(new Term("price", "10.0")), indexSearcher, scoreMode);

        TopDocs result = indexSearcher.Search(joinQuery, 10);
        AssertEquals(1, result.TotalHits.Value);
        AssertEquals(0, result.ScoreDocs[0].Doc);

        indexSearcher.IndexReader.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// LUCENE-5487: verify a join query inside a SHOULD BQ will still use the join query's optimized
    /// BulkScorers
    /// </summary>
    public virtual void TestInsideBooleanQuery()
    {
        string idField = "id";
        string toField = "productId";

        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);

        // 0
        Document doc = new Document();
        doc.Add(new TextField("description", "random text", Field.Store.No));
        doc.Add(new TextField("name", "name1", Field.Store.No));
        doc.Add(new TextField(idField, "7", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("7")));
        w.AddDocument(doc);

        // 1
        doc = new Document();
        doc.Add(new TextField("price", "10.0", Field.Store.No));
        doc.Add(new TextField(idField, "2", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("2")));
        doc.Add(new TextField(toField, "7", Field.Store.No));
        w.AddDocument(doc);

        // 2
        doc = new Document();
        doc.Add(new TextField("price", "20.0", Field.Store.No));
        doc.Add(new TextField(idField, "3", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("3")));
        doc.Add(new TextField(toField, "7", Field.Store.No));
        w.AddDocument(doc);

        // 3
        doc = new Document();
        doc.Add(new TextField("description", "more random text", Field.Store.No));
        doc.Add(new TextField("name", "name2", Field.Store.No));
        doc.Add(new TextField(idField, "0", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("0")));
        w.AddDocument(doc);
        w.Commit();

        // 4
        doc = new Document();
        doc.Add(new TextField("price", "10.0", Field.Store.No));
        doc.Add(new TextField(idField, "5", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("5")));
        doc.Add(new TextField(toField, "0", Field.Store.No));
        w.AddDocument(doc);

        // 5
        doc = new Document();
        doc.Add(new TextField("price", "20.0", Field.Store.No));
        doc.Add(new TextField(idField, "6", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("6")));
        doc.Add(new TextField(toField, "0", Field.Store.No));
        w.AddDocument(doc);

        w.ForceMerge(1);
        // single segment test, that relies on sequential collection, the searcher is also created
        // without an executor
        IndexSearcher indexSearcher = new IndexSearcher(w.GetReader());
        w.Dispose();

        // Search for product
        Query joinQuery = JoinUtil.CreateJoinQuery(idField, false, toField, new TermQuery(new Term("description", "random")), indexSearcher, ScoreMode.Avg);

        BooleanQuery.Builder bq = new BooleanQuery.Builder();
        bq.Add(joinQuery, Occur.Should);
        bq.Add(new TermQuery(new Term("id", "3")), Occur.Should);

        indexSearcher.Search(bq.Build(), new AnonymousCollectorManager());

        indexSearcher.IndexReader.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousCollectorManager() : ICollectorManager<SimpleCollector, JavaVoid>
    {
        public SimpleCollector NewCollector()
        {
            return new AnonymousSimpleCollector();
        }

        private sealed class AnonymousSimpleCollector() : SimpleCollector
        {
            internal bool sawFive;

            public override void Collect(int docID)
            {
                // Hairy / evil (depends on how BooleanScorer
                // stores temporarily collected docIDs by
                // appending to head of linked list):
                if (docID == 5)
                {
                    sawFive = true;
                }
                else if (docID == 1)
                {
                    AssertFalse("optimized bulkScorer was not used for join query embedded in boolean query!", sawFive);
                }
            }

            public override Lucene.Search.ScoreMode ScoreMode => Lucene.Search.ScoreMode.CompleteNoScores;
        }

        public JavaVoid Reduce(ICollection<SimpleCollector> collectors)
        {
            if (Asserts.Enabled && !(collectors.Count == 1))
                throw new InvalidOperationException("concurrent execution is not supported by this test");
            return null;
        }
    }

    public virtual void TestSimpleWithScoring()
    {
        string idField = "id";
        string toField = "movieId";

        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.MergePolicy = NewLogMergePolicy();
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc);

        // 0
        Document doc = new Document();
        doc.Add(new TextField("description", "A random movie", Field.Store.No));
        doc.Add(new TextField("name", "Movie 1", Field.Store.No));
        doc.Add(new TextField(idField, "1", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("1")));
        w.AddDocument(doc);

        // 1
        doc = new Document();
        doc.Add(new TextField("subtitle", "The first subtitle of this movie", Field.Store.No));
        doc.Add(new TextField(idField, "2", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("2")));
        doc.Add(new TextField(toField, "1", Field.Store.No));
        doc.Add(new SortedDocValuesField(toField, new BytesRef("1")));
        w.AddDocument(doc);

        // 2
        doc = new Document();
        doc.Add(new TextField("subtitle", "random subtitle; random event movie", Field.Store.No));
        doc.Add(new TextField(idField, "3", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("3")));
        doc.Add(new TextField(toField, "1", Field.Store.No));
        doc.Add(new SortedDocValuesField(toField, new BytesRef("1")));
        w.AddDocument(doc);

        // 3
        doc = new Document();
        doc.Add(new TextField("description", "A second random movie", Field.Store.No));
        doc.Add(new TextField("name", "Movie 2", Field.Store.No));
        doc.Add(new TextField(idField, "4", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("4")));
        w.AddDocument(doc);
        w.Commit();

        // 4
        doc = new Document();
        doc.Add(new TextField("subtitle", "a very random event happened during christmas night", Field.Store.No));
        doc.Add(new TextField(idField, "5", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("5")));
        doc.Add(new TextField(toField, "4", Field.Store.No));
        doc.Add(new SortedDocValuesField(toField, new BytesRef("4")));
        w.AddDocument(doc);

        // 5
        doc = new Document();
        doc.Add(new TextField("subtitle", "movie end movie test 123 test 123 random", Field.Store.No));
        doc.Add(new TextField(idField, "6", Field.Store.No));
        doc.Add(new SortedDocValuesField(idField, new BytesRef("6")));
        doc.Add(new TextField(toField, "4", Field.Store.No));
        doc.Add(new SortedDocValuesField(toField, new BytesRef("4")));
        w.AddDocument(doc);

        IndexSearcher indexSearcher = new IndexSearcher(w.GetReader());
        w.Dispose();

        // Search for movie via subtitle
        Query joinQuery = JoinUtil.CreateJoinQuery(toField, false, idField, new TermQuery(new Term("subtitle", "random")), indexSearcher, ScoreMode.Max);
        TopDocs result = indexSearcher.Search(joinQuery, 10);
        AssertEquals(2, result.TotalHits.Value);
        AssertEquals(0, result.ScoreDocs[0].Doc);
        AssertEquals(3, result.ScoreDocs[1].Doc);
        CheckBoost(joinQuery, indexSearcher);

        // Score mode max.
        joinQuery = JoinUtil.CreateJoinQuery(toField, false, idField, new TermQuery(new Term("subtitle", "movie")), indexSearcher, ScoreMode.Max);
        result = indexSearcher.Search(joinQuery, 10);
        AssertEquals(2, result.TotalHits.Value);
        AssertEquals(3, result.ScoreDocs[0].Doc);
        AssertEquals(0, result.ScoreDocs[1].Doc);
        CheckBoost(joinQuery, indexSearcher);

        // Score mode total
        joinQuery = JoinUtil.CreateJoinQuery(toField, false, idField, new TermQuery(new Term("subtitle", "movie")), indexSearcher, ScoreMode.Total);
        result = indexSearcher.Search(joinQuery, 10);
        AssertEquals(2, result.TotalHits.Value);
        AssertEquals(0, result.ScoreDocs[0].Doc);
        AssertEquals(3, result.ScoreDocs[1].Doc);
        CheckBoost(joinQuery, indexSearcher);

        // Score mode avg
        joinQuery = JoinUtil.CreateJoinQuery(toField, false, idField, new TermQuery(new Term("subtitle", "movie")), indexSearcher, ScoreMode.Avg);
        result = indexSearcher.Search(joinQuery, 10);
        AssertEquals(2, result.TotalHits.Value);
        AssertEquals(3, result.ScoreDocs[0].Doc);
        AssertEquals(0, result.ScoreDocs[1].Doc);
        CheckBoost(joinQuery, indexSearcher);

        indexSearcher.IndexReader.Dispose();
        dir.Dispose();
    }

    private void CheckBoost(Query query, IndexSearcher searcher)
    {
        TopDocs result = searcher.Search(query, 10);
        if (result.ScoreDocs.Length == 0)
        {
            return;
        }

        Query boostedQuery = new BoostQuery(query, 10);
        TopDocs boostedResult = searcher.Search(boostedQuery, 10);
        AssertEquals(result.ScoreDocs[0].Score * 10, boostedResult.ScoreDocs[0].Score, 0.000001F);
        QueryUtils.CheckExplanations(boostedQuery, searcher);
    }

    public virtual void TestEquals()
    {
        int numDocs = AtLeast(Random(), 50);
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc.MergePolicy = NewLogMergePolicy();
            using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc))
            {
                bool multiValued = Random().NextBoolean();
                string joinField = multiValued ? "mvField" : "svField";
                for (int id = 0; id < numDocs; id++)
                {
                    Document doc = new Document();
                    doc.Add(new TextField("id", "" + id, Field.Store.No));
                    doc.Add(new TextField("name", "name" + (id % 7), Field.Store.No));
                    if (multiValued)
                    {
                        int numValues = 1 + Random().NextInt(2);
                        for (int i = 0; i < numValues; i++)
                        {
                            doc.Add(new SortedSetDocValuesField(joinField, new BytesRef("" + Random().NextInt(13))));
                        }
                    }
                    else
                    {
                        doc.Add(new SortedDocValuesField(joinField, new BytesRef("" + Random().NextInt(13))));
                    }

                    w.AddDocument(doc);
                }

                HashSet<ScoreMode> scoreModes = Enum.GetValues<ScoreMode>().ToHashSet();
                ScoreMode scoreMode1 = RandomPicks.RandomFrom(Random(), scoreModes);
                scoreModes.Remove(scoreMode1);
                ScoreMode scoreMode2 = RandomPicks.RandomFrom(Random(), scoreModes);
                Query x;
                using (IndexReader r = w.GetReader())
                {
                    IndexSearcher indexSearcher = new IndexSearcher(r);
                    x = JoinUtil.CreateJoinQuery(joinField, multiValued, joinField, new TermQuery(new Term("name", "name5")), indexSearcher, scoreMode1);
                    AssertEquals("identical calls to createJoinQuery", x, JoinUtil.CreateJoinQuery(joinField, multiValued, joinField, new TermQuery(new Term("name", "name5")), indexSearcher, scoreMode1));

                    AssertFalse("score mode (" + scoreMode1.Name() + " != " + scoreMode2.Name() + "), but queries are equal", x.Equals(JoinUtil.CreateJoinQuery(joinField, multiValued, joinField, new TermQuery(new Term("name", "name5")), indexSearcher, scoreMode2)));

                    AssertFalse("from fields (joinField != \"other_field\") but queries equals", x.Equals(JoinUtil.CreateJoinQuery(joinField, multiValued, "other_field", new TermQuery(new Term("name", "name5")), indexSearcher, scoreMode1)));

                    AssertFalse("from fields (\"other_field\" != joinField) but queries equals", x.Equals(JoinUtil.CreateJoinQuery("other_field", multiValued, joinField, new TermQuery(new Term("name", "name5")), indexSearcher, scoreMode1)));

                    AssertFalse("fromQuery (name:name5 != name:name6) but queries equals", x.Equals(JoinUtil.CreateJoinQuery("other_field", multiValued, joinField, new TermQuery(new Term("name", "name6")), indexSearcher, scoreMode1)));
                }

                for (int i = 0; i < 13; i++)
                {
                    Document doc = new Document();
                    doc.Add(new TextField("id", "new_id", Field.Store.No));
                    doc.Add(new TextField("name", "name5", Field.Store.No));
                    if (multiValued)
                    {
                        int numValues = 1 + Random().NextInt(2);
                        for (int j = 0; j < numValues; j++)
                        {
                            doc.Add(new SortedSetDocValuesField(joinField, new BytesRef("" + i)));
                        }
                    }
                    else
                    {
                        doc.Add(new SortedDocValuesField(joinField, new BytesRef("" + i)));
                    }

                    w.AddDocument(doc);
                }

                using (IndexReader r = w.GetReader())
                {
                    IndexSearcher indexSearcher = new IndexSearcher(r);
                    AssertFalse("Query shouldn't be equal, because different index readers ", x.Equals(JoinUtil.CreateJoinQuery(joinField, multiValued, joinField, new TermQuery(new Term("name", "name5")), indexSearcher, scoreMode1)));
                }
            }
        }
    }

    public virtual void TestEquals_globalOrdinalsJoin()
    {
        int numDocs = AtLeast(Random(), 50);
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc.MergePolicy = NewLogMergePolicy();
            using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc))
            {
                string joinField = "field";
                for (int id = 0; id < numDocs; id++)
                {
                    Document doc = new Document();
                    doc.Add(new TextField("id", "" + id, Field.Store.No));
                    doc.Add(new TextField("name", "name" + (id % 7), Field.Store.No));
                    doc.Add(new SortedDocValuesField(joinField, new BytesRef("" + Random().NextInt(13))));
                    w.AddDocument(doc);
                }

                HashSet<ScoreMode> scoreModes = Enum.GetValues<ScoreMode>().ToHashSet();
                ScoreMode scoreMode1 = RandomPicks.RandomFrom(Random(), scoreModes);
                scoreModes.Remove(scoreMode1);
                ScoreMode scoreMode2 = RandomPicks.RandomFrom(Random(), scoreModes);
                Query x;
                using (IndexReader r = w.GetReader())
                {
                    SortedDocValues[] values = new SortedDocValues[r.Leaves.Count];
                    for (int i = 0; i < values.Length; i++)
                    {
                        LeafReader leafReader = r.Leaves[i].Reader;
                        values[i] = DocValues.GetSorted(leafReader, joinField);
                    }

                    OrdinalMap ordinalMap = OrdinalMap.Build(null, values, PackedInts.Default);
                    IndexSearcher indexSearcher = new IndexSearcher(r);
                    x = JoinUtil.CreateJoinQuery(joinField, new TermQuery(new Term("name", "name5")), MatchAllDocsQuery.Instance, indexSearcher, scoreMode1, ordinalMap);
                    AssertEquals("identical calls to createJoinQuery", x, JoinUtil.CreateJoinQuery(joinField, new TermQuery(new Term("name", "name5")), MatchAllDocsQuery.Instance, indexSearcher, scoreMode1, ordinalMap));

                    AssertFalse("score mode (" + scoreMode1.Name() + " != " + scoreMode2.Name() + "), but queries are equal", x.Equals(JoinUtil.CreateJoinQuery(joinField, new TermQuery(new Term("name", "name5")), MatchAllDocsQuery.Instance, indexSearcher, scoreMode2, ordinalMap)));
                    AssertFalse("fromQuery (name:name5 != name:name6) but queries equals", x.Equals(JoinUtil.CreateJoinQuery(joinField, new TermQuery(new Term("name", "name6")), MatchAllDocsQuery.Instance, indexSearcher, scoreMode1, ordinalMap)));
                }

                for (int i = 0; i < 13; i++)
                {
                    Document doc = new Document();
                    doc.Add(new TextField("id", "new_id", Field.Store.No));
                    doc.Add(new TextField("name", "name5", Field.Store.No));
                    doc.Add(new SortedDocValuesField(joinField, new BytesRef("" + i)));
                    w.AddDocument(doc);
                }

                using (IndexReader r = w.GetReader())
                {
                    SortedDocValues[] values = new SortedDocValues[r.Leaves.Count];
                    for (int i = 0; i < values.Length; i++)
                    {
                        LeafReader leafReader = r.Leaves[i].Reader;
                        values[i] = DocValues.GetSorted(leafReader, joinField);
                    }

                    OrdinalMap ordinalMap = OrdinalMap.Build(null, values, PackedInts.Default);
                    IndexSearcher indexSearcher = new IndexSearcher(r);
                    AssertFalse("Query shouldn't be equal, because different index readers ", x.Equals(JoinUtil.CreateJoinQuery(joinField, new TermQuery(new Term("name", "name5")), MatchAllDocsQuery.Instance, indexSearcher, scoreMode1, ordinalMap)));
                }
            }
        }
    }

    public virtual void TestEquals_numericJoin()
    {
        int numDocs = AtLeast(Random(), 50);
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
            iwc.MergePolicy = NewLogMergePolicy();
            using (RandomIndexWriter w = new RandomIndexWriter(Random(), dir, iwc))
            {
                bool multiValued = Random().NextBoolean();
                string joinField = multiValued ? "mvField" : "svField";
                for (int id = 0; id < numDocs; id++)
                {
                    Document doc = new Document();
                    doc.Add(new TextField("id", "" + id, Field.Store.No));
                    doc.Add(new TextField("name", "name" + (id % 7), Field.Store.No));
                    if (multiValued)
                    {
                        int numValues = 1 + Random().NextInt(2);
                        for (int i = 0; i < numValues; i++)
                        {
                            doc.Add(new IntPoint(joinField, Random().NextInt(13)));
                            doc.Add(new SortedNumericDocValuesField(joinField, Random().NextInt(13)));
                        }
                    }
                    else
                    {
                        doc.Add(new IntPoint(joinField, Random().NextInt(13)));
                        doc.Add(new NumericDocValuesField(joinField, Random().NextInt(13)));
                    }

                    w.AddDocument(doc);
                }

                HashSet<ScoreMode> scoreModes = Enum.GetValues<ScoreMode>().ToHashSet();
                ScoreMode scoreMode1 = scoreModes.ToArray()[Random().NextInt(scoreModes.Count)];
                scoreModes.Remove(scoreMode1);
                ScoreMode scoreMode2 = scoreModes.ToArray()[Random().NextInt(scoreModes.Count)];
                Query x;
                using (IndexReader r = w.GetReader())
                {
                    IndexSearcher indexSearcher = new IndexSearcher(r);
                    x = JoinUtil.CreateJoinQuery(joinField, multiValued, joinField, typeof(int), new TermQuery(new Term("name", "name5")), indexSearcher, scoreMode1);
                    AssertEquals("identical calls to createJoinQuery", x, JoinUtil.CreateJoinQuery(joinField, multiValued, joinField, typeof(int), new TermQuery(new Term("name", "name5")), indexSearcher, scoreMode1));

                    AssertFalse("score mode (" + scoreMode1.Name() + " != " + scoreMode2.Name() + "), but queries are equal", x.Equals(JoinUtil.CreateJoinQuery(joinField, multiValued, joinField, typeof(int), new TermQuery(new Term("name", "name5")), indexSearcher, scoreMode2)));

                    AssertFalse("from fields (joinField != \"other_field\") but queries equals", x.Equals(JoinUtil.CreateJoinQuery(joinField, multiValued, "other_field", typeof(int), new TermQuery(new Term("name", "name5")), indexSearcher, scoreMode1)));

                    AssertFalse("from fields (\"other_field\" != joinField) but queries equals", x.Equals(JoinUtil.CreateJoinQuery("other_field", multiValued, joinField, typeof(int), new TermQuery(new Term("name", "name5")), indexSearcher, scoreMode1)));

                    AssertFalse("fromQuery (name:name5 != name:name6) but queries equals", x.Equals(JoinUtil.CreateJoinQuery("other_field", multiValued, joinField, typeof(int), new TermQuery(new Term("name", "name6")), indexSearcher, scoreMode1)));
                }

                for (int i = 14; i < 26; i++)
                {
                    Document doc = new Document();
                    doc.Add(new TextField("id", "new_id", Field.Store.No));
                    doc.Add(new TextField("name", "name5", Field.Store.No));
                    if (multiValued)
                    {
                        int numValues = 1 + Random().NextInt(2);
                        for (int j = 0; j < numValues; j++)
                        {
                            doc.Add(new SortedNumericDocValuesField(joinField, i));
                            doc.Add(new IntPoint(joinField, i));
                        }
                    }
                    else
                    {
                        doc.Add(new NumericDocValuesField(joinField, i));
                        doc.Add(new IntPoint(joinField, i));
                    }

                    w.AddDocument(doc);
                }

                using (IndexReader r = w.GetReader())
                {
                    IndexSearcher indexSearcher = new IndexSearcher(r);
                    AssertFalse("Query shouldn't be equal, because new join values have been indexed", x.Equals(JoinUtil.CreateJoinQuery(joinField, multiValued, joinField, typeof(int), new TermQuery(new Term("name", "name5")), indexSearcher, scoreMode1)));
                }
            }
        }
    }

    public virtual void TestSingleValueRandomJoin()
    {
        int maxIndexIter = AtLeast(1);
        int maxSearchIter = AtLeast(1);
        ExecuteRandomJoin(false, maxIndexIter, maxSearchIter, TestUtil.NextInt(Random(), 87, 764));
    }

    // This test really takes more time, that is why the number of iterations are smaller.
    public virtual void TestMultiValueRandomJoin()
    {
        int maxIndexIter = AtLeast(1);
        int maxSearchIter = AtLeast(1);
        ExecuteRandomJoin(true, maxIndexIter, maxSearchIter, TestUtil.NextInt(Random(), 11, 57));
    }

    private void ExecuteRandomJoin(bool multipleValuesPerDocument, int maxIndexIter, int maxSearchIter, int numberOfDocumentsToIndex)
    {
        for (int indexIter = 1; indexIter <= maxIndexIter; indexIter++)
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: indexIter=" + indexIter + " numDocs=" + numberOfDocumentsToIndex);
            }

            IndexIterationContext context = CreateContext(numberOfDocumentsToIndex, multipleValuesPerDocument, false);
            IndexSearcher indexSearcher = context.searcher;
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: got searcher=" + indexSearcher);
            }

            for (int searchIter = 1; searchIter <= maxSearchIter; searchIter++)
            {
                if (Verbose)
                {
                    JavaSystem.Out.Println("TEST: searchIter=" + searchIter);
                }

                int r = Random().NextInt(context.randomUniqueValues.Length);
                bool from = context.randomFrom[r];
                string randomValue = context.randomUniqueValues[r];
                BitSet expectedResult = CreateExpectedResult(randomValue, from, indexSearcher.IndexReader, context);
                Query actualQuery = new TermQuery(new Term("value", randomValue));
                if (Verbose)
                {
                    JavaSystem.Out.Println("actualQuery=" + actualQuery);
                }

                ScoreMode scoreMode = Enum.GetValues<ScoreMode>()[Random().NextInt(Enum.GetValues<ScoreMode>().Length)];
                if (Verbose)
                {
                    JavaSystem.Out.Println("scoreMode=" + scoreMode.Name());
                }

                Query joinQuery;
                {
                    // single val can be handled by multiple-vals
                    bool multiValsQuery = multipleValuesPerDocument || Random().NextBoolean();
                    string fromField = from ? "from" : "to";
                    string toField = from ? "to" : "from";

                    int surpriseMe = Random().NextInt(2);
                    switch (surpriseMe)
                    {
                        case 0:
                            Type numType;
                            string suffix;
                            if (Random().NextBoolean())
                            {
                                numType = typeof(int);
                                suffix = "INT";
                            }
                            else if (Random().NextBoolean())
                            {
                                numType = typeof(float);
                                suffix = "FLOAT";
                            }
                            else if (Random().NextBoolean())
                            {
                                numType = typeof(long);
                                suffix = "LONG";
                            }
                            else
                            {
                                numType = typeof(double);
                                suffix = "DOUBLE";
                            }

                            joinQuery = JoinUtil.CreateJoinQuery(fromField + suffix, multiValsQuery, toField + suffix, numType, actualQuery, indexSearcher, scoreMode);
                            break;
                        case 1:
                            joinQuery = JoinUtil.CreateJoinQuery(fromField, multiValsQuery, toField, actualQuery, indexSearcher, scoreMode);
                            break;
                        default:
                            throw new Exception("unexpected value " + surpriseMe);
                    }
                }

                if (Verbose)
                {
                    JavaSystem.Out.Println("joinQuery=" + joinQuery);
                }

                // Need to know all documents that have matches. TopDocs doesn't give me that and then I'd
                // be also testing TopDocsCollector...
                object[] searchResults = indexSearcher.Search(joinQuery, new MultiCollectorManager(WrapManager(FixedBitSetCollector.CreateManager(indexSearcher.IndexReader.MaxDoc)), WrapManager(new TopScoreDocCollectorManager(10, null, int.MaxValue))));
                // Asserting bit set...
                AssertBitSet(expectedResult, (BitSet)searchResults[0], indexSearcher);
                // Asserting TopDocs...
                TopDocs expectedTopDocs = CreateExpectedTopDocs(randomValue, from, scoreMode, context);
                TopDocs actualTopDocs = (TopDocs)searchResults[1];
                AssertTopDocs(expectedTopDocs, actualTopDocs, scoreMode, indexSearcher, joinQuery);
            }

            context.Dispose();
        }
    }

    private void AssertBitSet(BitSet expectedResult, BitSet actualResult, IndexSearcher indexSearcher)
    {
        if (Verbose)
        {
            JavaSystem.Out.Println("expected cardinality:" + expectedResult.Cardinality());
            DocIdSetIterator iterator = new BitSetIterator(expectedResult, expectedResult.Cardinality());
            for (int doc = iterator.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = iterator.NextDoc())
            {
                JavaSystem.Out.Printf(Locale.Root, "Expected doc[%d] with id value %s%n", doc, indexSearcher.GetStoredFields().GetDocument(doc).Get("id"));
            }

            JavaSystem.Out.Println("actual cardinality:" + actualResult.Cardinality());
            iterator = new BitSetIterator(actualResult, actualResult.Cardinality());
            for (int doc = iterator.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = iterator.NextDoc())
            {
                JavaSystem.Out.Printf(Locale.Root, "Actual doc[%d] with id value %s%n", doc, indexSearcher.GetStoredFields().GetDocument(doc).Get("id"));
            }
        }

        AssertEquals(expectedResult, actualResult);
    }

    private void AssertTopDocs(TopDocs expectedTopDocs, TopDocs actualTopDocs, ScoreMode scoreMode, IndexSearcher indexSearcher, Query joinQuery)
    {
        AssertEquals(expectedTopDocs.TotalHits.Value, actualTopDocs.TotalHits.Value);
        AssertEquals(expectedTopDocs.ScoreDocs.Length, actualTopDocs.ScoreDocs.Length);
        if (scoreMode == ScoreMode.None)
        {
            return;
        }

        if (Verbose)
        {
            for (int i = 0; i < expectedTopDocs.ScoreDocs.Length; i++)
            {
                JavaSystem.Out.Printf(Locale.English, "Expected doc: %d | Actual doc: %d\n", expectedTopDocs.ScoreDocs[i].Doc, actualTopDocs.ScoreDocs[i].Doc);
                JavaSystem.Out.Printf(Locale.English, "Expected score: %f | Actual score: %f\n", expectedTopDocs.ScoreDocs[i].Score, actualTopDocs.ScoreDocs[i].Score);
            }
        }

        for (int i = 0; i < expectedTopDocs.ScoreDocs.Length; i++)
        {
            AssertEquals(expectedTopDocs.ScoreDocs[i].Doc, actualTopDocs.ScoreDocs[i].Doc);
            AssertEquals(expectedTopDocs.ScoreDocs[i].Score, actualTopDocs.ScoreDocs[i].Score, 0.0F);
            Explanation explanation = indexSearcher.Explain(joinQuery, expectedTopDocs.ScoreDocs[i].Doc);
            AssertEquals(expectedTopDocs.ScoreDocs[i].Score, explanation.Value.DoubleValue, 0.0F);
        }
    }

    private IndexIterationContext CreateContext(int nDocs, bool multipleValuesPerDocument, bool globalOrdinalJoin)
    {
        if (globalOrdinalJoin)
        {
            AssertFalse("ordinal join doesn't support multiple join values per document", multipleValuesPerDocument);
        }

        Directory dir = NewDirectory();
        Random random = Random();
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(random, MockTokenizer.Keyword, false));
        iwc.MergePolicy = NewMergePolicy(Random(), false);
        RandomIndexWriter w = new RandomIndexWriter(random, dir, iwc);

        IndexIterationContext context = new IndexIterationContext();
        int numRandomValues = nDocs / RandomNumbers.RandomIntBetween(random, 1, 4);
        context.randomUniqueValues = new string[numRandomValues];
        HashSet<string> trackSet = new HashSet<string>();
        context.randomFrom = new bool[numRandomValues];
        for (int i = 0; i < numRandomValues; i++)
        {
            string uniqueRandomValue;
            do
            {
                // the trick is to generate values which will be ordered similarly for string, ints&longs,
                // positive nums makes it easier
                //
                // Additionally in order to avoid precision loss when joining via a float field we can't
                // generate values higher than
                // 0xFFFFFF, so we can't use Integer#MAX_VALUE as upper bound here:
                int nextInt = random.NextInt(0xFFFFFF);
                uniqueRandomValue = string.Format(Locale.Root, "{0:x8}", nextInt);
                if (Asserts.Enabled && !(nextInt == (int)uint.Parse(uniqueRandomValue, NumberStyles.HexNumber, CultureInfo.InvariantCulture)))
                    throw new InvalidOperationException("nextInt==(int)uint.Parse(uniqueRandomValue, HexNumber)");
            }
            while (uniqueRandomValue.IsEmpty() || trackSet.Contains(uniqueRandomValue));

            // Generate unique values and empty strings aren't allowed.
            trackSet.Add(uniqueRandomValue);

            context.randomFrom[i] = random.NextBoolean();
            context.randomUniqueValues[i] = uniqueRandomValue;
        }

        IList<string> randomUniqueValuesReplica = new List<string>(Arrays.AsList(context.randomUniqueValues));

        RandomDoc[] docs = new RandomDoc[nDocs];
        for (int i = 0; i < nDocs; i++)
        {
            string id = JavaText.Format(i);
            int randomI = random.NextInt(context.randomUniqueValues.Length);
            string value = context.randomUniqueValues[randomI];
            Document document = new Document();
            document.Add(NewTextField(random, "id", id, Field.Store.Yes));
            document.Add(NewTextField(random, "value", value, Field.Store.No));

            bool from = context.randomFrom[randomI];
            int numberOfLinkValues = multipleValuesPerDocument ? Math.Min(2 + random.NextInt(10), context.randomUniqueValues.Length) : 1;
            docs[i] = new RandomDoc(id, numberOfLinkValues);
            if (globalOrdinalJoin)
            {
                document.Add(NewStringField("type", from ? "from" : "to", Field.Store.No));
            }

            IList<string> subValues;
            {
                int start = randomUniqueValuesReplica.Count == numberOfLinkValues ? 0 : random.NextInt(randomUniqueValuesReplica.Count - numberOfLinkValues);
                subValues = randomUniqueValuesReplica.SubList(start, start + numberOfLinkValues);
                Collections.Shuffle(subValues, random);
            }

            foreach (string linkValue in subValues)
            {
                if (Asserts.Enabled && !(!docs[i].linkValues.Contains(linkValue)))
                    throw new InvalidOperationException("!docs[i].linkValues.Contains(linkValue)");
                docs[i].linkValues.Add(linkValue);
                if (from)
                {
                    if (!context.fromDocuments.ContainsKey(linkValue))
                    {
                        context.fromDocuments.Put(linkValue, new List<RandomDoc>());
                    }

                    if (!context.randomValueFromDocs.ContainsKey(value))
                    {
                        context.randomValueFromDocs.Put(value, new List<RandomDoc>());
                    }

                    context.fromDocuments[linkValue].Add(docs[i]);
                    context.randomValueFromDocs[value].Add(docs[i]);
                    AddLinkFields(random, document, "from", linkValue, multipleValuesPerDocument, globalOrdinalJoin);
                }
                else
                {
                    if (!context.toDocuments.ContainsKey(linkValue))
                    {
                        context.toDocuments.Put(linkValue, new List<RandomDoc>());
                    }

                    if (!context.randomValueToDocs.ContainsKey(value))
                    {
                        context.randomValueToDocs.Put(value, new List<RandomDoc>());
                    }

                    context.toDocuments[linkValue].Add(docs[i]);
                    context.randomValueToDocs[value].Add(docs[i]);
                    AddLinkFields(random, document, "to", linkValue, multipleValuesPerDocument, globalOrdinalJoin);
                }
            }

            w.AddDocument(document);
            if (random.NextInt(10) == 4)
            {
                w.Commit();
            }

            if (Verbose)
            {
                JavaSystem.Out.Println("Added document[" + docs[i].id + "]: " + document);
            }
        }

        if (random.NextBoolean())
        {
            if (Verbose)
            {
                JavaSystem.Out.Println("TEST: now force merge");
            }

            w.ForceMerge(1);
        }

        w.Dispose();

        // Pre-compute all possible hits for all unique random values. On top of this also compute all
        // possible score for
        // any ScoreMode.
        DirectoryReader topLevelReader = DirectoryReader.Open(dir);
        IndexSearcher searcher = NewSearcher(topLevelReader);
        for (int i = 0; i < context.randomUniqueValues.Length; i++)
        {
            string uniqueRandomValue = context.randomUniqueValues[i];
            string fromField;
            string toField;
            Dictionary<string, Dictionary<int, JoinScore>> queryVals;
            if (context.randomFrom[i])
            {
                fromField = "from";
                toField = "to";
                queryVals = context.fromHitsToJoinScore;
            }
            else
            {
                fromField = "to";
                toField = "from";
                queryVals = context.toHitsToJoinScore;
            }

            Dictionary<BytesRef, JoinScore> joinValueToJoinScores;
            if (multipleValuesPerDocument)
            {
                joinValueToJoinScores = searcher.Search(new TermQuery(new Term("value", uniqueRandomValue)), new AnonymousCollectorManager1(fromField));
            }
            else
            {
                joinValueToJoinScores = searcher.Search(new TermQuery(new Term("value", uniqueRandomValue)), new AnonymousCollectorManager2(fromField));
            }

            Dictionary<int, JoinScore> docToJoinScore = new Dictionary<int, JoinScore>();
            if (multipleValuesPerDocument)
            {
                Terms terms = MultiTerms.GetTerms(topLevelReader, toField);
                if (terms != null)
                {
                    PostingsEnum postingsEnum = null;
                    SortedSet<BytesRef> joinValues = new TreeSet<BytesRef>(joinValueToJoinScores.KeySet());
                    foreach (BytesRef joinValue in joinValues)
                    {
                        TermsEnum termsEnum = terms.GetIterator();
                        if (termsEnum.SeekExact(joinValue))
                        {
                            postingsEnum = termsEnum.GetPostings(postingsEnum, PostingsEnum.None);
                            JoinScore joinScore = joinValueToJoinScores.GetValueOrDefault(joinValue);

                            for (int doc = postingsEnum.NextDoc(); doc != DocIdSetIterator.NoMoreDocs; doc = postingsEnum.NextDoc())
                            {
                                // First encountered join value determines the score.
                                // Something to keep in mind for many-to-many relations.
                                if (!docToJoinScore.ContainsKey(doc))
                                {
                                    docToJoinScore.Put(doc, joinScore);
                                }
                            }
                        }
                    }
                }
            }
            else
            {
                docToJoinScore.PutAll(searcher.Search(MatchAllDocsQuery.Instance, new AnonymousCollectorManager3(toField, joinValueToJoinScores)));
            }

            queryVals.Put(uniqueRandomValue, docToJoinScore);
        }

        if (globalOrdinalJoin)
        {
            SortedDocValues[] values = new SortedDocValues[topLevelReader.Leaves.Count];
            foreach (LeafReaderContext leadContext in topLevelReader.Leaves)
            {
                values[leadContext.Ord] = DocValues.GetSorted(leadContext.Reader, "join_field");
            }

            context.ordinalMap = OrdinalMap.Build(null, values, PackedInts.Default);
        }

        context.searcher = searcher;
        context.dir = dir;
        return context;
    }

    private sealed class AnonymousCollectorManager1(string fromField) : ICollectorManager<SortedSetJoinScoreCollector, Dictionary<BytesRef, JoinScore>>
    {
        public SortedSetJoinScoreCollector NewCollector()
        {
            return new SortedSetJoinScoreCollector(fromField);
        }

        public Dictionary<BytesRef, JoinScore> Reduce(ICollection<SortedSetJoinScoreCollector> collectors)
        {
            return SortedSetJoinScoreCollector.MergeJoinValueMaps(collectors);
        }
    }

    private sealed class AnonymousCollectorManager2(string fromField) : ICollectorManager<SortedDocValuesJoinScoreCollector, Dictionary<BytesRef, JoinScore>>
    {
        public SortedDocValuesJoinScoreCollector NewCollector()
        {
            return new SortedDocValuesJoinScoreCollector(fromField);
        }

        public Dictionary<BytesRef, JoinScore> Reduce(ICollection<SortedDocValuesJoinScoreCollector> collectors)
        {
            return SortedDocValuesJoinScoreCollector.MergeJoinValueMaps(collectors);
        }
    }

    private sealed class AnonymousCollectorManager3(string toField, Dictionary<BytesRef, JoinScore> joinValueToJoinScores) : ICollectorManager<DocToJoinScoreCollector, Dictionary<int, JoinScore>>
    {
        public DocToJoinScoreCollector NewCollector()
        {
            return new DocToJoinScoreCollector(toField, joinValueToJoinScores);
        }

        public Dictionary<int, JoinScore> Reduce(ICollection<DocToJoinScoreCollector> collectors)
        {
            Dictionary<int, JoinScore> merged = new Dictionary<int, JoinScore>();
            foreach (DocToJoinScoreCollector c in collectors)
            {
                merged.PutAll(c.localMap);
            }

            return merged;
        }
    }

    private void AddLinkFields(Random random, Document document, string fieldName, string linkValue, bool multipleValuesPerDocument, bool globalOrdinalJoin)
    {
        document.Add(NewTextField(random, fieldName, linkValue, Field.Store.No));
        int linkInt = (int)uint.Parse(linkValue, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        document.Add(new IntPoint(fieldName + "INT", linkInt));
        document.Add(new FloatPoint(fieldName + "FLOAT", linkInt));
        long linkLong = (long)linkInt << 32 | linkInt;
        document.Add(new LongPoint(fieldName + "LONG", linkLong));
        document.Add(new DoublePoint(fieldName + "DOUBLE", linkLong));

        if (multipleValuesPerDocument)
        {
            document.Add(new SortedSetDocValuesField(fieldName, new BytesRef(linkValue)));
            document.Add(new SortedNumericDocValuesField(fieldName + "INT", linkInt));
            document.Add(new SortedNumericDocValuesField(fieldName + "FLOAT", FloatUtils.FloatToRawIntBits(linkInt)));
            document.Add(new SortedNumericDocValuesField(fieldName + "LONG", linkLong));
            document.Add(new SortedNumericDocValuesField(fieldName + "DOUBLE", BitConverter.DoubleToInt64Bits((double)linkLong)));
        }
        else
        {
            document.Add(new SortedDocValuesField(fieldName, new BytesRef(linkValue)));
            document.Add(new NumericDocValuesField(fieldName + "INT", linkInt));
            document.Add(new FloatDocValuesField(fieldName + "FLOAT", linkInt));
            document.Add(new NumericDocValuesField(fieldName + "LONG", linkLong));
            document.Add(new DoubleDocValuesField(fieldName + "DOUBLE", linkLong));
        }

        if (globalOrdinalJoin)
        {
            document.Add(new SortedDocValuesField("join_field", new BytesRef(linkValue)));
        }
    }

    private TopDocs CreateExpectedTopDocs(string queryValue, bool from, ScoreMode scoreMode, IndexIterationContext context)
    {
        Dictionary<int, JoinScore> hitsToJoinScores;
        if (from)
        {
            hitsToJoinScores = context.fromHitsToJoinScore[queryValue];
        }
        else
        {
            hitsToJoinScores = context.toHitsToJoinScore[queryValue];
        }

        IList<KeyValuePair<int, JoinScore>> hits = new List<KeyValuePair<int, JoinScore>>(hitsToJoinScores.GetEntrySet());
        ((List<KeyValuePair<int, JoinScore>>)hits).Sort((hit1, hit2) =>
        {
            float score1 = hit1.GetValue().Score(scoreMode);
            float score2 = hit2.GetValue().Score(scoreMode);

            int cmp = FloatUtils.Compare(score2, score1);
            if (cmp != 0)
            {
                return cmp;
            }

            return hit1.GetKey() - hit2.GetKey();
        });
        ScoreDoc[] scoreDocs = new ScoreDoc[Math.Min(10, hits.Count)];
        for (int i = 0; i < scoreDocs.Length; i++)
        {
            KeyValuePair<int, JoinScore> hit = hits[i];
            scoreDocs[i] = new ScoreDoc(hit.Key, hit.Value.Score(scoreMode));
        }

        return new TopDocs(new TotalHits(hits.Count, TotalHitsRelation.EqualTo), scoreDocs);
    }

    private BitSet CreateExpectedResult(string queryValue, bool from, IndexReader topLevelReader, IndexIterationContext context)
    {
        Dictionary<string, IList<RandomDoc>> randomValueDocs;
        Dictionary<string, IList<RandomDoc>> linkValueDocuments;
        if (from)
        {
            randomValueDocs = context.randomValueFromDocs;
            linkValueDocuments = context.toDocuments;
        }
        else
        {
            randomValueDocs = context.randomValueToDocs;
            linkValueDocuments = context.fromDocuments;
        }

        BitSet expectedResult = new FixedBitSet(topLevelReader.MaxDoc);
        IList<RandomDoc> matchingDocs = randomValueDocs.GetValueOrDefault(queryValue);
        if (matchingDocs == null)
        {
            return new FixedBitSet(topLevelReader.MaxDoc);
        }

        foreach (RandomDoc matchingDoc in matchingDocs)
        {
            foreach (string linkValue in matchingDoc.linkValues)
            {
                IList<RandomDoc> otherMatchingDocs = linkValueDocuments.GetValueOrDefault(linkValue);
                if (otherMatchingDocs == null)
                {
                    continue;
                }

                foreach (RandomDoc otherSideDoc in otherMatchingDocs)
                {
                    PostingsEnum postingsEnum = MultiTerms.GetTermPostingsEnum(topLevelReader, "id", new BytesRef(otherSideDoc.id), 0);
                    if (Asserts.Enabled && !(postingsEnum != null))
                        throw new InvalidOperationException("postingsEnum!=null");
                    int doc = postingsEnum.NextDoc();
                    expectedResult.Set(doc);
                }
            }
        }

        return expectedResult;
    }

    private class IndexIterationContext
    {
        internal string[] randomUniqueValues;
        internal bool[] randomFrom;
        internal Dictionary<string, IList<RandomDoc>> fromDocuments = new Dictionary<string, IList<RandomDoc>>();
        internal Dictionary<string, IList<RandomDoc>> toDocuments = new Dictionary<string, IList<RandomDoc>>();
        internal Dictionary<string, IList<RandomDoc>> randomValueFromDocs = new Dictionary<string, IList<RandomDoc>>();
        internal Dictionary<string, IList<RandomDoc>> randomValueToDocs = new Dictionary<string, IList<RandomDoc>>();

        internal Dictionary<string, Dictionary<int, JoinScore>> fromHitsToJoinScore = new Dictionary<string, Dictionary<int, JoinScore>>();
        internal Dictionary<string, Dictionary<int, JoinScore>> toHitsToJoinScore = new Dictionary<string, Dictionary<int, JoinScore>>();

        internal OrdinalMap ordinalMap;

        internal Directory dir;
        internal IndexSearcher searcher;

        internal virtual void Dispose()
        {
            searcher.IndexReader.Dispose();
            dir.Dispose();
        }
    }

    private class RandomDoc
    {
        internal readonly string id;
        internal readonly IList<string> linkValues;

        internal RandomDoc(string id, int numberOfLinkValues)
        {
            this.id = id;
            linkValues = new List<string>(numberOfLinkValues);
        }
    }

    private class JoinScore
    {
        internal float minScore = float.PositiveInfinity;
        internal float maxScore = float.NegativeInfinity;
        // Accumulated in double precision, because float addition isn't associative, so summing the
        // same scores
        // in a different order may round to a different float.
        internal double total;
        internal int count;

        internal virtual void AddScore(float score)
        {
            if (score > maxScore)
            {
                maxScore = score;
            }

            if (score < minScore)
            {
                minScore = score;
            }

            total += score;
            count++;
        }

        internal virtual float Score(ScoreMode mode)
        {
            switch (mode)
            {
                case ScoreMode.None:
                    return 1F;
                case ScoreMode.Total:
                    return (float)total;
                case ScoreMode.Avg:
                    return (float)(total / count);
                case ScoreMode.Min:
                    return minScore;
                case ScoreMode.Max:
                    return maxScore;
            }

            throw new ArgumentException("Unsupported ScoreMode: " + mode.Name());
        }
    }

    private abstract class JoinValueCollector : SimpleCollector
    {
        internal readonly Dictionary<BytesRef, JoinScore> localMap = new Dictionary<BytesRef, JoinScore>();
        internal readonly string fromField;
        internal Scorable scorer;

        internal JoinValueCollector(string fromField)
        {
            this.fromField = fromField;
        }

        public sealed override void SetScorer(Scorable s)
        {
            this.scorer = s;
        }

        public sealed override Lucene.Search.ScoreMode ScoreMode => Lucene.Search.ScoreMode.Complete;

        internal static Dictionary<BytesRef, JoinScore> MergeJoinValueMaps<TCollector>(ICollection<TCollector> collectors) where TCollector : JoinValueCollector
        {
            Dictionary<BytesRef, JoinScore> merged = new Dictionary<BytesRef, JoinScore>();
            foreach (JoinValueCollector c in collectors)
            {
                foreach (KeyValuePair<BytesRef, JoinScore> entry in c.localMap.GetEntrySet())
                {
                    merged.Merge(entry.Key, entry.Value, (existing, src) =>
                    {
                        if (src.minScore < existing.minScore)
                        {
                            existing.minScore = src.minScore;
                        }

                        if (src.maxScore > existing.maxScore)
                        {
                            existing.maxScore = src.maxScore;
                        }

                        existing.total += src.total;
                        existing.count += src.count;
                        return existing;
                    });
                }
            }

            return merged;
        }
    }

    private class SortedSetJoinScoreCollector : JoinValueCollector
    {
        private SortedSetDocValues docTermOrds;

        internal SortedSetJoinScoreCollector(string fromField) : base(fromField)
        {
        }

        public override void Collect(int doc)
        {
            if (doc > docTermOrds.DocID)
            {
                docTermOrds.Advance(doc);
            }

            if (doc == docTermOrds.DocID)
            {
                long ord;
                for (int j = 0; j < docTermOrds.DocValueCount; j++)
                {
                    ord = docTermOrds.NextOrd();
                    BytesRef joinValue = docTermOrds.LookupOrd(ord);
                    JoinScore joinScore = localMap.GetValueOrDefault(joinValue);
                    if (joinScore == null)
                    {
                        localMap.Put(BytesRef.DeepCopyOf(joinValue), joinScore = new JoinScore());
                    }

                    joinScore.AddScore(scorer.Score());
                }
            }
        }

        protected override void DoSetNextReader(LeafReaderContext ctx)
        {
            docTermOrds = DocValues.GetSortedSet(ctx.Reader, fromField);
        }
    }

    private class SortedDocValuesJoinScoreCollector : JoinValueCollector
    {
        private SortedDocValues terms;

        internal SortedDocValuesJoinScoreCollector(string fromField) : base(fromField)
        {
        }

        public override void Collect(int doc)
        {
            BytesRef joinValue;
            if (terms.AdvanceExact(doc))
            {
                joinValue = terms.LookupOrd(terms.OrdValue);
            }
            else
            {
                return;
            }

            JoinScore joinScore = localMap.GetValueOrDefault(joinValue);
            if (joinScore == null)
            {
                localMap.Put(BytesRef.DeepCopyOf(joinValue), joinScore = new JoinScore());
            }

            if (LuceneTestCase.Verbose)
            {
                JavaSystem.Out.Println("expected val=" + joinValue.Utf8ToString() + " expected score=" + scorer.Score());
            }

            joinScore.AddScore(scorer.Score());
        }

        protected override void DoSetNextReader(LeafReaderContext ctx)
        {
            terms = DocValues.GetSorted(ctx.Reader, fromField);
        }
    }

    private class DocToJoinScoreCollector : SimpleCollector
    {
        internal readonly Dictionary<int, JoinScore> localMap = new Dictionary<int, JoinScore>();
        private readonly string toField;
        private readonly Dictionary<BytesRef, JoinScore> joinValueToJoinScores;
        private SortedDocValues terms;
        private int docBase;

        internal DocToJoinScoreCollector(string toField, Dictionary<BytesRef, JoinScore> joinValueToJoinScores)
        {
            this.toField = toField;
            this.joinValueToJoinScores = joinValueToJoinScores;
        }

        public override void Collect(int doc)
        {
            BytesRef joinValue;
            if (terms.AdvanceExact(doc))
            {
                joinValue = terms.LookupOrd(terms.OrdValue);
            }
            else
            {
                joinValue = new BytesRef(BytesRef.EmptyBytes);
            }

            JoinScore joinScore = joinValueToJoinScores.GetValueOrDefault(joinValue);
            if (joinScore == null)
            {
                return;
            }

            localMap.Put(docBase + doc, joinScore);
        }

        protected override void DoSetNextReader(LeafReaderContext ctx)
        {
            terms = DocValues.GetSorted(ctx.Reader, toField);
            docBase = ctx.DocBase;
        }

        public override void SetScorer(Scorable scorer)
        {
        }

        public override Lucene.Search.ScoreMode ScoreMode => Lucene.Search.ScoreMode.CompleteNoScores;
    }

    /// <summary>
    /// Numeric joins collect join values concurrently across slices; make sure that many distinct
    /// values collected from many slices with an executor yield the same result as sequential
    /// collection.
    /// </summary>
    public virtual void TestNumericJoinConcurrentCollection()
    {
        int numValues = AtLeast(2000);
        int numFromDocs = numValues * 4;
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random()), NoMergePolicy.Instance)))
        {
            for (int i = 0; i < numFromDocs; i++)
            {
                long value = i % numValues;
                Document doc = new Document();
                doc.Add(new NumericDocValuesField("from", value));
                doc.Add(new SortedNumericDocValuesField("fromMV", value));
                doc.Add(new SortedNumericDocValuesField("fromMV", value + numValues));
                doc.Add(new TextField("body", "a ".Repeat(1 + Random().NextInt(5)), Field.Store.No));
                w.AddDocument(doc);
                if (i % 500 == 499)
                {
                    w.Flush();
                }
            }

            for (long value = 0; value < 2L * numValues; value++)
            {
                Document doc = new Document();
                doc.Add(new LongPoint("to", value));
                w.AddDocument(doc);
            }

            w.Commit();

            TaskScheduler executor = TestTaskSchedulers.CreateLimited(4);
            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                IndexSearcher sequential = new IndexSearcher(reader);
                IndexSearcher concurrent = new IndexSearcher(reader, executor);
                Query fromQuery = new TermQuery(new Term("body", "a"));
                foreach (bool mv in new bool[] { false, true })
                {
                    string fromField = mv ? "fromMV" : "from";
                    foreach (ScoreMode scoreMode in Enum.GetValues<ScoreMode>())
                    {
                        Query expectedQuery = JoinUtil.CreateJoinQuery(fromField, mv, "to", typeof(long), fromQuery, sequential, scoreMode);
                        Query actualQuery = JoinUtil.CreateJoinQuery(fromField, mv, "to", typeof(long), fromQuery, concurrent, scoreMode);
                        AssertEquals(expectedQuery, actualQuery);
                    }
                }
            }
        }
    }

    public virtual void TestTermsJoinConcurrentScorePrecision()
    {
        float score = 0.1F;
        // 13 equal scores show premature rounding: converting each slice's partial sum
        // to float before averaging changes the result.
        int splitCount = 13;
        using (Directory dir = NewDirectory())
        {
            IndexWriterConfig iwc = NewIndexWriterConfig(NoMergePolicy.Instance);
            iwc.MaxBufferedDocs = 1000;
            using (IndexWriter w = new IndexWriter(dir, iwc))
            {
                Document from = new Document();
                from.Add(new SortedDocValuesField("from", new BytesRef("split")));
                w.AddDocument(from);
                from = new Document();
                from.Add(new SortedDocValuesField("from", new BytesRef("expected")));
                w.AddDocument(from);
                w.Flush();

                from = new Document();
                from.Add(new SortedDocValuesField("from", new BytesRef("split")));
                for (int i = 1; i < splitCount; i++)
                {
                    w.AddDocument(from);
                }

                Document to = new Document();
                to.Add(new StringField("to", "expected", Field.Store.Yes));
                w.AddDocument(to);
                to = new Document();
                to.Add(new StringField("to", "split", Field.Store.Yes));
                w.AddDocument(to);
                w.Commit();

                TaskScheduler executor = TestTaskSchedulers.CreateLimited(2);
                using (DirectoryReader reader = DirectoryReader.Open(dir))
                {
                    IndexSearcher searcher = new AnonymousIndexSearcher1(reader, executor);
                    AssertEquals(2, searcher.Slices.Length);

                    Query fromQuery = new BoostQuery(new ConstantScoreQuery(new FieldExistsQuery("from")), score);
                    Query joinQuery = JoinUtil.CreateJoinQuery("from", false, "to", fromQuery, searcher, ScoreMode.Avg);
                    TopDocs topDocs = searcher.Search(joinQuery, 1);
                    AssertEquals(2, topDocs.TotalHits.Value);
                    AssertEquals(splitCount + 1, topDocs.ScoreDocs[0].Doc);
                    AssertEquals("expected", searcher.GetStoredFields().GetDocument(topDocs.ScoreDocs[0].Doc).Get("to"));
                    AssertEquals(score, topDocs.ScoreDocs[0].Score, 0F);
                }
            }
        }
    }

    private static ICollectorManager<ICollector, object> WrapManager<TC, TR>(ICollectorManager<TC, TR> inner) where TC : ICollector
    {
        return new CollectorManagerAdapter<TC, TR>(inner);
    }

    private sealed class CollectorManagerAdapter<TC, TR>(ICollectorManager<TC, TR> inner) : ICollectorManager<ICollector, object> where TC : ICollector
    {
        public ICollector NewCollector() => inner.NewCollector();

        public object Reduce(ICollection<ICollector> collectors) => inner.Reduce(collectors.Cast<TC>().ToList());
    }

    private sealed class AnonymousIndexSearcher1(DirectoryReader reader, TaskScheduler executor) : IndexSearcher(reader, executor)
    {
        protected override LeafSlice[] GetSlices(IList<LeafReaderContext> leaves)
        {
            return IndexSearcher.GetSlices(leaves, int.MaxValue, 1, false);
        }
    }
}
