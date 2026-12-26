using System.Text;
using Lucene.Analysis;
using Lucene.Analysis.Standard;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Support.MatcherAssert.Matchers;

namespace Lucene.Index.Memory;

public class TestMemoryIndex : LuceneTestCaseJupiter
{
    private MockAnalyzer analyzer;

    public override void SetUp()
    {
        base.SetUp();
        Random random = Random();
        analyzer = new MockAnalyzer(random);
        analyzer.SetEnableChecks(false); // MemoryIndex can close a TokenStream on init error
    }

    public virtual void TestFreezeAPI()
    {
        MemoryIndex mi = new MemoryIndex();
        mi.AddField("f1", "some text", analyzer);

        AssertNotEquals(0.0F, mi.Search(MatchAllDocsQuery.Instance));
        AssertNotEquals(0.0F, mi.Search(new TermQuery(new Term("f1", "some"))));

        // check we can add a new field after searching
        mi.AddField("f2", "some more text", analyzer);
        AssertNotEquals(0.0F, mi.Search(new TermQuery(new Term("f2", "some"))));

        // freeze!
        mi.Freeze();

        Exception expected = ExpectThrows<Exception>(typeof(Exception), () => mi.AddField("f3", "and yet more", analyzer));
        MatcherAssert.AssertThat(expected.Message, ContainsString("frozen"));

        expected = ExpectThrows<Exception>(typeof(Exception), () => mi.SetSimilarity(new BM25Similarity(1, 1)));
        MatcherAssert.AssertThat(expected.Message, ContainsString("frozen"));

        AssertNotEquals(0.0F, mi.Search(new TermQuery(new Term("f1", "some"))));

        mi.Reset();
        mi.AddField("f1", "wibble", analyzer);
        AssertEquals(0.0F, mi.Search(new TermQuery(new Term("f1", "some"))), 0);
        AssertNotEquals(0.0F, mi.Search(new TermQuery(new Term("f1", "wibble"))));

        // check we can set the Similarity again
        mi.SetSimilarity(new ClassicSimilarity());
    }

    public virtual void TestSeekByTermOrd()
    {
        MemoryIndex mi = new MemoryIndex();
        mi.AddField("field", "some terms be here", analyzer);
        IndexSearcher searcher = mi.CreateSearcher();
        LeafReader reader = (LeafReader)searcher.IndexReader;
        TermsEnum terms = reader.GetTerms("field").GetIterator();
        terms.SeekExact(0);
        AssertEquals("be", terms.Term.Utf8ToString());
        TestUtil.CheckReader(reader);
    }

    public virtual void TestFieldsOnlyReturnsIndexedFields()
    {
        Document doc = new Document();

        doc.Add(new NumericDocValuesField("numeric", 29L));
        doc.Add(new TextField("text", "some text", Field.Store.No));

        MemoryIndex mi = MemoryIndex.FromDocument(doc, analyzer);
        IndexSearcher searcher = mi.CreateSearcher();
        IndexReader reader = searcher.IndexReader;

        AssertEquals(reader.GetTermVectors().Get(0).Count, 1);
    }

    public virtual void TestReaderConsistency()
    {
        Analyzer analyzer = new MockPayloadAnalyzer();

        // defaults
        MemoryIndex mi = new MemoryIndex();
        mi.AddField("field", "some terms be here", analyzer);
        TestUtil.CheckReader(mi.CreateSearcher().IndexReader);

        // all combinations of offsets/payloads options
        mi = new MemoryIndex(true, true);
        mi.AddField("field", "some terms be here", analyzer);
        TestUtil.CheckReader(mi.CreateSearcher().IndexReader);

        mi = new MemoryIndex(true, false);
        mi.AddField("field", "some terms be here", analyzer);
        TestUtil.CheckReader(mi.CreateSearcher().IndexReader);

        mi = new MemoryIndex(false, true);
        mi.AddField("field", "some terms be here", analyzer);
        TestUtil.CheckReader(mi.CreateSearcher().IndexReader);

        mi = new MemoryIndex(false, false);
        mi.AddField("field", "some terms be here", analyzer);
        TestUtil.CheckReader(mi.CreateSearcher().IndexReader);

        analyzer.Dispose();
    }

    public virtual void TestSimilarities()
    {
        MemoryIndex mi = new MemoryIndex();
        mi.AddField("f1", "a long text field that contains many many terms", analyzer);

        IndexSearcher searcher = mi.CreateSearcher();
        LeafReader reader = (LeafReader)searcher.IndexReader;
        NumericDocValues norms = reader.GetNormValues("f1");
        AssertEquals(0, norms.NextDoc());
        float n1 = norms.LongValue;

        // Norms are re-computed when we change the Similarity
        mi.SetSimilarity(new AnonymousSimilarity());
        norms = reader.GetNormValues("f1");
        AssertEquals(0, norms.NextDoc());
        float n2 = norms.LongValue;

        AssertTrue(n1 != n2);
        TestUtil.CheckReader(reader);
    }

    private sealed class AnonymousSimilarity() : Similarity
    {
        public override long ComputeNorm(FieldInvertState state)
        {
            return 74;
        }

        public override SimScorer GetScorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
        {
            throw new NotSupportedException();
        }
    }

    public virtual void TestOmitNorms()
    {
        MemoryIndex mi = new MemoryIndex();
        FieldType ft = new FieldType();
        ft.IsTokenized = true;
        ft.IndexOptions = IndexOptions.DocsAndFreqs;
        ft.OmitNorms = true;
        mi.AddField(new Field("f1", "some text in here", ft), analyzer);
        mi.Freeze();

        LeafReader leader = (LeafReader)mi.CreateSearcher().IndexReader;
        NumericDocValues norms = leader.GetNormValues("f1");
        AssertNull(norms);
    }

