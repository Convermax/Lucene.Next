using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Support.MatcherAssert;

namespace Lucene.Index;

public class TestDocumentWriter : LuceneTestCase
{
    private Directory dir;
    public TestDocumentWriter()
    {
        base.SetUp();
        dir = NewDirectory();
    }

    public override void Dispose()
    {
        dir.Dispose();
        base.Dispose();
    }

    public virtual void TestAddDocument()
    {
        Document testDoc = new Document();
        DocHelper.SetupDoc(testDoc);
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer.AddDocument(testDoc);
        writer.Commit();
        SegmentCommitInfo info = writer.NewestSegment();
        writer.Dispose();
        // After adding the document, we should be able to read it back in
        SegmentReader reader = new SegmentReader(info, Version.Latest.Major, NewIOContext(Random()));
        AssertTrue(reader != null);
        Document doc = reader.GetStoredFields().GetDocument(0);
        AssertTrue(doc != null);
        // System.out.println("Document: " + doc);
        IIndexableField[] fields = doc.GetFields("textField2");
        AssertTrue(fields != null && fields.Length == 1);
        AssertTrue(fields[0].StringValue.Equals(DocHelper.Field2Text));
        AssertTrue(fields[0].FieldType.StoreTermVectors);
        fields = doc.GetFields("textField1");
        AssertTrue(fields != null && fields.Length == 1);
        AssertTrue(fields[0].StringValue.Equals(DocHelper.Field1Text));
        AssertFalse(fields[0].FieldType.StoreTermVectors);
        fields = doc.GetFields("keyField");
        AssertTrue(fields != null && fields.Length == 1);
        AssertTrue(fields[0].StringValue.Equals(DocHelper.KeywordText));
        fields = doc.GetFields(DocHelper.NoNormsKey);
        AssertTrue(fields != null && fields.Length == 1);
        AssertTrue(fields[0].StringValue.Equals(DocHelper.NoNormsText));
        fields = doc.GetFields(DocHelper.TextField3Key);
        AssertTrue(fields != null && fields.Length == 1);
        AssertTrue(fields[0].StringValue.Equals(DocHelper.Field3Text));
        // test that the norms are not present in the segment if
        // omitNorms is true
        foreach (FieldInfo fi in reader.FieldInfos)
        {
            if (fi.IndexOptions != IndexOptions.None)
            {
                AssertTrue(fi.OmitsNorms == (reader.GetNormValues(fi.Name) == null));
            }
        }

        reader.Dispose();
    }

