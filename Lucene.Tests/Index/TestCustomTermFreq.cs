using Lucene.Analysis;
using Lucene.Analysis.TokenAttributes;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Index;

public class TestCustomTermFreq : LuceneTestCase
{
    private sealed class CannedTermFreqs : TokenStream
    {
        private readonly string[] terms;
        private readonly int[] termFreqs;
        private readonly CharTermAttribute termAtt;
        private readonly TermFrequencyAttribute termFreqAtt;
        private int upto;
        public CannedTermFreqs(string[] terms, int[] termFreqs)
        {
            this.terms = terms;
            this.termFreqs = termFreqs;
            termAtt = AddAttribute<CharTermAttribute>(typeof(CharTermAttribute));
            termFreqAtt = AddAttribute<TermFrequencyAttribute>(typeof(TermFrequencyAttribute));
            if (Asserts.Enabled && !(terms.Length == termFreqs.Length))
                throw new InvalidOperationException("terms.length==termFreqs.length");
        }

        public override bool IncrementToken()
        {
            if (upto == terms.Length)
            {
                return false;
            }

            ClearAttributes();
            termAtt.Append(terms[upto]);
            termFreqAtt.SetTermFrequency(termFreqs[upto]);
            upto++;
            return true;
        }

        public override void Reset()
        {
            upto = 0;
        }
    }