    public virtual void TestBuildFromDocument()
    {
        Document doc = new Document();
        doc.Add(new TextField("field1", "some text", Field.Store.No));
        doc.Add(new TextField("field1", "some more text", Field.Store.No));
        doc.Add(new StringField("field2", "untokenized text", Field.Store.No));

        analyzer.SetPositionIncrementGap(100);

        MemoryIndex mi = MemoryIndex.FromDocument(doc, analyzer);

        AssertNotEquals(0.0F, mi.Search(new TermQuery(new Term("field1", "text"))));
        AssertEquals(0.0F, mi.Search(new TermQuery(new Term("field2", "text"))), 0);
        AssertNotEquals(0.0F, mi.Search(new TermQuery(new Term("field2", "untokenized text"))));

        AssertEquals(0.0F, mi.Search(new TermQuery(new Term("field1", "some more text"))), 0);
        AssertNotEquals(0.0F, mi.Search(new PhraseQuery("field1", "some", "more", "text")));
        AssertNotEquals(0.0F, mi.Search(new PhraseQuery("field1", "some", "text")));
        AssertEquals(0.0F, mi.Search(new PhraseQuery("field1", "text", "some")), 0);
    }

    public virtual void TestDocValues()
    {
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("numeric", 29L));
        doc.Add(new SortedNumericDocValuesField("sorted_numeric", 33L));
        doc.Add(new SortedNumericDocValuesField("sorted_numeric", 32L));
        doc.Add(new SortedNumericDocValuesField("sorted_numeric", 32L));
        doc.Add(new SortedNumericDocValuesField("sorted_numeric", 31L));
        doc.Add(new SortedNumericDocValuesField("sorted_numeric", 30L));
        doc.Add(new BinaryDocValuesField("binary", new BytesRef("a")));
        doc.Add(new SortedDocValuesField("sorted", new BytesRef("b")));
        doc.Add(new SortedSetDocValuesField("sorted_set", new BytesRef("f")));
        doc.Add(new SortedSetDocValuesField("sorted_set", new BytesRef("d")));
        doc.Add(new SortedSetDocValuesField("sorted_set", new BytesRef("d")));
        doc.Add(new SortedSetDocValuesField("sorted_set", new BytesRef("c")));