    public virtual void TestPositionIncrementGap()
    {
        Analyzer analyzer = new AnonymousAnalyzer();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(analyzer));
        Document doc = new Document();
        doc.Add(NewTextField("repeated", "repeated one", Field.Store.Yes));
        doc.Add(NewTextField("repeated", "repeated two", Field.Store.Yes));
        writer.AddDocument(doc);
        writer.Commit();
        SegmentCommitInfo info = writer.NewestSegment();
        writer.Dispose();
        SegmentReader reader = new SegmentReader(info, Version.Latest.Major, NewIOContext(Random()));
        PostingsEnum termPositions = MultiTerms.GetTermPostingsEnum(reader, "repeated", new BytesRef("repeated"));
        AssertTrue(termPositions.NextDoc() != DocIdSetIterator.NoMoreDocs);
        int freq = termPositions.Freq;
        AssertEquals(2, freq);
        AssertEquals(0, termPositions.NextPosition());
        AssertEquals(502, termPositions.NextPosition());
        reader.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer(MockTokenizer.Whitespace, false));
        }

        public override int GetPositionIncrementGap(string fieldName)
        {
            return 500;
        }
    }

    public virtual void TestTokenReuse()
    {
        Analyzer analyzer = new AnonymousAnalyzer1();
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(analyzer));
        Document doc = new Document();
        doc.Add(NewTextField("f1", "a 5 a a", Field.Store.Yes));
        writer.AddDocument(doc);
        writer.Commit();
        SegmentCommitInfo info = writer.NewestSegment();
        writer.Dispose();
        SegmentReader reader = new SegmentReader(info, Version.Latest.Major, NewIOContext(Random()));
        PostingsEnum termPositions = MultiTerms.GetTermPostingsEnum(reader, "f1", new BytesRef("a"));
        AssertTrue(termPositions.NextDoc() != DocIdSetIterator.NoMoreDocs);
        int freq = termPositions.Freq;
        AssertEquals(3, freq);
        AssertEquals(0, termPositions.NextPosition());
        AssertNotNull(termPositions.GetPayload());
        AssertEquals(6, termPositions.NextPosition());
        AssertNull(termPositions.GetPayload());
        AssertEquals(7, termPositions.NextPosition());
        AssertNull(termPositions.GetPayload());
        reader.Dispose();
    }

    private sealed class AnonymousTokenFilter : TokenFilter
    {
        internal bool first = true;
        internal AttributeSource.State state;
        public override bool IncrementToken()
        {
            if (state != null)
            {
                RestoreState(state);
                payloadAtt.Payload = null;
                posIncrAtt.PositionIncrement = 0;
                termAtt.SetEmpty().Append("b");
                state = null;
                return true;
            }

            bool hasNext = input.IncrementToken();
            if (!hasNext)
                return false;
            if (Character.IsDigit(termAtt.Buffer[0]))
            {
                posIncrAtt.PositionIncrement = termAtt.Buffer[0] - '0';
            }

            if (first)
            {
                // set payload on first position only
                payloadAtt.Payload = new BytesRef(new byte[] { 100 });
                first = false;
            }

            // index a "synonym" for every token
            state = CaptureState();
            return true;
        }

        public override void Reset()
        {
            base.Reset();
            first = true;
            state = null;
        }

        internal readonly ICharTermAttribute termAtt;
        internal readonly IPayloadAttribute payloadAtt;
        internal readonly IPositionIncrementAttribute posIncrAtt;

        public AnonymousTokenFilter(TokenStream input) : base(input)
        {
            termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
            payloadAtt = AddAttribute<IPayloadAttribute>(typeof(IPayloadAttribute));
            posIncrAtt = AddAttribute<IPositionIncrementAttribute>(typeof(IPositionIncrementAttribute));
        }
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.Whitespace, false);
            return new TokenStreamComponents(tokenizer, new AnonymousTokenFilter(tokenizer));
        }
    }

    public virtual void TestPreAnalyzedField()
    {
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        doc.Add(new TextField("preanalyzed", new AnonymousTokenStream()));
        writer.AddDocument(doc);
        writer.Commit();
        SegmentCommitInfo info = writer.NewestSegment();
        writer.Dispose();
        SegmentReader reader = new SegmentReader(info, Version.Latest.Major, NewIOContext(Random()));
        PostingsEnum termPositions = reader.GetPostings(new Term("preanalyzed", "term1"), PostingsEnum.All);
        AssertTrue(termPositions.NextDoc() != DocIdSetIterator.NoMoreDocs);
        AssertEquals(1, termPositions.Freq);
        AssertEquals(0, termPositions.NextPosition());
        termPositions = reader.GetPostings(new Term("preanalyzed", "term2"), PostingsEnum.All);
        AssertTrue(termPositions.NextDoc() != DocIdSetIterator.NoMoreDocs);
        AssertEquals(2, termPositions.Freq);
        AssertEquals(1, termPositions.NextPosition());
        AssertEquals(3, termPositions.NextPosition());
        termPositions = reader.GetPostings(new Term("preanalyzed", "term3"), PostingsEnum.All);
        AssertTrue(termPositions.NextDoc() != DocIdSetIterator.NoMoreDocs);
        AssertEquals(1, termPositions.Freq);
        AssertEquals(2, termPositions.NextPosition());
        reader.Dispose();
    }

    private sealed class AnonymousTokenStream : TokenStream
    {
        private string[] tokens = new string[]
        {
            "term1",
            "term2",
            "term3",
            "term2"
        };
        private int index = 0;
        private ICharTermAttribute termAtt;

        public AnonymousTokenStream()
        {
            termAtt = AddAttribute<ICharTermAttribute>(typeof(ICharTermAttribute));
        }

        public override bool IncrementToken()
        {
            if (index == tokens.Length)
            {
                return false;
            }
            else
            {
                ClearAttributes();
                termAtt.SetEmpty().Append(tokens[index++]);
                return true;
            }
        }
    }

    /// <summary>
    /// Test adding two fields with the same name, one indexed the other stored only. The omitNorms and
    /// omitTermFreqAndPositions setting of the stored field should not affect the indexed one
    /// (LUCENE-1590)
    /// </summary>
    public virtual void TestLUCENE_1590()
    {
        Document doc = new Document();
        // f1 has no norms
        FieldType customType = new FieldType(TextField.TypeNotStored);
        customType.OmitNorms = true;
        FieldType customType2 = new FieldType();
        customType2.IsStored = true;
        doc.Add(NewField("f1", "v1", customType));
        doc.Add(NewField("f1", "v2", customType2));
        // f2 has no TF
        FieldType customType3 = new FieldType(TextField.TypeNotStored);
        customType3.IndexOptions = IndexOptions.Docs;
        Field f = NewField("f2", "v1", customType3);
        doc.Add(f);
        doc.Add(NewField("f2", "v2", customType2));
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer.AddDocument(doc);
        // be sure to have a single segment
        writer.ForceMerge(1);
        writer.Dispose();
        TestUtil.CheckIndex(dir);
        LeafReader reader = GetOnlyLeafReader(DirectoryReader.Open(dir));
        FieldInfos fi = reader.FieldInfos;
        // f1
        AssertFalse("f1 should have no norms", fi.GetFieldInfo("f1").HasNorms);
        AssertEquals("omitTermFreqAndPositions field bit should not be set for f1", IndexOptions.DocsAndFreqsAndPositions, fi.GetFieldInfo("f1").IndexOptions);
        // f2
        AssertTrue("f2 should have norms", fi.GetFieldInfo("f2").HasNorms);
        AssertEquals("omitTermFreqAndPositions field bit should be set for f2", IndexOptions.Docs, fi.GetFieldInfo("f2").IndexOptions);
        reader.Dispose();
    }

    /// <summary>
    /// Make sure that every new field doesn't increment memory usage by more than 16kB
    /// </summary>
    private void DoTestRAMUsage(Func<string, IIndexableField> fieldSupplier)
    {
        IndexWriterConfig iwc = NewIndexWriterConfig();
        iwc.MaxBufferedDocs = 10;
        iwc.RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush;
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, iwc))
        {
            Document doc = new Document();
            int numFields = 100;
            for (int i = 0; i < numFields; ++i)
            {
                doc.Add(fieldSupplier.Apply("f" + i));
            }

            w.AddDocument(doc);
            AssertTrue(w.HasChangesInRam);
            MatcherAssert.AssertThat(w.RamBytesUsed, Matchers.LessThan(numFields * 16384L));
        }
    }

    public virtual void TestRAMUsageStored()
    {
        DoTestRAMUsage((field) => new StoredField(field, new BytesRef("Lucene")));
    }

    public virtual void TestRAMUsageIndexed()
    {
        DoTestRAMUsage((field) => new StringField(field, new BytesRef("Lucene"), Field.Store.No));
    }

    public virtual void TestRAMUsagePoint()
    {
        DoTestRAMUsage((field) => new IntPoint(field, 42));
    }

    public virtual void TestRAMUsageNumericDocValue()
    {
        DoTestRAMUsage((field) => new NumericDocValuesField(field, 42));
    }

    public virtual void TestRAMUsageSortedDocValue()
    {
        DoTestRAMUsage((field) => new SortedDocValuesField(field, new BytesRef("Lucene")));
    }

    public virtual void TestRAMUsageBinaryDocValue()
    {
        DoTestRAMUsage((field) => new BinaryDocValuesField(field, new BytesRef("Lucene")));
    }

    public virtual void TestRAMUsageSortedNumericDocValue()
    {
        DoTestRAMUsage((field) => new SortedNumericDocValuesField(field, 42));
    }

    public virtual void TestRAMUsageSortedSetDocValue()
    {
        DoTestRAMUsage((field) => new SortedSetDocValuesField(field, new BytesRef("Lucene")));
    }

    public virtual void TestRAMUsageVector()
    {
        DoTestRAMUsage((field) => new KnnFloatVectorField(field, new float[] { 1, 2, 3, 4 }, VectorSimilarityFunction.Euclidean));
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

        public virtual InvertableType? InvertableType => Documents.InvertableType.Binary;
    }

    public virtual void TestIndexBinaryValueWithoutTokenStream()
    {
        IList<FieldType> illegalFieldTypes = new List<FieldType>();
        {
            FieldType illegalFT = new FieldType();
            // cannot index a tokenized binary field
            illegalFT.IsTokenized = true;
            illegalFT.IndexOptions = IndexOptions.Docs;
            illegalFT.Freeze();
            illegalFieldTypes.Add(illegalFT);
        }

        {
            FieldType illegalFT = new FieldType();
            illegalFT.IsTokenized = false;
            // cannot index positions on a binary field
            illegalFT.IndexOptions = IndexOptions.DocsAndFreqsAndPositions;
            illegalFT.Freeze();
            illegalFieldTypes.Add(illegalFT);
        }

        {
            FieldType illegalFT = new FieldType();
            illegalFT.IsTokenized = false;
            illegalFT.IndexOptions = IndexOptions.Docs;
            illegalFT.StoreTermVectors = true;
            // cannot index term vector positions
            illegalFT.StoreTermVectorPositions = true;
            illegalFT.Freeze();
            illegalFieldTypes.Add(illegalFT);
        }

        {
            FieldType illegalFT = new FieldType();
            illegalFT.IsTokenized = false;
            illegalFT.IndexOptions = IndexOptions.Docs;
            illegalFT.StoreTermVectors = true;
            // cannot index term vector offsets
            illegalFT.StoreTermVectorOffsets = true;
            illegalFT.Freeze();
            illegalFieldTypes.Add(illegalFT);
        }

        foreach (FieldType ft in illegalFieldTypes)
        {
            IndexWriterConfig iwc = NewIndexWriterConfig();
            iwc.OpenMode = OpenMode.Create;
            using (IndexWriter w = new IndexWriter(dir, iwc))
            {
                MockIndexableField field = new MockIndexableField("field", new BytesRef("a"), ft);
                Document doc = new Document();
                doc.Add(field);
                ExpectThrows<ArgumentException>(typeof(ArgumentException), () => w.AddDocument(doc));
            }
        }

        IndexWriterConfig iwc1 = NewIndexWriterConfig();
        iwc1.OpenMode = OpenMode.Create;
        using (IndexWriter w = new IndexWriter(dir, iwc1))
        {
            // Field that has both a null token stream and a null binary value
            MockIndexableField field = new MockIndexableField("field", null, StringField.TypeNotStored);
            Document doc = new Document();
            doc.Add(field);
            ExpectThrows<ArgumentException>(typeof(ArgumentException), () => w.AddDocument(doc));
        }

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
            IndexWriterConfig iwc2 = NewIndexWriterConfig();
            iwc2.OpenMode = OpenMode.Create;
            using (IndexWriter w = new IndexWriter(dir, iwc2))
            {
                MockIndexableField field = new MockIndexableField("field", new BytesRef("a"), ft);
                Document doc = new Document();
                doc.Add(field);
                doc.Add(field);
                w.AddDocument(doc);
                w.Commit();
            }

            using (DirectoryReader reader = DirectoryReader.Open(dir))
            {
                LeafReader leafReader = GetOnlyLeafReader(reader);
                {
                    Terms terms = leafReader.GetTerms("field");
                    AssertEquals(1, terms.SumDocFreq);
                    if (ft.IndexOptions.Subsumes(IndexOptions.DocsAndFreqs))
                    {
                        AssertEquals(2, terms.SumTotalTermFreq);
                    }
                    else
                    {
                        AssertEquals(1, terms.SumTotalTermFreq);
                    }

                    TermsEnum termsEnum = terms.GetIterator();
                    AssertTrue(termsEnum.SeekExact(new BytesRef("a")));
                    PostingsEnum pe = termsEnum.GetPostings(null, PostingsEnum.All);
                    AssertEquals(0, pe.NextDoc());
                    if (ft.IndexOptions.Subsumes(IndexOptions.DocsAndFreqs))
                    {
                        AssertEquals(2, pe.Freq);
                    }
                    else
                    {
                        AssertEquals(1, pe.Freq);
                    }

                    AssertEquals(-1, pe.NextPosition());
                    AssertEquals(DocIdSetIterator.NoMoreDocs, pe.NextDoc());
                }

                if (ft.StoreTermVectors)
                {
                    Terms tvTerms = leafReader.GetTermVectors()[0].GetTerms("field");
                    AssertEquals(1, tvTerms.SumDocFreq);
                    AssertEquals(2, tvTerms.SumTotalTermFreq);
                    TermsEnum tvTermsEnum = tvTerms.GetIterator();
                    AssertTrue(tvTermsEnum.SeekExact(new BytesRef("a")));
                    PostingsEnum pe = tvTermsEnum.GetPostings(null, PostingsEnum.All);
                    AssertEquals(0, pe.NextDoc());
                    AssertEquals(2, pe.Freq);
                    AssertEquals(-1, pe.NextPosition());
                    AssertEquals(DocIdSetIterator.NoMoreDocs, pe.NextDoc());
                }
                else
                {
                    AssertNull(leafReader.GetTermVectors()[0]);
                }
            }
        }
    }
}
