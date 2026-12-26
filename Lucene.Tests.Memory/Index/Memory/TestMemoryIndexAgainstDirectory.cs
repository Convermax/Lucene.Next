using System.Text;
using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Queries.Spans;
using Lucene.QueryParsers.Classic;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index.Memory;

/// <summary>
/// Verifies that Lucene MemoryIndex and RAM-resident Directory have the same behavior, returning the
/// same results for queries on some randomish indexes.
/// </summary>
public class TestMemoryIndexAgainstDirectory : LuceneTestCaseJupiter
{
    private static readonly HashSet<string> queries = new HashSet<string>();

    [BeforeClass]
    public static void Prepare()
    {
        queries.AddAll(ReadQueries("testqueries.txt"));
        queries.AddAll(ReadQueries("testqueries2.txt"));
    }

    [AfterClass]
    public static void Cleanup()
    {
        queries.Clear();
    }

    /// <summary>
    /// read a set of queries from a resource file
    /// </summary>
    private static HashSet<string> ReadQueries(string resource)
    {
        HashSet<string> queries = new HashSet<string>();
        using (var reader = new StreamReader(typeof(TestMemoryIndexAgainstDirectory).GetResourceAsStream(resource), Encoding.UTF8))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                line = line.Trim();
                if (!line.IsEmpty() && !line.StartsWith("#") && !line.StartsWith("//"))
                {
                    queries.Add(line);
                }
            }