    public virtual void TestSingletonTermsOneDoc()
    {
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random()))))
        {
            Document doc = new Document();
            FieldType fieldType = GetTermDocFieldType();
            Field field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 42, 128 }), fieldType);
            doc.Add(field);
            w.AddDocument(doc);
            using (IndexReader r = DirectoryReader.Open(w))
            {
                PostingsEnum postings = MultiTerms.GetTermPostingsEnum(r, "field", NewBytesRef("bar"), (int)(PostingsEnum.FREQS));
                AssertNotNull(postings);
                AssertEquals(0, postings.NextDoc());
                AssertEquals(128, postings.Freq());
                AssertEquals(NO_MORE_DOCS, postings.NextDoc());
                postings = MultiTerms.GetTermPostingsEnum(r, "field", NewBytesRef("foo"), (int)(PostingsEnum.FREQS));
                AssertNotNull(postings);
                AssertEquals(0, postings.NextDoc());
                AssertEquals(42, postings.Freq());
                AssertEquals(NO_MORE_DOCS, postings.NextDoc());
            }
        }
    }

    public virtual void TestRepeatedTerms()
    {
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random()))))
        {
            Document doc = new Document();
            FieldType fieldType = GetTermDocFieldType();
            Field field = new Field("field", new CannedTermFreqs(new string[] { "foo", "foo" }, new int[] { 42, 128 }), fieldType);
            doc.Add(field);
            ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddDocument(doc)));
            AssertEquals("Document update skipped due to duplicate termdoc term", e.GetMessage());
            TermsHashPerField.DuplicateTermException dte = (TermsHashPerField.DuplicateTermException)(e.GetCause());
            AssertEquals("field 'field' has duplicate term 'foo'", dte.GetMessage());
            // ensure IndexWriter remains open and doc was skipped
            field = new Field("field", new CannedTermFreqs(new string[] { "foo" }, new int[] { 42 }), fieldType);
            Document okDoc = new Document();
            okDoc.Add(field);
            w.AddDocument(okDoc);
            using (IndexReader r = DirectoryReader.Open(w))
            {
                AssertEquals(1, r.NumDocs());
            }
        }
    }

    private static FieldType GetTermDocFieldType()
    {
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType.SetIndexOptions(IndexOptions.DOCS_AND_CUSTOM_FREQS);
        return fieldType;
    }

    private static FieldType GetLegacyFieldType()
    {
        // It is possible to store custom term frequencies in fields that are *not* labeled as term-doc
        // fields. These will sum term frequencies rather than counts and have more places where they
        // may overflow these aggregates.
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        return fieldType;
    }

    public virtual void TestSingletonTermsTwoDocs()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType fieldType = GetTermDocFieldType();
        Field field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 42, 128 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        doc = new Document();
        field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 50, 50 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        PostingsEnum postings = MultiTerms.GetTermPostingsEnum(r, "field", NewBytesRef("bar"), (int)(PostingsEnum.FREQS));
        AssertNotNull(postings);
        AssertEquals(0, postings.NextDoc());
        AssertEquals(128, postings.Freq());
        AssertEquals(1, postings.NextDoc());
        AssertEquals(50, postings.Freq());
        AssertEquals(NO_MORE_DOCS, postings.NextDoc());
        postings = MultiTerms.GetTermPostingsEnum(r, "field", NewBytesRef("foo"), (int)(PostingsEnum.FREQS));
        AssertNotNull(postings);
        AssertEquals(0, postings.NextDoc());
        AssertEquals(42, postings.Freq());
        AssertEquals(1, postings.NextDoc());
        AssertEquals(50, postings.Freq());
        AssertEquals(NO_MORE_DOCS, postings.NextDoc());
        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestRepeatTermsOneDoc()
    {
        // With legacy field type, we sum the individual term freqs
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random()))))
        {
            Document doc = new Document();
            FieldType fieldType = GetLegacyFieldType();
            Field field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
            doc.Add(field);
            w.AddDocument(doc);
            using (IndexReader r = DirectoryReader.Open(w))
            {
                PostingsEnum postings = MultiTerms.GetTermPostingsEnum(r, "field", NewBytesRef("bar"), (int)(PostingsEnum.FREQS));
                AssertNotNull(postings);
                AssertEquals(0, postings.NextDoc());
                AssertEquals(228, postings.Freq());
                AssertEquals(NO_MORE_DOCS, postings.NextDoc());
                postings = MultiTerms.GetTermPostingsEnum(r, "field", NewBytesRef("foo"), (int)(PostingsEnum.FREQS));
                AssertNotNull(postings);
                AssertEquals(0, postings.NextDoc());
                AssertEquals(59, postings.Freq());
                AssertEquals(NO_MORE_DOCS, postings.NextDoc());
            }
        }
    }

    public virtual void TestRepeatTermsTwoDocs()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType fieldType = GetLegacyFieldType();
        Field field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        doc = new Document();
        field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 50, 60, 70, 80 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        PostingsEnum postings = MultiTerms.GetTermPostingsEnum(r, "field", NewBytesRef("bar"), (int)(PostingsEnum.FREQS));
        AssertNotNull(postings);
        AssertEquals(0, postings.NextDoc());
        AssertEquals(228, postings.Freq());
        AssertEquals(1, postings.NextDoc());
        AssertEquals(140, postings.Freq());
        AssertEquals(NO_MORE_DOCS, postings.NextDoc());
        postings = MultiTerms.GetTermPostingsEnum(r, "field", NewBytesRef("foo"), (int)(PostingsEnum.FREQS));
        AssertNotNull(postings);
        AssertEquals(0, postings.NextDoc());
        AssertEquals(59, postings.Freq());
        AssertEquals(1, postings.NextDoc());
        AssertEquals(120, postings.Freq());
        AssertEquals(NO_MORE_DOCS, postings.NextDoc());
        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestTotalTermFreq()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType fieldType = GetLegacyFieldType();
        Field field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar", "baz" }, new int[] { 42, 128, 17, 100, 99 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        doc = new Document();
        field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 50, 60, 70, 80 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        TermsEnum termsEnum = MultiTerms.GetTerms(r, "field").GetEnumerator();
        AssertTrue(termsEnum.SeekExact(NewBytesRef("foo")));
        AssertEquals(179, termsEnum.TotalTermFreq());
        AssertTrue(termsEnum.SeekExact(NewBytesRef("bar")));
        AssertEquals(368, termsEnum.TotalTermFreq());
        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestTotalTermFreqTermDoc()
    {
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random()))))
        {
            Document doc = new Document();
            FieldType fieldType = GetTermDocFieldType();
            Field field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 42, 128 }), fieldType);
            doc.Add(field);
            w.AddDocument(doc);
            doc = new Document();
            field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 50, 60 }), fieldType);
            doc.Add(field);
            w.AddDocument(doc);
            using (IndexReader r = DirectoryReader.Open(w))
            {
                TermsEnum termsEnum = MultiTerms.GetTerms(r, "field").GetEnumerator();
                AssertTrue(termsEnum.SeekExact(NewBytesRef("foo")));
                AssertEquals(92, termsEnum.TotalTermFreq());
                AssertTrue(termsEnum.SeekExact(NewBytesRef("bar")));
                AssertEquals(188, termsEnum.TotalTermFreq());
            }
        }
    }

    // you can't index proximity with custom term freqs:
    public virtual void TestInvalidProx()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        Field field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
        doc.Add(field);
        Exception e = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            w.AddDocument(doc);
        }));
        AssertEquals("field \"field\": cannot index positions while using custom TermFrequencyAttribute", e.GetMessage());
        IOUtils.Dispose(w, dir);
    }

    // you can't index DOCS_ONLY with custom term freq
    public virtual void TestInvalidDocsOnly()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType.SetIndexOptions(IndexOptions.DOCS);
        Field field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
        doc.Add(field);
        Exception e = ExpectThrows<InvalidOperationException>(typeof(InvalidOperationException), (() =>
        {
            w.AddDocument(doc);
        }));
        AssertEquals("field \"field\": must index term freq while using custom TermFrequencyAttribute", e.GetMessage());
        IOUtils.Dispose(w, dir);
    }

    // sum of term freqs must fit in an int
    public virtual void TestOverflowInt()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())));
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType.SetIndexOptions(IndexOptions.DOCS);
        Document doc = new Document();
        doc.Add(new Field("field", "this field should be indexed", fieldType));
        w.AddDocument(doc);
        Document doc2 = new Document();
        Field field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 3, int.MaxValue }), fieldType);
        doc2.Add(field);
        ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc2);
        }));
        IndexReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.NumDocs());
        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestNoOverflowInt()
    {
        using (Directory dir = NewDirectory())
        using (IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random()))))
        {
            // Using the termdoc field type enables us to store large term frequencies that would
            // otherwise overflow totalTermFreq
            FieldType fieldType = GetTermDocFieldType();
            Document doc2 = new Document();
            Field field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 3, int.MaxValue }), fieldType);
            doc2.Add(field);
            w.AddDocument(doc2);
            using (IndexReader r = DirectoryReader.Open(w))
            {
                AssertEquals(1, r.NumDocs());
                TermsEnum termsEnum = MultiTerms.GetTerms(r, "field").GetEnumerator();
                AssertTrue(termsEnum.SeekExact(NewBytesRef("foo")));
                AssertEquals(3, termsEnum.TotalTermFreq());
                PostingsEnum postings = termsEnum.Postings(null);
                AssertNotNull(postings);
                AssertEquals(0, postings.NextDoc());
                AssertEquals(3, postings.Freq());
                AssertEquals(NO_MORE_DOCS, postings.NextDoc());
                AssertTrue(termsEnum.SeekExact(NewBytesRef("bar")));
                AssertEquals(int.MaxValue, termsEnum.TotalTermFreq());
                postings = termsEnum.Postings(null);
                AssertNotNull(postings);
                AssertEquals(0, postings.NextDoc());
                AssertEquals(int.MaxValue, postings.Freq());
                AssertEquals(NO_MORE_DOCS, postings.NextDoc());
            }
        }
    }

    public virtual void TestInvalidTermVectorPositions()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType fieldType = GetTermDocFieldType();
        fieldType.SetStoreTermVectors(true);
        fieldType.SetStoreTermVectorPositions(true);
        Field field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
        doc.Add(field);
        Exception e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        AssertEquals("field \"field\": cannot index term vector positions while using custom TermFrequencyAttribute", e.GetMessage());
        IOUtils.Dispose(w, dir);
    }

    public virtual void TestInvalidTermVectorOffsets()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType fieldType = GetTermDocFieldType();
        fieldType.SetStoreTermVectors(true);
        fieldType.SetStoreTermVectorOffsets(true);
        Field field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
        doc.Add(field);
        Exception e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        AssertEquals("field \"field\": cannot index term vector offsets while using custom TermFrequencyAttribute", e.GetMessage());
        IOUtils.Dispose(w, dir);
    }

    public virtual void TestTermVectors()
    {
        Directory dir = NewDirectory();
        IndexWriter w = new IndexWriter(dir, new IndexWriterConfig(new MockAnalyzer(Random())));
        Document doc = new Document();
        FieldType fieldType = GetTermDocFieldType();
        fieldType.SetStoreTermVectors(true);
        Field field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 42, 128 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        doc = new Document();
        fieldType.SetIndexOptions(IndexOptions.DOCS_AND_CUSTOM_FREQS);
        field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 50, 60 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        Fields fields = r.TermVectors()[0];
        TermsEnum termsEnum = fields.Terms("field").GetEnumerator();
        AssertTrue(termsEnum.SeekExact(NewBytesRef("bar")));
        AssertEquals(128, termsEnum.TotalTermFreq());
        PostingsEnum postings = termsEnum.Postings(null);
        AssertNotNull(postings);
        AssertEquals(0, postings.NextDoc());
        AssertEquals(128, postings.Freq());
        AssertEquals(NO_MORE_DOCS, postings.NextDoc());
        AssertTrue(termsEnum.SeekExact(NewBytesRef("foo")));
        AssertEquals(42, termsEnum.TotalTermFreq());
        postings = termsEnum.Postings(null);
        AssertNotNull(postings);
        AssertEquals(0, postings.NextDoc());
        AssertEquals(42, postings.Freq());
        AssertEquals(NO_MORE_DOCS, postings.NextDoc());
        fields = r.TermVectors()[1];
        termsEnum = fields.Terms("field").GetEnumerator();
        AssertTrue(termsEnum.SeekExact(NewBytesRef("bar")));
        AssertEquals(60, termsEnum.TotalTermFreq());
        postings = termsEnum.Postings(null);
        AssertNotNull(postings);
        AssertEquals(0, postings.NextDoc());
        AssertEquals(60, postings.Freq());
        AssertEquals(NO_MORE_DOCS, postings.NextDoc());
        AssertTrue(termsEnum.SeekExact(NewBytesRef("foo")));
        AssertEquals(50, termsEnum.TotalTermFreq());
        postings = termsEnum.Postings(null);
        AssertNotNull(postings);
        AssertEquals(0, postings.NextDoc());
        AssertEquals(50, postings.Freq());
        AssertEquals(NO_MORE_DOCS, postings.NextDoc());
        IOUtils.Dispose(r, w, dir);
    }

    /// <summary>
    /// Similarity holds onto the FieldInvertState for subsequent verification.
    /// </summary>
    private class NeverForgetsSimilarity : Similarity
    {
        public FieldInvertState lastState;
        internal static readonly NeverForgetsSimilarity INSTANCE = new NeverForgetsSimilarity();
        private NeverForgetsSimilarity()
        {
        }

        public override long ComputeNorm(FieldInvertState state)
        {
            this.lastState = state;
            return 1;
        }

        public override Similarity.SimScorer Scorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
        {
            throw new NotSupportedException();
        }
    }

    public virtual void TestFieldInvertState()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = new IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetSimilarity(NeverForgetsSimilarity.INSTANCE);
        IndexWriter w = new IndexWriter(dir, iwc);
        Document doc = new Document();
        FieldType fieldType = GetTermDocFieldType();
        Field field = new Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 42, 128 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        FieldInvertState fis = NeverForgetsSimilarity.INSTANCE.lastState;
        AssertEquals(128, fis.GetMaxTermFrequency());
        AssertEquals(2, fis.GetUniqueTermCount());
        AssertEquals(0, fis.GetNumOverlap());
        AssertEquals(2, fis.GetLength());
        IOUtils.Dispose(w, dir);
    }
}
