using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Document;
using static Org.Apache.Lucene.Document.Field;
using static Org.Apache.Lucene.Index.IndexWriterConfig;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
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

namespace Org.Apache.Lucene.Index;
public class TestDocumentWriter : LuceneTestCase
{
    private Org.Apache.Lucene.Store.Directory dir;
    public override void SetUp()
    {
        base.SetUp();
        dir = NewDirectory();
    }

    public override void TearDown()
    {
        dir.Dispose();
        base.TearDown();
    }

    public virtual void TestAddDocument()
    {
        Org.Apache.Lucene.Document.Document testDoc = new Org.Apache.Lucene.Document.Document();
        DocHelper.SetupDoc(testDoc);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer.AddDocument(testDoc);
        writer.Commit();
        SegmentCommitInfo info = writer.NewestSegment();
        writer.Dispose();
        // After adding the document, we should be able to read it back in
        SegmentReader reader = new SegmentReader(info, Version.LATEST.major, NewIOContext(Random()));
        AssertTrue(reader != null);
        Org.Apache.Lucene.Document.Document doc = reader.StoredFields().Document(0);
        AssertTrue(doc != null);
        // System.out.println("Document: " + doc);
        IndexableField[] fields = doc.GetFields("textField2");
        AssertTrue(fields != null && fields.Length == 1);
        AssertTrue(fields[0].StringValue().Equals(DocHelper.FIELD_2_TEXT));
        AssertTrue(fields[0].FieldType().StoreTermVectors());
        fields = doc.GetFields("textField1");
        AssertTrue(fields != null && fields.Length == 1);
        AssertTrue(fields[0].StringValue().Equals(DocHelper.FIELD_1_TEXT));
        AssertFalse(fields[0].FieldType().StoreTermVectors());
        fields = doc.GetFields("keyField");
        AssertTrue(fields != null && fields.Length == 1);
        AssertTrue(fields[0].StringValue().Equals(DocHelper.KEYWORD_TEXT));
        fields = doc.GetFields(DocHelper.NO_NORMS_KEY);
        AssertTrue(fields != null && fields.Length == 1);
        AssertTrue(fields[0].StringValue().Equals(DocHelper.NO_NORMS_TEXT));
        fields = doc.GetFields(DocHelper.TEXT_FIELD_3_KEY);
        AssertTrue(fields != null && fields.Length == 1);
        AssertTrue(fields[0].StringValue().Equals(DocHelper.FIELD_3_TEXT));
        // omitNorms is true
        foreach (FieldInfo fi in reader.GetFieldInfos())
        {
            if (fi.GetIndexOptions() != IndexOptions.NONE)
            {
                AssertTrue(fi.OmitsNorms() == (reader.GetNormValues(fi.name) == null));
            }
        }

        reader.Dispose();
    }

    public virtual void TestPositionIncrementGap()
    {
        Analyzer analyzer = new AnonymousAnalyzer();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("repeated", "repeated one", Field.Store.YES));
        doc.Add(NewTextField("repeated", "repeated two", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Commit();
        SegmentCommitInfo info = writer.NewestSegment();
        writer.Dispose();
        SegmentReader reader = new SegmentReader(info, Version.LATEST.major, NewIOContext(Random()));
        PostingsEnum termPositions = MultiTerms.GetTermPostingsEnum(reader, "repeated", new BytesRef("repeated"));
        AssertTrue(termPositions.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        int freq = termPositions.Freq();
        AssertEquals(2, freq);
        AssertEquals(0, termPositions.NextPosition());
        AssertEquals(502, termPositions.NextPosition());
        reader.Dispose();
    }

    private sealed class AnonymousAnalyzer : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            return new TokenStreamComponents(new MockTokenizer(MockTokenizer.WHITESPACE, false));
        }

        public override int GetPositionIncrementGap(string fieldName)
        {
            return 500;
        }
    }

