using static Lucene.Index.PostingsEnum;
using Lucene.Analysis;
using Lucene.Analysis.Tokenattributes;
using Lucene.Document;
using Lucene.Search;
using Lucene.Search.Similarities;
using Lucene.Store;
using Lucene.Tests.Analysis;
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
using static Lucene.Search.DocIdSetIterator;

namespace Lucene.Index;
public class TestCustomTermFreq : LuceneTestCase
{
    private sealed class CannedTermFreqs : TokenStream
    {
        private readonly string[] terms;
        private readonly int[] termFreqs;
        private readonly CharTermAttribute termAtt ;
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
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()))))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            FieldType fieldType = GetTermDocFieldType();
            Lucene.Document.Field field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 42, 128 }), fieldType);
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
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()))))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            FieldType fieldType = GetTermDocFieldType();
            Lucene.Document.Field field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "foo" }, new int[] { 42, 128 }), fieldType);
            doc.Add(field);
            ArgumentException e = ExpectThrows<ArgumentException>(typeof(ArgumentException), (() => w.AddDocument(doc)));
            AssertEquals("Document update skipped due to duplicate termdoc term", e.GetMessage());
            TermsHashPerField.DuplicateTermException dte = (TermsHashPerField.DuplicateTermException)(e.GetCause());
            AssertEquals("field 'field' has duplicate term 'foo'", dte.GetMessage());
            // ensure IndexWriter remains open and doc was skipped
            field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo" }, new int[] { 42 }), fieldType);
            Lucene.Document.Document okDoc = new Lucene.Document.Document();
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType fieldType = GetTermDocFieldType();
        Lucene.Document.Field field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 42, 128 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 50, 50 }), fieldType);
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
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()))))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            FieldType fieldType = GetLegacyFieldType();
            Lucene.Document.Field field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType fieldType = GetLegacyFieldType();
        Lucene.Document.Field field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 50, 60, 70, 80 }), fieldType);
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType fieldType = GetLegacyFieldType();
        Lucene.Document.Field field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar", "baz" }, new int[] { 42, 128, 17, 100, 99 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 50, 60, 70, 80 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        Lucene.Index.TermsEnum termsEnum = MultiTerms.GetTerms(r, "field").GetEnumerator();
        AssertTrue(termsEnum.SeekExact(NewBytesRef("foo")));
        AssertEquals(179, termsEnum.TotalTermFreq());
        AssertTrue(termsEnum.SeekExact(NewBytesRef("bar")));
        AssertEquals(368, termsEnum.TotalTermFreq());
        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestTotalTermFreqTermDoc()
    {
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()))))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            FieldType fieldType = GetTermDocFieldType();
            Lucene.Document.Field field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 42, 128 }), fieldType);
            doc.Add(field);
            w.AddDocument(doc);
            doc = new Lucene.Document.Document();
            field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 50, 60 }), fieldType);
            doc.Add(field);
            w.AddDocument(doc);
            using (IndexReader r = DirectoryReader.Open(w))
            {
                Lucene.Index.TermsEnum termsEnum = MultiTerms.GetTerms(r, "field").GetEnumerator();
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        Lucene.Document.Field field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType.SetIndexOptions(IndexOptions.DOCS);
        Lucene.Document.Field field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType.SetIndexOptions(IndexOptions.DOCS);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new Lucene.Document.Field("field", "this field should be indexed", fieldType));
        w.AddDocument(doc);
        Lucene.Document.Document doc2 = new Lucene.Document.Document();
        Lucene.Document.Field field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 3, int.MaxValue }), fieldType);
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
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()))))
        {
            // Using the termdoc field type enables us to store large term frequencies that would
            // otherwise overflow totalTermFreq
            FieldType fieldType = GetTermDocFieldType();
            Lucene.Document.Document doc2 = new Lucene.Document.Document();
            Lucene.Document.Field field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 3, int.MaxValue }), fieldType);
            doc2.Add(field);
            w.AddDocument(doc2);
            using (IndexReader r = DirectoryReader.Open(w))
            {
                AssertEquals(1, r.NumDocs());
                Lucene.Index.TermsEnum termsEnum = MultiTerms.GetTerms(r, "field").GetEnumerator();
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType fieldType = GetTermDocFieldType();
        fieldType.SetStoreTermVectors(true);
        fieldType.SetStoreTermVectorPositions(true);
        Lucene.Document.Field field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType fieldType = GetTermDocFieldType();
        fieldType.SetStoreTermVectors(true);
        fieldType.SetStoreTermVectorOffsets(true);
        Lucene.Document.Field field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType fieldType = GetTermDocFieldType();
        fieldType.SetStoreTermVectors(true);
        Lucene.Document.Field field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 42, 128 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        doc = new Lucene.Document.Document();
        fieldType.SetIndexOptions(IndexOptions.DOCS_AND_CUSTOM_FREQS);
        field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 50, 60 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        Fields fields = r.TermVectors()[0];
        Lucene.Index.TermsEnum termsEnum = fields.Terms("field").GetEnumerator();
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

        public override Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, FieldStats fieldStats, params TermStats[] termStats)
        {
            throw new NotSupportedException();
        }
    }

    public virtual void TestFieldInvertState()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetSimilarity(NeverForgetsSimilarity.INSTANCE);
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        FieldType fieldType = GetTermDocFieldType();
        Lucene.Document.Field field = new Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 42, 128 }), fieldType);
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