        MemoryIndex mi = MemoryIndex.FromDocument(doc, analyzer);
        LeafReader leafReader = mi.CreateSearcher().IndexReader.Leaves[0].Reader;
        NumericDocValues numericDocValues = leafReader.GetNumericDocValues("numeric");
        AssertEquals(0, numericDocValues.NextDoc());
        AssertEquals(29L, numericDocValues.LongValue);
        AssertEquals(DocIdSetIterator.NoMoreDocs, numericDocValues.NextDoc());
        SortedNumericDocValues sortedNumericDocValues = leafReader.GetSortedNumericDocValues("sorted_numeric");
        AssertEquals(0, sortedNumericDocValues.NextDoc());
        AssertEquals(5, sortedNumericDocValues.DocValueCount);
        AssertEquals(30L, sortedNumericDocValues.NextValue());
        AssertEquals(31L, sortedNumericDocValues.NextValue());
        AssertEquals(32L, sortedNumericDocValues.NextValue());
        AssertEquals(32L, sortedNumericDocValues.NextValue());
        AssertEquals(33L, sortedNumericDocValues.NextValue());
        AssertEquals(DocIdSetIterator.NoMoreDocs, sortedNumericDocValues.NextDoc());
        BinaryDocValues binaryDocValues = leafReader.GetBinaryDocValues("binary");
        AssertEquals(0, binaryDocValues.NextDoc());
        AssertEquals("a", binaryDocValues.BinaryValue.Utf8ToString());
        AssertEquals(DocIdSetIterator.NoMoreDocs, binaryDocValues.NextDoc());
        SortedDocValues sortedDocValues = leafReader.GetSortedDocValues("sorted");
        AssertEquals(0, sortedDocValues.NextDoc());
        AssertEquals("b", sortedDocValues.LookupOrd(sortedDocValues.OrdValue).Utf8ToString());
        AssertEquals(0, sortedDocValues.OrdValue);
        AssertEquals("b", sortedDocValues.LookupOrd(0).Utf8ToString());
        AssertEquals(DocIdSetIterator.NoMoreDocs, sortedDocValues.NextDoc());
        SortedSetDocValues sortedSetDocValues = leafReader.GetSortedSetDocValues("sorted_set");
        AssertEquals(3, sortedSetDocValues.ValueCount);
        AssertEquals(0, sortedSetDocValues.NextDoc());
        AssertEquals(3, sortedSetDocValues.DocValueCount);
        AssertEquals(0L, sortedSetDocValues.NextOrd());
        AssertEquals(1L, sortedSetDocValues.NextOrd());
        AssertEquals(2L, sortedSetDocValues.NextOrd());
        AssertEquals("c", sortedSetDocValues.LookupOrd(0L).Utf8ToString());
        AssertEquals("d", sortedSetDocValues.LookupOrd(1L).Utf8ToString());
        AssertEquals("f", sortedSetDocValues.LookupOrd(2L).Utf8ToString());
        AssertEquals(DocIdSetIterator.NoMoreDocs, sortedDocValues.NextDoc());
    }

    public virtual void TestDocValues_resetIterator()
    {
        Document doc = new Document();

        doc.Add(new SortedSetDocValuesField("sorted_set", new BytesRef("f")));
        doc.Add(new SortedSetDocValuesField("sorted_set", new BytesRef("d")));
        doc.Add(new SortedSetDocValuesField("sorted_set", new BytesRef("d")));
        doc.Add(new SortedSetDocValuesField("sorted_set", new BytesRef("c")));

        doc.Add(new SortedNumericDocValuesField("sorted_numeric", 33L));
        doc.Add(new SortedNumericDocValuesField("sorted_numeric", 32L));
        doc.Add(new SortedNumericDocValuesField("sorted_numeric", 32L));
        doc.Add(new SortedNumericDocValuesField("sorted_numeric", 31L));
        doc.Add(new SortedNumericDocValuesField("sorted_numeric", 30L));

        MemoryIndex mi = MemoryIndex.FromDocument(doc, analyzer);
        LeafReader leafReader = mi.CreateSearcher().IndexReader.Leaves[0].Reader;

        SortedSetDocValues sortedSetDocValues = leafReader.GetSortedSetDocValues("sorted_set");
        AssertEquals(3, sortedSetDocValues.ValueCount);
        for (int times = 0; times < 3; times++)
        {
            AssertTrue(sortedSetDocValues.AdvanceExact(0));
            AssertEquals(3, sortedSetDocValues.DocValueCount);
            AssertEquals(0L, sortedSetDocValues.NextOrd());
            AssertEquals(1L, sortedSetDocValues.NextOrd());
            AssertEquals(2L, sortedSetDocValues.NextOrd());
        }

        SortedNumericDocValues sortedNumericDocValues = leafReader.GetSortedNumericDocValues("sorted_numeric");
        for (int times = 0; times < 3; times++)
        {
            AssertTrue(sortedNumericDocValues.AdvanceExact(0));
            AssertEquals(5, sortedNumericDocValues.DocValueCount);
            AssertEquals(30L, sortedNumericDocValues.NextValue());
            AssertEquals(31L, sortedNumericDocValues.NextValue());
            AssertEquals(32L, sortedNumericDocValues.NextValue());
            AssertEquals(32L, sortedNumericDocValues.NextValue());
            AssertEquals(33L, sortedNumericDocValues.NextValue());
        }
    }

    public virtual void TestInvalidDocValuesUsage()
    {
        Document doc = new Document();
        doc.Add(new NumericDocValuesField("field", 29L));
        doc.Add(new BinaryDocValuesField("field", new BytesRef("30")));
        try
        {
            MemoryIndex.FromDocument(doc, analyzer);
        }
        catch (ArgumentException e)
        {
            AssertEquals("cannot change DocValues type from NUMERIC to BINARY for field \"field\"", e.Message);
        }

        doc = new Document();
        doc.Add(new NumericDocValuesField("field", 29L));
        doc.Add(new NumericDocValuesField("field", 30L));
        try
        {
            MemoryIndex.FromDocument(doc, analyzer);
        }
        catch (ArgumentException e)
        {
            AssertEquals("Only one value per field allowed for [NUMERIC] doc values field [field]", e.Message);
        }

        doc = new Document();
        doc.Add(new TextField("field", "a b", Field.Store.No));
        doc.Add(new BinaryDocValuesField("field", new BytesRef("a")));
        doc.Add(new BinaryDocValuesField("field", new BytesRef("b")));
        try
        {
            MemoryIndex.FromDocument(doc, analyzer);
        }
        catch (ArgumentException e)
        {
            AssertEquals("Only one value per field allowed for [BINARY] doc values field [field]", e.Message);
        }

        doc = new Document();
        doc.Add(new SortedDocValuesField("field", new BytesRef("a")));
        doc.Add(new SortedDocValuesField("field", new BytesRef("b")));
        doc.Add(new TextField("field", "a b", Field.Store.No));
        try
        {
            MemoryIndex.FromDocument(doc, analyzer);
        }
        catch (ArgumentException e)
        {
            AssertEquals("Only one value per field allowed for [SORTED] doc values field [field]", e.Message);
        }
    }

    public virtual void TestDocValuesDoNotAffectBoostPositionsOrOffset()
    {
        Document doc = new Document();
        doc.Add(new BinaryDocValuesField("text", new BytesRef("quick brown fox")));
        doc.Add(new TextField("text", "quick brown fox", Field.Store.No));
        MemoryIndex mi = MemoryIndex.FromDocument(doc, analyzer, true, true);
        LeafReader leafReader = mi.CreateSearcher().IndexReader.Leaves[0].Reader;
        TermsEnum tenum = leafReader.GetTerms("text").GetIterator();

        AssertEquals("brown", tenum.Next().Utf8ToString());
        PostingsEnum penum = tenum.GetPostings(null, PostingsEnum.Offsets);
        AssertEquals(0, penum.NextDoc());
        AssertEquals(1, penum.Freq);
        AssertEquals(1, penum.NextPosition());
        AssertEquals(6, penum.StartOffset);
        AssertEquals(11, penum.EndOffset);

        AssertEquals("fox", tenum.Next().Utf8ToString());
        penum = tenum.GetPostings(penum, PostingsEnum.Offsets);
        AssertEquals(0, penum.NextDoc());
        AssertEquals(1, penum.Freq);
        AssertEquals(2, penum.NextPosition());
        AssertEquals(12, penum.StartOffset);
        AssertEquals(15, penum.EndOffset);

        AssertEquals("quick", tenum.Next().Utf8ToString());
        penum = tenum.GetPostings(penum, PostingsEnum.Offsets);
        AssertEquals(0, penum.NextDoc());
        AssertEquals(1, penum.Freq);
        AssertEquals(0, penum.NextPosition());
        AssertEquals(0, penum.StartOffset);
        AssertEquals(5, penum.EndOffset);

        BinaryDocValues binaryDocValues = leafReader.GetBinaryDocValues("text");
        AssertEquals(0, binaryDocValues.NextDoc());
        AssertEquals("quick brown fox", binaryDocValues.BinaryValue.Utf8ToString());
    }

    public virtual void TestBigBinaryDocValues()
    {
        Random random = Random();
        Document doc = new Document();
        byte[] bytes = RandomBytes.RandomBytesOfLength(random, 33 * 1024);
        doc.Add(new BinaryDocValuesField("binary", new BytesRef(bytes)));
        MemoryIndex mi = MemoryIndex.FromDocument(doc, analyzer, true, true);
        LeafReader leafReader = mi.CreateSearcher().IndexReader.Leaves[0].Reader;
        BinaryDocValues binaryDocValues = leafReader.GetBinaryDocValues("binary");
        AssertEquals(0, binaryDocValues.NextDoc());
        AssertArrayEquals(bytes, binaryDocValues.BinaryValue.Bytes);
    }

    public virtual void TestBigSortedDocValues()
    {
        Random random = Random();
        Document doc = new Document();
        byte[] bytes = RandomBytes.RandomBytesOfLength(random, 33 * 1024);
        doc.Add(new SortedDocValuesField("binary", new BytesRef(bytes)));
        MemoryIndex mi = MemoryIndex.FromDocument(doc, analyzer, true, true);
        LeafReader leafReader = mi.CreateSearcher().IndexReader.Leaves[0].Reader;
        SortedDocValues sortedDocValues = leafReader.GetSortedDocValues("binary");
        AssertEquals(0, sortedDocValues.NextDoc());
        AssertArrayEquals(bytes, sortedDocValues.LookupOrd(0).Bytes);
    }

    public virtual void TestPointValues()
    {
        IList<Func<long, IIndexableField>> fieldFunctions = Arrays.AsList<Func<long, IIndexableField>>(t => new IntPoint("number", (int)t), t => new LongPoint("number", t), t => new FloatPoint("number", (float)t), t => new DoublePoint("number", (double)t));
        IList<Func<long, Query>> exactQueryFunctions = Arrays.AsList<Func<long, Query>>(t => IntPoint.NewExactQuery("number", (int)t), t => LongPoint.NewExactQuery("number", t), t => FloatPoint.NewExactQuery("number", (float)t), t => DoublePoint.NewExactQuery("number", (double)t));
        IList<Func<long[], Query>> setQueryFunctions = Arrays.AsList<Func<long[], Query>>(t => IntPoint.NewSetQuery("number", t.Select(value => (int)value).ToArray()), t => LongPoint.NewSetQuery("number", t), t => FloatPoint.NewSetQuery("number", t.Select(value => (float)value).ToArray()), t => DoublePoint.NewSetQuery("number", t.Select(value => (double)value).ToArray()));
        IList<Func<long, long, Query>> rangeQueryFunctions = Arrays.AsList<Func<long, long, Query>>((t, u) => IntPoint.NewRangeQuery("number", (int)t, (int)u), (t, u) => LongPoint.NewRangeQuery("number", t, u), (t, u) => FloatPoint.NewRangeQuery("number", (float)t, (float)u), (t, u) => DoublePoint.NewRangeQuery("number", (double)t, (double)u));

        for (int i = 0; i < fieldFunctions.Count; i++)
        {
            Func<long, IIndexableField> fieldFunction = fieldFunctions[i];
            Func<long, Query> exactQueryFunction = exactQueryFunctions[i];
            Func<long[], Query> setQueryFunction = setQueryFunctions[i];
            Func<long, long, Query> rangeQueryFunction = rangeQueryFunctions[i];

            Document doc = new Document();
            for (int number = 1; number < 32; number += 2)
            {
                doc.Add(fieldFunction((long)number));
            }

            MemoryIndex mi = MemoryIndex.FromDocument(doc, analyzer);
            IndexSearcher indexSearcher = mi.CreateSearcher();
            Query query = exactQueryFunction(5L);
            AssertEquals(1, indexSearcher.Count(query));
            query = exactQueryFunction(4L);
            AssertEquals(0, indexSearcher.Count(query));

            query = setQueryFunction(new long[] { 3L, 9L, 19L });
            AssertEquals(1, indexSearcher.Count(query));
            query = setQueryFunction(new long[] { 2L, 8L, 13L });
            AssertEquals(1, indexSearcher.Count(query));
            query = setQueryFunction(new long[] { 2L, 8L, 16L });
            AssertEquals(0, indexSearcher.Count(query));

            query = rangeQueryFunction(2L, 16L);
            AssertEquals(1, indexSearcher.Count(query));
            query = rangeQueryFunction(24L, 48L);
            AssertEquals(1, indexSearcher.Count(query));
            query = rangeQueryFunction(48L, 68L);
            AssertEquals(0, indexSearcher.Count(query));
        }
    }

    public virtual void TestMissingPoints()
    {
        Document doc = new Document();
        doc.Add(new StoredField("field", 42));
        MemoryIndex mi = MemoryIndex.FromDocument(doc, analyzer);
        IndexSearcher indexSearcher = mi.CreateSearcher();
        // field that exists but does not have points
        AssertNull(indexSearcher.IndexReader.Leaves[0].Reader.GetPointValues("field"));
        // field that does not exist
        AssertNull(indexSearcher.IndexReader.Leaves[0].Reader.GetPointValues("some_missing_field"));
    }

    public virtual void TestPointValuesDoNotAffectPositionsOrOffset()
    {
        MemoryIndex mi = new MemoryIndex(true, true);
        mi.AddField(new TextField("text", "quick brown fox", Field.Store.No), analyzer);
        mi.AddField(new BinaryPoint("text", "quick".GetBytes(Encoding.UTF8)), analyzer);
        mi.AddField(new BinaryPoint("text", "brown".GetBytes(Encoding.UTF8)), analyzer);
        LeafReader leafReader = mi.CreateSearcher().IndexReader.Leaves[0].Reader;
        TermsEnum tenum = leafReader.GetTerms("text").GetIterator();

        AssertEquals("brown", tenum.Next().Utf8ToString());
        PostingsEnum penum = tenum.GetPostings(null, PostingsEnum.Offsets);
        AssertEquals(0, penum.NextDoc());
        AssertEquals(1, penum.Freq);
        AssertEquals(1, penum.NextPosition());
        AssertEquals(6, penum.StartOffset);
        AssertEquals(11, penum.EndOffset);

        AssertEquals("fox", tenum.Next().Utf8ToString());
        penum = tenum.GetPostings(penum, PostingsEnum.Offsets);
        AssertEquals(0, penum.NextDoc());
        AssertEquals(1, penum.Freq);
        AssertEquals(2, penum.NextPosition());
        AssertEquals(12, penum.StartOffset);
        AssertEquals(15, penum.EndOffset);

        AssertEquals("quick", tenum.Next().Utf8ToString());
        penum = tenum.GetPostings(penum, PostingsEnum.Offsets);
        AssertEquals(0, penum.NextDoc());
        AssertEquals(1, penum.Freq);
        AssertEquals(0, penum.NextPosition());
        AssertEquals(0, penum.StartOffset);
        AssertEquals(5, penum.EndOffset);

        IndexSearcher indexSearcher = mi.CreateSearcher();
        AssertEquals(1, indexSearcher.Count(BinaryPoint.NewExactQuery("text", "quick".GetBytes(Encoding.UTF8))));
        AssertEquals(1, indexSearcher.Count(BinaryPoint.NewExactQuery("text", "brown".GetBytes(Encoding.UTF8))));
        AssertEquals(0, indexSearcher.Count(BinaryPoint.NewExactQuery("text", "jumps".GetBytes(Encoding.UTF8))));
    }

    public virtual void Test2DPoints()
    {
        Document doc = new Document();
        doc.Add(new IntPoint("ints", 0, -100));
        doc.Add(new IntPoint("ints", 20, 20));
        doc.Add(new IntPoint("ints", 100, -100));
        doc.Add(new LongPoint("longs", 0L, -100L));
        doc.Add(new LongPoint("longs", 20L, 20L));
        doc.Add(new LongPoint("longs", 100L, -100L));
        doc.Add(new FloatPoint("floats", 0F, -100F));
        doc.Add(new FloatPoint("floats", 20F, 20F));
        doc.Add(new FloatPoint("floats", 100F, -100F));
        doc.Add(new DoublePoint("doubles", 0D, -100D));
        doc.Add(new DoublePoint("doubles", 20D, 20D));
        doc.Add(new DoublePoint("doubles", 100D, -100D));

        MemoryIndex mi = MemoryIndex.FromDocument(doc, analyzer);
        IndexSearcher s = mi.CreateSearcher();

        AssertEquals(1, s.Count(IntPoint.NewRangeQuery("ints", new int[] { 10, 10 }, new int[] { 30, 30 })));
        AssertEquals(1, s.Count(LongPoint.NewRangeQuery("longs", new long[] { 10L, 10L }, new long[] { 30L, 30L })));
        AssertEquals(1, s.Count(FloatPoint.NewRangeQuery("floats", new float[] { 10F, 10F }, new float[] { 30F, 30F })));
        AssertEquals(1, s.Count(DoublePoint.NewRangeQuery("doubles", new double[] { 10D, 10D }, new double[] { 30D, 30D })));
    }

    public virtual void TestMultiValuedPointsSortedCorrectly()
    {
        Document doc = new Document();
        doc.Add(new IntPoint("ints", 3));
        doc.Add(new IntPoint("ints", 2));
        doc.Add(new IntPoint("ints", 1));
        doc.Add(new LongPoint("longs", 3L));
        doc.Add(new LongPoint("longs", 2L));
        doc.Add(new LongPoint("longs", 1L));
        doc.Add(new FloatPoint("floats", 3F));
        doc.Add(new FloatPoint("floats", 2F));
        doc.Add(new FloatPoint("floats", 1F));
        doc.Add(new DoublePoint("doubles", 3D));
        doc.Add(new DoublePoint("doubles", 2D));
        doc.Add(new DoublePoint("doubles", 1D));

        MemoryIndex mi = MemoryIndex.FromDocument(doc, analyzer);
        IndexSearcher s = mi.CreateSearcher();

        AssertEquals(1, s.Count(IntPoint.NewSetQuery("ints", 2)));
        AssertEquals(1, s.Count(LongPoint.NewSetQuery("longs", 2)));
        AssertEquals(1, s.Count(FloatPoint.NewSetQuery("floats", 2)));
        AssertEquals(1, s.Count(DoublePoint.NewSetQuery("doubles", 2)));
    }

    public virtual void TestIndexingPointsAndDocValues()
    {
        FieldType type = new FieldType();
        type.SetDimensions(1, 4);
        type.DocValuesType = DocValuesType.Binary;
        type.Freeze();
        Document doc = new Document();
        byte[] packedPoint = "term".GetBytes(Encoding.UTF8);
        doc.Add(new BinaryPoint("field", packedPoint, type));
        MemoryIndex mi = MemoryIndex.FromDocument(doc, analyzer);
        LeafReader leafReader = mi.CreateSearcher().IndexReader.Leaves[0].Reader;

        AssertEquals(1, leafReader.GetPointValues("field").Count);
        AssertArrayEquals(packedPoint, leafReader.GetPointValues("field").MinPackedValue);
        AssertArrayEquals(packedPoint, leafReader.GetPointValues("field").MaxPackedValue);

        BinaryDocValues dvs = leafReader.GetBinaryDocValues("field");
        AssertEquals(0, dvs.NextDoc());
        AssertEquals("term", dvs.BinaryValue.Utf8ToString());
    }

    public virtual void TestToStringDebug()
    {
        MemoryIndex mi = new MemoryIndex(true, true);
        Analyzer analyzer = new MockPayloadAnalyzer();

        mi.AddField("analyzedField", "aa bb aa", analyzer);

        FieldType type = new FieldType();
        type.SetDimensions(1, 4);
        type.DocValuesType = DocValuesType.Binary;
        type.Freeze();
        mi.AddField(new BinaryPoint("pointAndDvField", "term".GetBytes(Encoding.UTF8), type), analyzer);

        AssertEquals("analyzedField:\n" + "\t'[61 61]':2: [(0, 0, 2, [70 6f 73 3a 20 30]), (1, 6, 8, [70 6f 73 3a 20 32])]\n" + "\t'[62 62]':1: [(1, 3, 5, [70 6f 73 3a 20 31])]\n" + "\tterms=2, positions=3\n" + "pointAndDvField:\n" + "\tterms=0, positions=0\n" + "\n" + "fields=2, terms=2, positions=3", mi.ToStringDebug());
    }

    public virtual void TestStoredFields()
    {
        Random random = Random();
        IList<IIndexableField> fields = new List<IIndexableField>();
        fields.Add(new StoredField("float", 1.5F));
        fields.Add(new StoredField("multifloat", 2.5F));
        fields.Add(new StoredField("multifloat", 3.5F));
        fields.Add(new StoredField("long", 10L));
        fields.Add(new StoredField("multilong", 15L));
        fields.Add(new StoredField("multilong", 20L));
        fields.Add(new StoredField("int", 1.7));
        fields.Add(new StoredField("multiint", 2.7));
        fields.Add(new StoredField("multiint", 2.8));
        fields.Add(new StoredField("multiint", 2.9));
        fields.Add(new StoredField("double", 3.7D));
        fields.Add(new StoredField("multidouble", 4.5D));
        fields.Add(new StoredField("multidouble", 4.6D));
        fields.Add(new StoredField("multidouble", 4.7D));
        fields.Add(new StoredField("string", "foo"));
        fields.Add(new StoredField("multistring", "bar"));
        fields.Add(new StoredField("multistring", "baz"));
        fields.Add(new StoredField("binary", "bfoo".GetBytes(Encoding.UTF8)));
        fields.Add(new StoredField("multibinary", "bbar".GetBytes(Encoding.UTF8)));
        fields.Add(new StoredField("multibinary", "bbaz".GetBytes(Encoding.UTF8)));

        Collections.Shuffle(fields, random);
        Document doc = new Document();
        foreach (IIndexableField f in fields)
        {
            doc.Add(f);
        }

        MemoryIndex mi = MemoryIndex.FromDocument(doc, new StandardAnalyzer());
        Document d = mi.CreateSearcher().GetStoredFields().GetDocument(0);

        AssertContains(d, "long", (Number)10L, x => x.NumericValue);
        AssertContains(d, "int", (Number)1.7, x => x.NumericValue);
        AssertContains(d, "double", (Number)3.7D, x => x.NumericValue);
        AssertContains(d, "float", (Number)1.5F, x => x.NumericValue);
        AssertContains(d, "string", "foo", x => x.StringValue);
        AssertBinaryContains(d, "binary", new BytesRef("bfoo"));

        AssertMultiContains(d, "multilong", new object[] { (Number)15L, (Number)20L }, x => x.NumericValue);
        AssertMultiContains(d, "multiint", new object[] { (Number)2.7, (Number)2.8, (Number)2.9 }, x => x.NumericValue);
        AssertMultiContains(d, "multidouble", new object[] { (Number)4.5D, (Number)4.6D, (Number)4.7D }, x => x.NumericValue);
        AssertMultiContains(d, "multifloat", new object[] { (Number)2.5F, (Number)3.5F }, x => x.NumericValue);
        AssertMultiContains(d, "multistring", new object[] { "bar", "baz" }, x => x.StringValue);
        AssertBinaryMultiContains(d, "multibinary", new BytesRef[] { new BytesRef("bbar"), new BytesRef("bbaz") });
    }

    public virtual void TestKnnFloatVectorOnlyOneVectorAllowed()
    {
        Document doc = new Document();
        doc.Add(new KnnFloatVectorField("knnFloatA", new float[] { 1.0F, 2.0F }));
        doc.Add(new KnnFloatVectorField("knnFloatA", new float[] { 3.0F, 4.0F }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => MemoryIndex.FromDocument(doc, new StandardAnalyzer()));
    }

    public virtual void TestKnnFloatVectors()
    {
        Random random = Random();
        IList<IIndexableField> fields = new List<IIndexableField>();
        fields.Add(new KnnFloatVectorField("knnFloatA", new float[] { 1.0F, 2.0F }));
        fields.Add(new KnnFloatVectorField("knnFloatB", new float[] { 3.0F, 4.0F, 5.0F, 6.0F }));
        fields.Add(new KnnFloatVectorField("knnFloatC", new float[] { 7.0F, 8.0F, 9.0F }, VectorSimilarityFunction.DotProduct));
        Collections.Shuffle(fields, random);
        Document doc = new Document();
        foreach (IIndexableField f in fields)
        {
            doc.Add(f);
        }

        MemoryIndex mi = MemoryIndex.FromDocument(doc, new StandardAnalyzer());
        AssertFloatVectorValue(mi, "knnFloatA", new float[] { 1.0F, 2.0F });
        AssertFloatVectorValue(mi, "knnFloatB", new float[] { 3.0F, 4.0F, 5.0F, 6.0F });
        AssertFloatVectorValue(mi, "knnFloatC", new float[] { 7.0F, 8.0F, 9.0F });

        AssertFloatVectorScore(random, mi, "knnFloatA", new float[] { 1.0F, 1.0F }, 0.5F);
        AssertFloatVectorScore(random, mi, "knnFloatB", new float[] { 3.0F, 3.0F, 3.0F, 3.0F }, 0.06666667F);
        AssertFloatVectorScore(random, mi, "knnFloatC", new float[] { 7.0F, 7.0F, 7.0F }, 84.5F);

        AssertNull(mi.CreateSearcher().IndexReader.Leaves[0].Reader.GetFloatVectorValues("knnFloatMissing"));
        AssertNull(mi.CreateSearcher().IndexReader.Leaves[0].Reader.GetByteVectorValues("knnByteVectorValue"));
        TopDocs docs = mi.CreateSearcher().Search(new KnnFloatVectorQuery("knnFloatA", new float[] { 1.0F, 1.0F }, 1), 10);
        // we don't really do knn search right now for MemoryIndex
        AssertEquals(0, docs.TotalHits.Value);
    }

    public virtual void TestKnnByteVectorOnlyOneVectorAllowed()
    {
        Document doc = new Document();
        doc.Add(new KnnByteVectorField("knnByteA", new byte[] { 1, 2 }));
        doc.Add(new KnnByteVectorField("knnByteA", new byte[] { 3, 4 }));
        ExpectThrows<ArgumentException>(typeof(ArgumentException), () => MemoryIndex.FromDocument(doc, new StandardAnalyzer()));
    }

    public virtual void TestKnnByteVectors()
    {
        Random random = Random();
        IList<IIndexableField> fields = new List<IIndexableField>();
        fields.Add(new KnnByteVectorField("knnByteA", new byte[] { 1, 2 }));
        fields.Add(new KnnByteVectorField("knnByteB", new byte[] { 3, 4, 5, 6 }));
        fields.Add(new KnnByteVectorField("knnByteC", new byte[] { 7, 8, 9 }, VectorSimilarityFunction.DotProduct));
        Collections.Shuffle(fields, random);
        Document doc = new Document();
        foreach (IIndexableField f in fields)
        {
            doc.Add(f);
        }

        MemoryIndex mi = MemoryIndex.FromDocument(doc, new StandardAnalyzer());
        AssertByteVectorValue(mi, "knnByteA", new byte[] { 1, 2 });
        AssertByteVectorValue(mi, "knnByteB", new byte[] { 3, 4, 5, 6 });
        AssertByteVectorValue(mi, "knnByteC", new byte[] { 7, 8, 9 });

        AssertByteVectorScore(random, mi, "knnByteA", new byte[] { 1, 1 }, 0.5F);
        AssertByteVectorScore(random, mi, "knnByteB", new byte[] { 3, 3, 3, 3 }, 0.06666667F);
        AssertByteVectorScore(random, mi, "knnByteC", new byte[] { 7, 7, 7 }, 0.501709F);

        AssertNull(mi.CreateSearcher().IndexReader.Leaves[0].Reader.GetByteVectorValues("knnByteMissing"));
        AssertNull(mi.CreateSearcher().IndexReader.Leaves[0].Reader.GetFloatVectorValues("knnFloatVectorValue"));
        TopDocs docs = mi.CreateSearcher().Search(new KnnByteVectorQuery("knnByteA", new byte[] { 1, 1 }, 1), 10);
        // we don't really do knn search right now for MemoryIndex
        AssertEquals(0, docs.TotalHits.Value);
    }

    private static void AssertFloatVectorValue(MemoryIndex mi, string fieldName, float[] expected)
    {
        FloatVectorValues fvv = mi.CreateSearcher().IndexReader.Leaves[0].Reader.GetFloatVectorValues(fieldName);
        AssertNotNull(fvv);
        KnnVectorValues.DocIndexIterator iterator = fvv.GetIterator();
        AssertEquals(0, iterator.NextDoc());
        AssertArrayEquals(expected, fvv.GetVectorValue(0), 1e-6F);
        AssertEquals(DocIdSetIterator.NoMoreDocs, iterator.NextDoc());
    }

    private static void AssertFloatVectorScore(Random random, MemoryIndex mi, string fieldName, float[] queryVector, float expectedScore)
    {
        FloatVectorValues fvv = mi.CreateSearcher().IndexReader.Leaves[0].Reader.GetFloatVectorValues(fieldName);
        AssertNotNull(fvv);
        if (random.NextBoolean())
        {
            fvv.GetIterator().NextDoc();
        }

        IVectorScorer scorer = fvv.GetScorer(queryVector);
        AssertEquals(0, scorer.GetIterator().NextDoc());
        AssertEquals(expectedScore, scorer.Score(), 0.0F);
        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
    }

    private static void AssertByteVectorValue(MemoryIndex mi, string fieldName, byte[] expected)
    {
        ByteVectorValues bvv = mi.CreateSearcher().IndexReader.Leaves[0].Reader.GetByteVectorValues(fieldName);
        AssertNotNull(bvv);
        KnnVectorValues.DocIndexIterator iterator = bvv.GetIterator();
        AssertEquals(0, iterator.NextDoc());
        AssertArrayEquals(expected, bvv.GetVectorValue(0));
        AssertEquals(DocIdSetIterator.NoMoreDocs, iterator.NextDoc());
    }

    private static void AssertByteVectorScore(Random random, MemoryIndex mi, string fieldName, byte[] queryVector, float expectedScore)
    {
        ByteVectorValues bvv = mi.CreateSearcher().IndexReader.Leaves[0].Reader.GetByteVectorValues(fieldName);
        AssertNotNull(bvv);
        if (random.NextBoolean())
        {
            bvv.GetIterator().NextDoc();
        }

        IVectorScorer scorer = bvv.GetScorer(queryVector);
        AssertEquals(0, scorer.GetIterator().NextDoc());
        AssertEquals(expectedScore, scorer.Score(), 0.0F);
        AssertEquals(DocIdSetIterator.NoMoreDocs, scorer.GetIterator().NextDoc());
    }

    private static void AssertContains(Document d, string field, object expected, Func<IIndexableField, object> value)
    {
        AssertNotNull(d.GetField(field));
        IIndexableField[] fields = d.GetFields(field);
        AssertEquals(1, fields.Length);
        AssertEquals(expected, value(fields[0]));
    }

    private static void AssertBinaryContains(Document d, string field, BytesRef expected)
    {
        AssertNotNull(d.GetField(field));
        IIndexableField[] fields = d.GetFields(field);
        AssertEquals(1, fields.Length);
        AssertEquals(0, expected.CompareTo(fields[0].BinaryValue));
    }

    private static void AssertMultiContains(Document d, string field, object[] expected, Func<IIndexableField, object> value)
    {
        AssertNotNull(d.Get(field));
        IIndexableField[] fields = d.GetFields(field);
        AssertEquals(expected.Length, fields.Length);
        foreach (IIndexableField f in fields)
        {
            object actual = value(f);
            AssertTrue(ArrayContains(expected, actual));
        }
    }

    private static void AssertBinaryMultiContains(Document d, string field, BytesRef[] expected)
    {
        IIndexableField[] fields = d.GetFields(field);
        AssertEquals(expected.Length, fields.Length);
        foreach (IIndexableField f in fields)
        {
            BytesRef actual = f.BinaryValue;
            AssertTrue(ArrayBinaryContains(expected, actual));
        }
    }

    private static bool ArrayContains(object[] array, object value)
    {
        foreach (object o in array)
        {
            if (Objects.Equals(o, value))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ArrayBinaryContains(BytesRef[] array, BytesRef value)
    {
        foreach (BytesRef b in array)
        {
            if (b.CompareTo(value) == 0)
            {
                return true;
            }
        }

        return false;
    }

    public virtual void TestIntegerNumericDocValue()
    {
        // MemoryIndex used to fail when doc values are enabled and numericValue() returns an Integer
        // such as with IntField.
        FieldType ft = new FieldType();
        ft.DocValuesType = DocValuesType.Numeric;
        ft.Freeze();
        Field field = new AnonymousField(ft);

        FieldType multiFt = new FieldType();
        multiFt.DocValuesType = DocValuesType.SortedNumeric;
        multiFt.Freeze();
        Field multiField = new AnonymousField1(multiFt);

        Field intField = new IntField("int_field", 50, Field.Store.No);

        MemoryIndex index = MemoryIndex.FromDocument(Arrays.AsList<IIndexableField>(field, multiField, intField), null);
        IndexSearcher searcher = index.CreateSearcher();

        NumericDocValues ndv = searcher.IndexReader.Leaves[0].Reader.GetNumericDocValues("field");
        AssertTrue(ndv.AdvanceExact(0));
        AssertEquals(35, ndv.LongValue);

        SortedNumericDocValues sndv = searcher.IndexReader.Leaves[0].Reader.GetSortedNumericDocValues("multi_field");
        AssertTrue(sndv.AdvanceExact(0));
        AssertEquals(1, sndv.DocValueCount);
        AssertEquals(42, sndv.NextValue());

        sndv = searcher.IndexReader.Leaves[0].Reader.GetSortedNumericDocValues("int_field");
        AssertTrue(sndv.AdvanceExact(0));
        AssertEquals(1, sndv.DocValueCount);
        AssertEquals(50, sndv.NextValue());
    }

    private sealed class AnonymousField : Field
    {
        public AnonymousField(FieldType ft) : base("field", ft)
        {
            fieldsData = (Number)35;
        }
    }

    private sealed class AnonymousField1 : Field
    {
        public AnonymousField1(FieldType multiFt) : base("multi_field", multiFt)
        {
            fieldsData = (Number)42;
        }
    }

    private record MockIndexableField(string Field, BytesRef Value, IIndexableFieldType FieldType) : IIndexableField
    {
        public virtual string Name => Field;

        public virtual TokenStream GetTokenStream(Analyzer analyzer, TokenStream reuse)
        {
            return null;
        }

        public virtual BytesRef BinaryValue => Value;

        public virtual string StringValue => null;

        public virtual TextReader ReaderValue => null;

        public virtual Number NumericValue => null;

        public virtual StoredValue StoredValue => null;

        public virtual InvertableType? InvertableType => Lucene.Documents.InvertableType.Binary;
    }

    public virtual void TestKeywordWithoutTokenStream()
    {
        IList<FieldType> legalFieldTypes = new List<FieldType>();
        {
            FieldType ft = new FieldType();
            ft.IsTokenized = false;
            ft.IndexOptions = IndexOptions.Docs;
            ft.OmitNorms = false;
            ft.Freeze();
            legalFieldTypes.Add(ft);
        }

        {
            FieldType ft = new FieldType();
            ft.IsTokenized = false;
            ft.IndexOptions = IndexOptions.DocsAndFreqs;
            ft.OmitNorms = false;
            ft.Freeze();
            legalFieldTypes.Add(ft);
        }

        {
            FieldType ft = new FieldType();
            ft.IsTokenized = false;
            ft.IndexOptions = IndexOptions.Docs;
            ft.OmitNorms = true;
            ft.Freeze();
            legalFieldTypes.Add(ft);
        }

        {
            FieldType ft = new FieldType();
            ft.IsTokenized = false;
            ft.IndexOptions = IndexOptions.DocsAndFreqs;
            ft.OmitNorms = true;
            ft.Freeze();
            legalFieldTypes.Add(ft);
        }

        {
            FieldType ft = new FieldType();
            ft.IsTokenized = false;
            ft.IndexOptions = IndexOptions.Docs;
            ft.StoreTermVectors = true;
            ft.Freeze();
            legalFieldTypes.Add(ft);
        }

        {
            FieldType ft = new FieldType();
            ft.IsTokenized = false;
            ft.IndexOptions = IndexOptions.DocsAndFreqs;
            ft.StoreTermVectors = true;
            ft.Freeze();
            legalFieldTypes.Add(ft);
        }

        foreach (FieldType ft in legalFieldTypes)
        {
            MockIndexableField field = new MockIndexableField("field", new BytesRef("a"), ft);
            MemoryIndex index = MemoryIndex.FromDocument(Arrays.AsList<IIndexableField>(field, field), null);
            LeafReader leafReader = index.CreateSearcher().IndexReader.Leaves[0].Reader;
            {
                Terms terms = leafReader.GetTerms("field");
                AssertEquals(1, terms.SumDocFreq);
                AssertEquals(2, terms.SumTotalTermFreq);
                TermsEnum termsEnum = terms.GetIterator();
                AssertTrue(termsEnum.SeekExact(new BytesRef("a")));
                PostingsEnum pe = termsEnum.GetPostings(null, PostingsEnum.All);
                AssertEquals(0, pe.NextDoc());
                AssertEquals(2, pe.Freq);
                AssertEquals(0, pe.NextPosition());
                AssertEquals(1, pe.NextPosition());
                AssertEquals(DocIdSetIterator.NoMoreDocs, pe.NextDoc());
            }

            if (ft.StoreTermVectors)
            {
                Terms tvTerms = leafReader.GetTermVectors().Get(0).GetTerms("field");
                AssertEquals(1, tvTerms.SumDocFreq);
                AssertEquals(2, tvTerms.SumTotalTermFreq);
                TermsEnum tvTermsEnum = tvTerms.GetIterator();
                AssertTrue(tvTermsEnum.SeekExact(new BytesRef("a")));
                PostingsEnum pe = tvTermsEnum.GetPostings(null, PostingsEnum.All);
                AssertEquals(0, pe.NextDoc());
                AssertEquals(2, pe.Freq);
                AssertEquals(0, pe.NextPosition());
                AssertEquals(1, pe.NextPosition());
                AssertEquals(DocIdSetIterator.NoMoreDocs, pe.NextDoc());
            }
        }
    }
}