    public virtual void TestTokenReuse()
    {
        Analyzer analyzer = new AnonymousAnalyzer1();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(NewTextField("f1", "a 5 a a", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Commit();
        SegmentCommitInfo info = writer.NewestSegment();
        writer.Dispose();
        SegmentReader reader = new SegmentReader(info, Version.LATEST.major, NewIOContext(Random()));
        PostingsEnum termPositions = MultiTerms.GetTermPostingsEnum(reader, "f1", new BytesRef("a"));
        AssertTrue(termPositions.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        int freq = termPositions.Freq();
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
                payloadAtt.SetPayload(null);
                posIncrAtt.SetPositionIncrement(0);
                termAtt.SetEmpty().Append("b");
                state = null;
                return true;
            }

            bool hasNext = input.IncrementToken();
            if (!hasNext)
                return false;
            if (Character.IsDigit(termAtt.Buffer()[0]))
            {
                posIncrAtt.SetPositionIncrement(termAtt.Buffer()[0] - '0');
            }

            if (first)
            {
                // set payload on first position only
                payloadAtt.SetPayload(new BytesRef(new byte[] { 100 }));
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

        internal readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
        internal readonly PayloadAttribute payloadAtt = AddAttribute(typeof(PayloadAttribute));
        internal readonly PositionIncrementAttribute posIncrAtt = AddAttribute(typeof(PositionIncrementAttribute));
    }

    private sealed class AnonymousAnalyzer1 : Analyzer
    {
        public override TokenStreamComponents CreateComponents(string fieldName)
        {
            Tokenizer tokenizer = new MockTokenizer(MockTokenizer.WHITESPACE, false);
            return new TokenStreamComponents(tokenizer, new AnonymousTokenFilter(tokenizer));
        }
    }

    public virtual void TestPreAnalyzedField()
    {
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new TextField("preanalyzed", new AnonymousTokenStream()));
        writer.AddDocument(doc);
        writer.Commit();
        SegmentCommitInfo info = writer.NewestSegment();
        writer.Dispose();
        SegmentReader reader = new SegmentReader(info, Version.LATEST.major, NewIOContext(Random()));
        PostingsEnum termPositions = reader.Postings(new Term("preanalyzed", "term1"), PostingsEnum.ALL);
        AssertTrue(termPositions.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(1, termPositions.Freq());
        AssertEquals(0, termPositions.NextPosition());
        termPositions = reader.Postings(new Term("preanalyzed", "term2"), PostingsEnum.ALL);
        AssertTrue(termPositions.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(2, termPositions.Freq());
        AssertEquals(1, termPositions.NextPosition());
        AssertEquals(3, termPositions.NextPosition());
        termPositions = reader.Postings(new Term("preanalyzed", "term3"), PostingsEnum.ALL);
        AssertTrue(termPositions.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        AssertEquals(1, termPositions.Freq());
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
        private CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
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
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        // f1 has no norms
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetOmitNorms(true);
        FieldType customType2 = new FieldType();
        customType2.SetStored(true);
        doc.Add(NewField("f1", "v1", customType));
        doc.Add(NewField("f1", "v2", customType2));
        // f2 has no TF
        FieldType customType3 = new FieldType(TextField.TYPE_NOT_STORED);
        customType3.SetIndexOptions(IndexOptions.DOCS);
        Org.Apache.Lucene.Document.Field f = NewField("f2", "v1", customType3);
        doc.Add(f);
        doc.Add(NewField("f2", "v2", customType2));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        writer.AddDocument(doc);
        // be sure to have a single segment
        writer.ForceMerge(1);
        writer.Dispose();
        TestUtil.CheckIndex(dir);
        LeafReader reader = GetOnlyLeafReader(DirectoryReader.Open(dir));
        FieldInfos fi = reader.GetFieldInfos();
        // f1
        AssertFalse("f1 should have no norms", fi.FieldInfo("f1").HasNorms());
        AssertEquals("omitTermFreqAndPositions field bit should not be set for f1", IndexOptions.DOCS_AND_FREQS_AND_POSITIONS, fi.FieldInfo("f1").GetIndexOptions());
        // f2
        AssertTrue("f2 should have norms", fi.FieldInfo("f2").HasNorms());
        AssertEquals("omitTermFreqAndPositions field bit should be set for f2", IndexOptions.DOCS, fi.FieldInfo("f2").GetIndexOptions());
        reader.Dispose();
    }

    /// <summary>
    /// Make sure that every new field doesn't increment memory usage by more than 16kB
    /// </summary>
    private void DoTestRAMUsage(Func<string, IndexableField> fieldSupplier)
    {
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetMaxBufferedDocs(10).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH)))
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            int numFields = 100;
            for (int i = 0; i < numFields; ++i)
            {
                doc.Add(fieldSupplier.Apply("f" + i));
            }

            w.AddDocument(doc);
            AssertTrue(w.HasChangesInRam());
            MatcherAssert.AssertThat(w.RamBytesUsed(), Matchers.LessThan(numFields * 16384));
        }
    }

    public virtual void TestRAMUsageStored()
    {
        DoTestRAMUsage(((field) => new StoredField(field, new BytesRef("Lucene"))));
    }

    public virtual void TestRAMUsageIndexed()
    {
        DoTestRAMUsage(((field) => new StringField(field, new BytesRef("Lucene"), Store.NO)));
    }

    public virtual void TestRAMUsagePoint()
    {
        DoTestRAMUsage(((field) => new IntPoint(field, 42)));
    }

    public virtual void TestRAMUsageNumericDocValue()
    {
        DoTestRAMUsage(((field) => new NumericDocValuesField(field, 42)));
    }

    public virtual void TestRAMUsageSortedDocValue()
    {
        DoTestRAMUsage(((field) => new SortedDocValuesField(field, new BytesRef("Lucene"))));
    }

    public virtual void TestRAMUsageBinaryDocValue()
    {
        DoTestRAMUsage(((field) => new BinaryDocValuesField(field, new BytesRef("Lucene"))));
    }

    public virtual void TestRAMUsageSortedNumericDocValue()
    {
        DoTestRAMUsage(((field) => new SortedNumericDocValuesField(field, 42)));
    }

    public virtual void TestRAMUsageSortedSetDocValue()
    {
        DoTestRAMUsage(((field) => new SortedSetDocValuesField(field, new BytesRef("Lucene"))));
    }

    public virtual void TestRAMUsageVector()
    {
        DoTestRAMUsage(((field) => new KnnFloatVectorField(field, new float[] { 1, 2, 3, 4 }, VectorSimilarityFunction.EUCLIDEAN)));
    }

    private class MockIndexableField : IndexableField
    {
        private readonly string field;
        private readonly BytesRef value;
        private readonly IndexableFieldType fieldType;
        internal MockIndexableField(string field, BytesRef value, IndexableFieldType fieldType)
        {
            this.field = field;
            this.value = value;
            this.fieldType = fieldType;
        }

        public virtual string Name()
        {
            return field;
        }

        public virtual IndexableFieldType FieldType()
        {
            return fieldType;
        }

        public virtual TokenStream TokenStream(Analyzer analyzer, TokenStream reuse)
        {
            return null;
        }

        public virtual BytesRef BinaryValue()
        {
            return value;
        }

        public virtual string StringValue()
        {
            return null;
        }

        public virtual System.IO.TextReader ReaderValue()
        {
            return null;
        }

        public virtual Number NumericValue()
        {
            return null;
        }

        public virtual StoredValue StoredValue()
        {
            return null;
        }

        public virtual InvertableType InvertableType()
        {
            return InvertableType.BINARY;
        }
    }

    public virtual void TestIndexBinaryValueWithoutTokenStream()
    {
        IList<FieldType> illegalFieldTypes = new List();
        {
            FieldType illegalFT = new FieldType();
            // cannot index a tokenized binary field
            illegalFT.SetTokenized(true);
            illegalFT.SetIndexOptions(IndexOptions.DOCS);
            illegalFT.Freeze();
            illegalFieldTypes.Add(illegalFT);
        }

        {
            FieldType illegalFT = new FieldType();
            illegalFT.SetTokenized(false);
            // cannot index positions on a binary field
            illegalFT.SetIndexOptions(IndexOptions.DOCS_AND_FREQS_AND_POSITIONS);
            illegalFT.Freeze();
            illegalFieldTypes.Add(illegalFT);
        }

        {
            FieldType illegalFT = new FieldType();
            illegalFT.SetTokenized(false);
            illegalFT.SetIndexOptions(IndexOptions.DOCS);
            illegalFT.SetStoreTermVectors(true);
            // cannot index term vector positions
            illegalFT.SetStoreTermVectorPositions(true);
            illegalFT.Freeze();
            illegalFieldTypes.Add(illegalFT);
        }

        {
            FieldType illegalFT = new FieldType();
            illegalFT.SetTokenized(false);
            illegalFT.SetIndexOptions(IndexOptions.DOCS);
            illegalFT.SetStoreTermVectors(true);
            // cannot index term vector offsets
            illegalFT.SetStoreTermVectorOffsets(true);
            illegalFT.Freeze();
            illegalFieldTypes.Add(illegalFT);
        }

        foreach (FieldType ft in illegalFieldTypes)
        {
            using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetOpenMode(OpenMode.CREATE)))
            {
                MockIndexableField field = new MockIndexableField("field", new BytesRef("a"), ft);
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(field);
                ExpectThrows(typeof(ArgumentException), (() => w.AddDocument(doc)));
            }
        }