            return queries;
        }
    }

    /// <summary>
    /// runs random tests, up to ITERATIONS times.
    /// </summary>
    public virtual void TestRandomQueries()
    {
        Random random = Random();
        MemoryIndex index = RandomMemoryIndex(random);
        int iterations = TestNightly ? 100 * RandomMultiplier : 10 * RandomMultiplier;
        for (int i = 0; i < iterations; i++)
        {
            AssertAgainstDirectory(random, index);
        }
    }

    /// <summary>
    /// Build a randomish document for both Directory and MemoryIndex, and run all the queries against
    /// it.
    /// </summary>
    public virtual void AssertAgainstDirectory(Random random, MemoryIndex memory)
    {
        memory.Reset();
        StringBuilder fooField = new StringBuilder();
        StringBuilder termField = new StringBuilder();

        // add up to 250 terms to field "foo"
        int numFooTerms = random.NextInt(250 * RandomMultiplier);
        for (int i = 0; i < numFooTerms; i++)
        {
            fooField.Append(" ");
            fooField.Append(RandomTerm(random));
        }

        // add up to 250 terms to field "term"
        int numTermTerms = random.NextInt(250 * RandomMultiplier);
        for (int i = 0; i < numTermTerms; i++)
        {
            termField.Append(" ");
            termField.Append(RandomTerm(random));
        }

        Directory dir = new ByteBuffersDirectory();
        Analyzer analyzer = RandomAnalyzer(random);
        IndexWriter writer = new IndexWriter(dir, new IndexWriterConfig(analyzer) { Codec = TestUtil.AlwaysPostingsFormat(TestUtil.GetDefaultPostingsFormat()) });
        Document doc = new Document();
        Field field1 = NewTextField("foo", fooField.ToString(), Field.Store.No);
        Field field2 = NewTextField("term", termField.ToString(), Field.Store.No);
        doc.Add(field1);
        doc.Add(field2);
        writer.AddDocument(doc);
        writer.Dispose();

        memory.AddField("foo", fooField.ToString(), analyzer);
        memory.AddField("term", termField.ToString(), analyzer);

        LeafReader reader = (LeafReader)memory.CreateSearcher().IndexReader;
        TestUtil.CheckReader(reader);
        DirectoryReader competitor = DirectoryReader.Open(dir);
        DuelReaders(competitor, reader);
        IOUtils.Dispose(reader, competitor);
        AssertAllQueries(memory, dir, analyzer);
        dir.Dispose();
    }

    private void DuelReaders(CompositeReader other, LeafReader memIndexReader)
    {
        Fields memFields = memIndexReader.GetTermVectors().Get(0);
        foreach (string field in FieldInfos.GetIndexedFields(other))
        {
            Terms memTerms = memFields.GetTerms(field);
            Terms iwTerms = memIndexReader.GetTerms(field);
            if (iwTerms == null)
            {
                AssertNull(memTerms);
            }
            else
            {
                NumericDocValues normValues = MultiDocValues.GetNormValues(other, field);
                NumericDocValues memNormValues = memIndexReader.GetNormValues(field);
                if (normValues != null)
                {
                    // mem idx always computes norms on the fly
                    AssertNotNull(memNormValues);
                    AssertEquals(0, normValues.NextDoc());
                    AssertEquals(0, memNormValues.NextDoc());
                    AssertEquals(normValues.LongValue, memNormValues.LongValue);
                }

                AssertNotNull(memTerms);
                AssertEquals(iwTerms.DocCount, memTerms.DocCount);
                AssertEquals(iwTerms.SumDocFreq, memTerms.SumDocFreq);
                AssertEquals(iwTerms.SumTotalTermFreq, memTerms.SumTotalTermFreq);
                TermsEnum iwTermsIter = iwTerms.GetIterator();
                TermsEnum memTermsIter = memTerms.GetIterator();
                if (iwTerms.HasPositions)
                {
                    bool offsets = iwTerms.HasOffsets && memTerms.HasOffsets;

                    while (iwTermsIter.Next() != null)
                    {
                        AssertNotNull(memTermsIter.Next());
                        AssertEquals(iwTermsIter.Term, memTermsIter.Term);
                        PostingsEnum iwDocsAndPos = iwTermsIter.GetPostings(null, PostingsEnum.All);
                        PostingsEnum memDocsAndPos = memTermsIter.GetPostings(null, PostingsEnum.All);
                        while (iwDocsAndPos.NextDoc() != PostingsEnum.NoMoreDocs)
                        {
                            AssertEquals(iwDocsAndPos.DocID, memDocsAndPos.NextDoc());
                            AssertEquals(iwDocsAndPos.Freq, memDocsAndPos.Freq);
                            for (int i = 0; i < iwDocsAndPos.Freq; i++)
                            {
                                AssertEquals("term: " + iwTermsIter.Term.Utf8ToString(), iwDocsAndPos.NextPosition(), memDocsAndPos.NextPosition());
                                if (offsets)
                                {
                                    AssertEquals(iwDocsAndPos.StartOffset, memDocsAndPos.StartOffset);
                                    AssertEquals(iwDocsAndPos.EndOffset, memDocsAndPos.EndOffset);
                                }

                                if (iwTerms.HasPayloads)
                                {
                                    AssertEquals(iwDocsAndPos.GetPayload(), memDocsAndPos.GetPayload());
                                }
                            }
                        }
                    }
                }
                else
                {
                    while (iwTermsIter.Next() != null)
                    {
                        AssertEquals(iwTermsIter.Term, memTermsIter.Term);
                        PostingsEnum iwDocsAndPos = iwTermsIter.GetPostings(null);
                        PostingsEnum memDocsAndPos = memTermsIter.GetPostings(null);
                        while (iwDocsAndPos.NextDoc() != PostingsEnum.NoMoreDocs)
                        {
                            AssertEquals(iwDocsAndPos.DocID, memDocsAndPos.NextDoc());
                            AssertEquals(iwDocsAndPos.Freq, memDocsAndPos.Freq);
                        }
                    }
                }
            }
        }
    }

    /// <summary>
    /// Run all queries against both the Directory and MemoryIndex, ensuring they are the same.
    /// </summary>
    public virtual void AssertAllQueries(MemoryIndex memory, Directory directory, Analyzer analyzer)
    {
        IndexReader reader = DirectoryReader.Open(directory);
        IndexSearcher ram = NewSearcher(reader);
        IndexSearcher mem = memory.CreateSearcher();
        QueryParser qp = new QueryParser("foo", analyzer);
        foreach (string query in queries)
        {
            TopDocs ramDocs = ram.Search(qp.Parse(query), 1);
            TopDocs memDocs = mem.Search(qp.Parse(query), 1);
            AssertEquals(query, ramDocs.TotalHits.Value, memDocs.TotalHits.Value);
        }

        reader.Dispose();
    }

    /// <summary>
    /// Return a random analyzer (Simple, Stop, Standard) to analyze the terms.
    /// </summary>
    private Analyzer RandomAnalyzer(Random random)
    {
        switch (random.NextInt(4))
        {
            case 0:
                return new MockAnalyzer(random, MockTokenizer.Simple, true);
            case 1:
                return new MockAnalyzer(random, MockTokenizer.Simple, true, MockTokenFilter.EnglishStopset);
            case 2:
                return new AnonymousAnalyzer();
            default:
                return new MockAnalyzer(random, MockTokenizer.Whitespace, false);
        }
    }

    private sealed class AnonymousAnalyzer() : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer();
            return new TokenStreamComponents(tokenizer, new CrazyTokenFilter(tokenizer));
        }
    }

    // a tokenfilter that makes all terms starting with 't' empty strings
    internal sealed class CrazyTokenFilter : TokenFilter
    {
        internal readonly ICharTermAttribute termAtt;

        internal CrazyTokenFilter(TokenStream input) : base(input)
        {
            termAtt = AddAttribute<ICharTermAttribute>();
        }

        public override bool IncrementToken()
        {
            if (input.IncrementToken())
            {
                if (termAtt.Length > 0 && termAtt.Buffer[0] == 't')
                {
                    termAtt.SetLength(0);
                }

                return true;
            }
            else
            {
                return false;
            }
        }
    }

    /// <summary>
    /// Some terms to be indexed, in addition to random words. These terms are commonly used in the
    /// queries.
    /// </summary>
    private static readonly string[] TestTerms = new string[] { "term", "Term", "tErm", "TERM", "telm", "stop", "drop", "roll", "phrase", "a", "c", "bar", "blar", "gack", "weltbank", "worlbank", "hello", "on", "the", "apache", "Apache", "copyright", "Copyright" };

    /// <summary>
    /// half of the time, returns a random term from TEST_TERMS. the other half of the time, returns a
    /// random unicode string.
    /// </summary>
    private string RandomTerm(Random random)
    {
        if (random.NextBoolean())
        {
            // return a random TEST_TERM
            return TestTerms[random.NextInt(TestTerms.Length)];
        }
        else
        {
            // return a random unicode term
            return TestUtil.RandomUnicodeString(random);
        }
    }

    public virtual void TestDocsEnumStart()
    {
        Random random = Random();
        Analyzer analyzer = new MockAnalyzer(random);
        MemoryIndex memory = new MemoryIndex(random.NextBoolean(), false, random.NextInt(50) * 1024 * 1024);
        memory.AddField("foo", "bar", analyzer);
        LeafReader reader = (LeafReader)memory.CreateSearcher().IndexReader;
        TestUtil.CheckReader(reader);
        PostingsEnum disi = TestUtil.Docs(random, reader, "foo", new BytesRef("bar"), null, PostingsEnum.None);
        int docid = disi.DocID;
        AssertEquals(-1, docid);
        AssertTrue(disi.NextDoc() != DocIdSetIterator.NoMoreDocs);

        // now reuse and check again
        TermsEnum te = reader.GetTerms("foo").GetIterator();
        AssertTrue(te.SeekExact(new BytesRef("bar")));
        disi = te.GetPostings(disi, PostingsEnum.None);
        docid = disi.DocID;
        AssertEquals(-1, docid);
        AssertTrue(disi.NextDoc() != DocIdSetIterator.NoMoreDocs);
        reader.Dispose();
    }

    private MemoryIndex RandomMemoryIndex(Random random)
    {
        return new MemoryIndex(random.NextBoolean(), random.NextBoolean(), random.NextInt(50) * 1024 * 1024);
    }

    public virtual void TestDocsAndPositionsEnumStart()
    {
        Random random = Random();
        Analyzer analyzer = new MockAnalyzer(random);
        int numIters = AtLeast(random, 3);
        MemoryIndex memory = new MemoryIndex(true, false, random.NextInt(50) * 1024 * 1024);
        for (int i = 0; i < numIters; i++)
        { // check reuse
            memory.AddField("foo", "bar", analyzer);
            LeafReader reader = (LeafReader)memory.CreateSearcher().IndexReader;
            TestUtil.CheckReader(reader);
            AssertEquals(1, reader.GetTerms("foo").SumTotalTermFreq);
            PostingsEnum disi = reader.GetPostings(new Term("foo", "bar"), PostingsEnum.All);
            int docid = disi.DocID;
            AssertEquals(-1, docid);
            AssertTrue(disi.NextDoc() != DocIdSetIterator.NoMoreDocs);
            AssertEquals(0, disi.NextPosition());
            AssertEquals(0, disi.StartOffset);
            AssertEquals(3, disi.EndOffset);

            // now reuse and check again
            TermsEnum te = reader.GetTerms("foo").GetIterator();
            AssertTrue(te.SeekExact(new BytesRef("bar")));
            disi = te.GetPostings(disi);
            docid = disi.DocID;
            AssertEquals(-1, docid);
            AssertTrue(disi.NextDoc() != DocIdSetIterator.NoMoreDocs);
            reader.Dispose();
            memory.Reset();
        }
    }

    // LUCENE-3831
    public virtual void TestNullPointerException()
    {
        Random random = Random();
        RegexpQuery regex = new RegexpQuery(new Term("field", "worl."));
        SpanQuery wrappedquery = new SpanMultiTermQueryWrapper<RegexpQuery>(regex);

        MemoryIndex mindex = RandomMemoryIndex(random);
        mindex.AddField("field", new MockAnalyzer(random).GetTokenStream("field", "hello there"));

        // This throws an NPE
        AssertEquals(0, mindex.Search(wrappedquery), 0.00001F);
        TestUtil.CheckReader(mindex.CreateSearcher().IndexReader);
    }

    // LUCENE-3831
    public virtual void TestPassesIfWrapped()
    {
        Random random = Random();
        RegexpQuery regex = new RegexpQuery(new Term("field", "worl."));
        SpanQuery wrappedquery = new SpanOrQuery(new SpanMultiTermQueryWrapper<RegexpQuery>(regex));

        MemoryIndex mindex = RandomMemoryIndex(random);
        mindex.AddField("field", new MockAnalyzer(random).GetTokenStream("field", "hello there"));

        // This passes though
        AssertEquals(0, mindex.Search(wrappedquery), 0.00001F);
        TestUtil.CheckReader(mindex.CreateSearcher().IndexReader);
    }

    public virtual void TestSameFieldAddedMultipleTimes()
    {
        Random random = Random();
        MemoryIndex mindex = RandomMemoryIndex(random);
        MockAnalyzer mockAnalyzer = new MockAnalyzer(random);
        mindex.AddField("field", "the quick brown fox", mockAnalyzer);
        mindex.AddField("field", "jumps over the", mockAnalyzer);
        LeafReader reader = (LeafReader)mindex.CreateSearcher().IndexReader;
        TestUtil.CheckReader(reader);
        AssertEquals(7, reader.GetTerms("field").SumTotalTermFreq);
        PhraseQuery query = new PhraseQuery("field", "fox", "jumps");
        AssertTrue(mindex.Search(query) > 0.1);
        mindex.Reset();
        mockAnalyzer.SetPositionIncrementGap(1 + random.NextInt(10));
        mindex.AddField("field", "the quick brown fox", mockAnalyzer);
        mindex.AddField("field", "jumps over the", mockAnalyzer);
        AssertEquals(0, mindex.Search(query), 0.00001F);
        query = new PhraseQuery(10, "field", "fox", "jumps");
        AssertTrue("posGap" + mockAnalyzer.GetPositionIncrementGap("field"), mindex.Search(query) > 0.0001);
        TestUtil.CheckReader(mindex.CreateSearcher().IndexReader);
    }

    public virtual void TestNonExistentField()
    {
        Random random = Random();
        MemoryIndex mindex = RandomMemoryIndex(random);
        MockAnalyzer mockAnalyzer = new MockAnalyzer(random);
        mindex.AddField("field", "the quick brown fox", mockAnalyzer);
        LeafReader reader = (LeafReader)mindex.CreateSearcher().IndexReader;
        TestUtil.CheckReader(reader);
        AssertNull(reader.GetNumericDocValues("not-in-index"));
        AssertNull(reader.GetNormValues("not-in-index"));
        AssertNull(reader.GetPostings(new Term("not-in-index", "foo")));
        AssertNull(reader.GetPostings(new Term("not-in-index", "foo"), PostingsEnum.All));
        AssertNull(reader.GetTerms("not-in-index"));
    }

    public virtual void TestDocValuesMemoryIndexVsNormalIndex()
    {
        Random random = Random();
        Document doc = new Document();
        long randomLong = random.NextLong();
        doc.Add(new NumericDocValuesField("numeric", randomLong));
        int numValues = AtLeast(random, 5);
        for (int i = 0; i < numValues; i++)
        {
            randomLong = random.NextLong();
            doc.Add(new SortedNumericDocValuesField("sorted_numeric", randomLong));
            if (random.NextBoolean())
            {
                // randomly duplicate field/value
                doc.Add(new SortedNumericDocValuesField("sorted_numeric", randomLong));
            }
        }

        BytesRef randomTerm = new BytesRef(RandomTerm(random));
        doc.Add(new BinaryDocValuesField("binary", randomTerm));
        if (random.NextBoolean())
        {
            doc.Add(new StringField("binary", randomTerm, Field.Store.No));
        }

        randomTerm = new BytesRef(RandomTerm(random));
        doc.Add(new SortedDocValuesField("sorted", randomTerm));
        if (random.NextBoolean())
        {
            doc.Add(new StringField("sorted", randomTerm, Field.Store.No));
        }

        numValues = AtLeast(random, 5);
        for (int i = 0; i < numValues; i++)
        {
            randomTerm = new BytesRef(RandomTerm(random));
            doc.Add(new SortedSetDocValuesField("sorted_set", randomTerm));
            if (random.NextBoolean())
            {
                // randomly duplicate field/value
                doc.Add(new SortedSetDocValuesField("sorted_set", randomTerm));
            }

            if (random.NextBoolean())
            {
                // randomly just add a normal string field
                doc.Add(new StringField("sorted_set", randomTerm, Field.Store.No));
            }
        }

        MockAnalyzer mockAnalyzer = new MockAnalyzer(random);
        MemoryIndex memoryIndex = MemoryIndex.FromDocument(doc, mockAnalyzer);
        IndexReader indexReader = memoryIndex.CreateSearcher().IndexReader;
        LeafReader leafReader = indexReader.Leaves[0].Reader;

        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(random, mockAnalyzer));
        writer.AddDocument(doc);
        writer.Dispose();
        IndexReader controlIndexReader = DirectoryReader.Open(dir);
        LeafReader controlLeafReader = controlIndexReader.Leaves[0].Reader;

        NumericDocValues numericDocValues = leafReader.GetNumericDocValues("numeric");
        NumericDocValues controlNumericDocValues = controlLeafReader.GetNumericDocValues("numeric");
        AssertEquals(0, numericDocValues.NextDoc());
        AssertEquals(0, controlNumericDocValues.NextDoc());
        AssertEquals(controlNumericDocValues.LongValue, numericDocValues.LongValue);

        SortedNumericDocValues sortedNumericDocValues = leafReader.GetSortedNumericDocValues("sorted_numeric");
        AssertEquals(0, sortedNumericDocValues.NextDoc());
        SortedNumericDocValues controlSortedNumericDocValues = controlLeafReader.GetSortedNumericDocValues("sorted_numeric");
        AssertEquals(0, controlSortedNumericDocValues.NextDoc());
        AssertEquals(controlSortedNumericDocValues.DocValueCount, sortedNumericDocValues.DocValueCount);
        for (int i = 0; i < controlSortedNumericDocValues.DocValueCount; i++)
        {
            AssertEquals(controlSortedNumericDocValues.NextValue(), sortedNumericDocValues.NextValue());
        }

        BinaryDocValues binaryDocValues = leafReader.GetBinaryDocValues("binary");
        BinaryDocValues controlBinaryDocValues = controlLeafReader.GetBinaryDocValues("binary");
        AssertEquals(0, binaryDocValues.NextDoc());
        AssertEquals(0, controlBinaryDocValues.NextDoc());
        AssertEquals(controlBinaryDocValues.BinaryValue, binaryDocValues.BinaryValue);

        SortedDocValues sortedDocValues = leafReader.GetSortedDocValues("sorted");
        SortedDocValues controlSortedDocValues = controlLeafReader.GetSortedDocValues("sorted");
        AssertEquals(controlSortedDocValues.ValueCount, sortedDocValues.ValueCount);
        AssertEquals(0, sortedDocValues.NextDoc());
        AssertEquals(0, controlSortedDocValues.NextDoc());
        AssertEquals(controlSortedDocValues.OrdValue, sortedDocValues.OrdValue);
        AssertEquals(controlSortedDocValues.LookupOrd(0), sortedDocValues.LookupOrd(0));

        SortedSetDocValues sortedSetDocValues = leafReader.GetSortedSetDocValues("sorted_set");
        AssertEquals(0, sortedSetDocValues.NextDoc());
        SortedSetDocValues controlSortedSetDocValues = controlLeafReader.GetSortedSetDocValues("sorted_set");
        AssertEquals(0, controlSortedSetDocValues.NextDoc());
        AssertEquals(controlSortedSetDocValues.ValueCount, sortedSetDocValues.ValueCount);
        for (int i = 0; i < controlSortedSetDocValues.DocValueCount; i++)
        {
            long controlOrd = controlSortedSetDocValues.NextOrd();
            AssertEquals(controlOrd, sortedSetDocValues.NextOrd());
            AssertEquals(controlSortedSetDocValues.LookupOrd(controlOrd), sortedSetDocValues.LookupOrd(controlOrd));
        }

        indexReader.Dispose();
        controlIndexReader.Dispose();
        dir.Dispose();
    }

    public virtual void TestNormsWithDocValues()
    {
        Random random = Random();
        MemoryIndex mi = new MemoryIndex(true, true);
        MockAnalyzer mockAnalyzer = new MockAnalyzer(random);

        mi.AddField(new BinaryDocValuesField("text", new BytesRef("quick brown fox")), mockAnalyzer);
        mi.AddField(new TextField("text", "quick brown fox", Field.Store.No), mockAnalyzer);
        LeafReader leafReader = mi.CreateSearcher().IndexReader.Leaves[0].Reader;

        Document doc = new Document();
        doc.Add(new BinaryDocValuesField("text", new BytesRef("quick brown fox")));
        Field field = new TextField("text", "quick brown fox", Field.Store.No);
        doc.Add(field);
        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(random, mockAnalyzer));
        writer.AddDocument(doc);
        writer.Dispose();

        IndexReader controlIndexReader = DirectoryReader.Open(dir);
        LeafReader controlLeafReader = controlIndexReader.Leaves[0].Reader;

        NumericDocValues norms = controlLeafReader.GetNormValues("text");
        AssertEquals(0, norms.NextDoc());
        NumericDocValues norms2 = leafReader.GetNormValues("text");
        AssertEquals(0, norms2.NextDoc());
        AssertEquals(norms.LongValue, norms2.LongValue);

        controlIndexReader.Dispose();
        dir.Dispose();
    }

    public virtual void TestPointValuesMemoryIndexVsNormalIndex()
    {
        Random random = Random();
        int size = AtLeast(random, 12);

        IList<int> randomValues = new List<int>();

        Document doc = new Document();
        foreach (int randomInteger in Enumerable.Range(0, size).Select(_ => random.NextInt()).ToArray())
        {
            doc.Add(new IntPoint("int", randomInteger));
            randomValues.Add(randomInteger);
            doc.Add(new LongPoint("long", randomInteger));
            doc.Add(new FloatPoint("float", randomInteger));
            doc.Add(new DoublePoint("double", randomInteger));
        }

        MockAnalyzer mockAnalyzer = new MockAnalyzer(random);
        MemoryIndex memoryIndex = MemoryIndex.FromDocument(doc, mockAnalyzer);
        IndexSearcher memoryIndexSearcher = memoryIndex.CreateSearcher();

        Directory dir = NewDirectory(random);
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(random, mockAnalyzer));
        writer.AddDocument(doc);
        writer.Dispose();
        IndexReader controlIndexReader = DirectoryReader.Open(dir);
        IndexSearcher controlIndexSearcher = new IndexSearcher(controlIndexReader);

        Func<int> valueSupplier = () => randomValues[random.NextInt(randomValues.Count)];
        Query[] queries = new Query[] { IntPoint.NewExactQuery("int", valueSupplier()), LongPoint.NewExactQuery("long", valueSupplier()), FloatPoint.NewExactQuery("float", valueSupplier()), DoublePoint.NewExactQuery("double", valueSupplier()), IntPoint.NewSetQuery("int", valueSupplier(), valueSupplier()), LongPoint.NewSetQuery("long", valueSupplier(), valueSupplier()), FloatPoint.NewSetQuery("float", valueSupplier(), valueSupplier()), DoublePoint.NewSetQuery("double", valueSupplier(), valueSupplier()), IntPoint.NewRangeQuery("int", valueSupplier(), valueSupplier()), LongPoint.NewRangeQuery("long", valueSupplier(), valueSupplier()), FloatPoint.NewRangeQuery("float", valueSupplier(), valueSupplier()), DoublePoint.NewRangeQuery("double", valueSupplier(), valueSupplier()) };
        foreach (Query query in queries)
        {
            AssertEquals(controlIndexSearcher.Count(query), controlIndexSearcher.Count(query));
        }

        memoryIndexSearcher.IndexReader.Dispose();
        controlIndexReader.Dispose();
        dir.Dispose();
    }

    public virtual void TestDuelMemIndex()
    {
        Random random = Random();
        LineFileDocs lineFileDocs = new LineFileDocs(random);
        int numDocs = AtLeast(random, 10);
        MemoryIndex memory = RandomMemoryIndex(random);
        for (int i = 0; i < numDocs; i++)
        {
            Directory dir = NewDirectory(random);
            MockAnalyzer mockAnalyzer = new MockAnalyzer(random);
            mockAnalyzer.SetMaxTokenLength(TestUtil.NextInt(random, 1, IndexWriter.MaxTermLength));
            IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(random, mockAnalyzer));
            Document nextDoc = lineFileDocs.NextDoc();
            Document doc = new Document();
            foreach (IIndexableField field in nextDoc.Fields)
            {
                if (field.FieldType.IndexOptions != IndexOptions.None)
                {
                    doc.Add(field);
                    if (random.NextInt(3) == 0)
                    {
                        doc.Add(field); // randomly add the same field twice
                    }
                }
            }

            writer.AddDocument(doc);
            writer.Dispose();
            foreach (IIndexableField field in doc)
            {
                memory.AddField(field.Name, field.StringValue, mockAnalyzer);
            }

            DirectoryReader competitor = DirectoryReader.Open(dir);
            LeafReader memIndexReader = (LeafReader)memory.CreateSearcher().IndexReader;
            TestUtil.CheckReader(memIndexReader);
            DuelReaders(competitor, memIndexReader);
            IOUtils.Dispose(competitor, memIndexReader);
            memory.Reset();
            dir.Dispose();
        }

        lineFileDocs.Dispose();
    }

    // LUCENE-4880
    public virtual void TestEmptyString()
    {
        MemoryIndex memory = new MemoryIndex();
        memory.AddField("foo", new CannedTokenStream(new Lucene.Tests.Analysis.Token("", 0, 5)));
        IndexSearcher searcher = memory.CreateSearcher();
        TopDocs docs = searcher.Search(new TermQuery(new Term("foo", "")), 10);
        AssertEquals(1, docs.TotalHits.Value);
        TestUtil.CheckReader(searcher.IndexReader);
    }

    public virtual void TestDuelMemoryIndexCoreDirectoryWithArrayField()
    {
        Random random = Random();
        string field_name = "text";
        MockAnalyzer mockAnalyzer = new MockAnalyzer(random);
        if (random.NextBoolean())
        {
            mockAnalyzer.SetOffsetGap(random.NextInt(100));
        }
        // index into a random directory
        FieldType type = new FieldType(TextField.TypeStored);
        type.StoreTermVectorOffsets = true;
        type.StoreTermVectorPayloads = false;
        type.StoreTermVectorPositions = true;
        type.StoreTermVectors = true;
        type.Freeze();

        Document doc = new Document();
        doc.Add(new Field(field_name, "la la", type));
        doc.Add(new Field(field_name, "foo bar foo bar foo", type));

        Directory dir = NewDirectory();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(random, mockAnalyzer));
        writer.UpdateDocument(new Term("id", "1"), doc);
        writer.Commit();
        writer.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir);

        // Index document in Memory index
        MemoryIndex memIndex = new MemoryIndex(true);
        memIndex.AddField(field_name, "la la", mockAnalyzer);
        memIndex.AddField(field_name, "foo bar foo bar foo", mockAnalyzer);

        // compare term vectors
        Terms ramTv = reader.GetTermVectors().Get(0, field_name);
        IndexReader memIndexReader = memIndex.CreateSearcher().IndexReader;
        TestUtil.CheckReader(memIndexReader);
        Terms memTv = memIndexReader.GetTermVectors().Get(0, field_name);

        CompareTermVectors(ramTv, memTv, field_name);
        memIndexReader.Dispose();
        reader.Dispose();
        dir.Dispose();
    }

    protected virtual void CompareTermVectors(Terms terms, Terms memTerms, string field_name)
    {
        TermsEnum termEnum = terms.GetIterator();
        TermsEnum memTermEnum = memTerms.GetIterator();

        while (termEnum.Next() != null)
        {
            AssertNotNull(memTermEnum.Next());
            AssertEquals(memTermEnum.TotalTermFreq, termEnum.TotalTermFreq);

            PostingsEnum docsPosEnum = termEnum.GetPostings(null, PostingsEnum.Positions);
            PostingsEnum memDocsPosEnum = memTermEnum.GetPostings(null, PostingsEnum.Positions);
            string currentTerm = termEnum.Term.Utf8ToString();

            AssertEquals("Token mismatch for field: " + field_name, memTermEnum.Term.Utf8ToString(), currentTerm);

            docsPosEnum.NextDoc();
            memDocsPosEnum.NextDoc();

            int freq = docsPosEnum.Freq;
            AssertEquals(memDocsPosEnum.Freq, freq);
            for (int i = 0; i < freq; i++)
            {
                string failDesc = " (field:" + field_name + " term:" + currentTerm + ")";
                int memPos = memDocsPosEnum.NextPosition();
                int pos = docsPosEnum.NextPosition();
                AssertEquals("Position test failed" + failDesc, pos, memPos);
                AssertEquals("Start offset test failed" + failDesc, docsPosEnum.StartOffset, memDocsPosEnum.StartOffset);
                AssertEquals("End offset test failed" + failDesc, docsPosEnum.EndOffset, memDocsPosEnum.EndOffset);
                AssertEquals("Missing payload test failed" + failDesc, docsPosEnum.GetPayload(), memDocsPosEnum.GetPayload());
            }
        }

        AssertNull("Still some tokens not processed", memTermEnum.Next());
    }
}