        using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetOpenMode(OpenMode.CREATE)))
        {
            // Field that has both a null token stream and a null binary value
            MockIndexableField field = new MockIndexableField("field", null, StringField.TYPE_NOT_STORED);
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(field);
            ExpectThrows(typeof(ArgumentException), (() => w.AddDocument(doc)));
        }

        IList<FieldType> legalFieldTypes = new List();
        {
            FieldType ft = new FieldType();
            ft.SetTokenized(false);
            ft.SetIndexOptions(IndexOptions.DOCS);
            ft.SetOmitNorms(false);
            ft.Freeze();
            legalFieldTypes.Add(ft);
        }

        {
            FieldType ft = new FieldType();
            ft.SetTokenized(false);
            ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
            ft.SetOmitNorms(false);
            ft.Freeze();
            legalFieldTypes.Add(ft);
        }

        {
            FieldType ft = new FieldType();
            ft.SetTokenized(false);
            ft.SetIndexOptions(IndexOptions.DOCS);
            ft.SetOmitNorms(true);
            ft.Freeze();
            legalFieldTypes.Add(ft);
        }

        {
            FieldType ft = new FieldType();
            ft.SetTokenized(false);
            ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
            ft.SetOmitNorms(true);
            ft.Freeze();
            legalFieldTypes.Add(ft);
        }

        {
            FieldType ft = new FieldType();
            ft.SetTokenized(false);
            ft.SetIndexOptions(IndexOptions.DOCS);
            ft.SetStoreTermVectors(true);
            ft.Freeze();
            legalFieldTypes.Add(ft);
        }

        {
            FieldType ft = new FieldType();
            ft.SetTokenized(false);
            ft.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
            ft.SetStoreTermVectors(true);
            ft.Freeze();
            legalFieldTypes.Add(ft);
        }

        foreach (FieldType ft in legalFieldTypes)
        {
            using (Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig().SetOpenMode(OpenMode.CREATE)))
            {
                MockIndexableField field = new MockIndexableField("field", new BytesRef("a"), ft);
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(field);
                doc.Add(field);
                w.AddDocument(doc);
            }

            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                LeafReader leafReader = GetOnlyLeafReader(reader);
                {
                    Terms terms = leafReader.Terms("field");
                    AssertEquals(1, terms.GetSumDocFreq());
                    if (ft.IndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS) >= 0)
                    {
                        AssertEquals(2, terms.GetSumTotalTermFreq());
                    }
                    else
                    {
                        AssertEquals(1, terms.GetSumTotalTermFreq());
                    }

                    Org.Apache.Lucene.Index.TermsEnum termsEnum = terms.GetEnumerator();
                    AssertTrue(termsEnum.SeekExact(new BytesRef("a")));
                    PostingsEnum pe = termsEnum.Postings(null, PostingsEnum.ALL);
                    AssertEquals(0, pe.NextDoc());
                    if (ft.IndexOptions().CompareTo(IndexOptions.DOCS_AND_FREQS) >= 0)
                    {
                        AssertEquals(2, pe.Freq());
                    }
                    else
                    {
                        AssertEquals(1, pe.Freq());
                    }

                    AssertEquals(-1, pe.NextPosition());
                    AssertEquals(DocIdSetIterator.NO_MORE_DOCS, pe.NextDoc());
                }

                if (ft.StoreTermVectors())
                {
                    Terms tvTerms = leafReader.TermVectors()[0].Terms("field");
                    AssertEquals(1, tvTerms.GetSumDocFreq());
                    AssertEquals(2, tvTerms.GetSumTotalTermFreq());
                    Org.Apache.Lucene.Index.TermsEnum tvTermsEnum = tvTerms.GetEnumerator();
                    AssertTrue(tvTermsEnum.SeekExact(new BytesRef("a")));
                    PostingsEnum pe = tvTermsEnum.Postings(null, PostingsEnum.ALL);
                    AssertEquals(0, pe.NextDoc());
                    AssertEquals(2, pe.Freq());
                    AssertEquals(-1, pe.NextPosition());
                    AssertEquals(DocIdSetIterator.NO_MORE_DOCS, pe.NextDoc());
                }
                else
                {
                    AssertNull(leafReader.TermVectors()[0]);
                }
            }
        }
    }
}