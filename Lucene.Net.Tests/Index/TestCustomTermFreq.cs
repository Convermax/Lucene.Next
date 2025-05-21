using static Org.Apache.Lucene.Index.PostingsEnum;
using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Analysis.Tokenattributes;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Search.Similarities;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Index;
public class TestCustomTermFreq : LuceneTestCase
{
    private sealed class CannedTermFreqs : TokenStream
    {
        private readonly string[] terms;
        private readonly int[] termFreqs;
        private readonly CharTermAttribute termAtt = AddAttribute(typeof(CharTermAttribute));
        private readonly TermFrequencyAttribute termFreqAtt = AddAttribute(typeof(TermFrequencyAttribute));
        private int upto;
        public CannedTermFreqs(string[] terms, int[] termFreqs)
        {
            this.terms = terms;
            this.termFreqs = termFreqs;
            if (!(terms.Length == termFreqs.Length))
                Debug.Fail("terms.length==termFreqs.length");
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 42, 128 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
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
        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestSingletonTermsTwoDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 42, 128 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        field = new Org.Apache.Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 50, 50 }), fieldType);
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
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
        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestRepeatTermsTwoDocs()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        fieldType.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        field = new Org.Apache.Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 50, 60, 70, 80 }), fieldType);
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
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        fieldType.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        field = new Org.Apache.Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 50, 60, 70, 80 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = MultiTerms.GetTerms(r, "field").GetEnumerator();
        AssertTrue(termsEnum.SeekExact(NewBytesRef("foo")));
        AssertEquals(179, termsEnum.TotalTermFreq());
        AssertTrue(termsEnum.SeekExact(NewBytesRef("bar")));
        AssertEquals(368, termsEnum.TotalTermFreq());
        IOUtils.Dispose(r, w, dir);
    }

    // you can't index proximity with custom term freqs:
    public virtual void TestInvalidProx()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
        doc.Add(field);
        Exception e = ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            w.AddDocument(doc);
        }));
        AssertEquals("field \"field\": cannot index positions while using custom TermFrequencyAttribute", e.GetMessage());
        IOUtils.Dispose(w, dir);
    }

    // you can't index DOCS_ONLY with custom term freq
    public virtual void TestInvalidDocsOnly()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType.SetIndexOptions(IndexOptions.DOCS);
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
        doc.Add(field);
        Exception e = ExpectThrows(typeof(InvalidOperationException), (() =>
        {
            w.AddDocument(doc);
        }));
        AssertEquals("field \"field\": must index term freq while using custom TermFrequencyAttribute", e.GetMessage());
        IOUtils.Dispose(w, dir);
    }

    // sum of term freqs must fit in an int
    public virtual void TestOverflowInt()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType.SetIndexOptions(IndexOptions.DOCS);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new Org.Apache.Lucene.Document.Field("field", "this field should be indexed", fieldType));
        w.AddDocument(doc);
        Org.Apache.Lucene.Document.Document doc2 = new Org.Apache.Lucene.Document.Document();
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar" }, new int[] { 3, int.MaxValue }), fieldType);
        doc2.Add(field);
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc2);
        }));
        IndexReader r = DirectoryReader.Open(w);
        AssertEquals(1, r.NumDocs());
        IOUtils.Dispose(r, w, dir);
    }

    public virtual void TestInvalidTermVectorPositions()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        fieldType.SetStoreTermVectors(true);
        fieldType.SetStoreTermVectorPositions(true);
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
        doc.Add(field);
        Exception e = ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        AssertEquals("field \"field\": cannot index term vector positions while using custom TermFrequencyAttribute", e.GetMessage());
        IOUtils.Dispose(w, dir);
    }

    public virtual void TestInvalidTermVectorOffsets()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        fieldType.SetStoreTermVectors(true);
        fieldType.SetStoreTermVectorOffsets(true);
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
        doc.Add(field);
        Exception e = ExpectThrows(typeof(ArgumentException), (() =>
        {
            w.AddDocument(doc);
        }));
        AssertEquals("field \"field\": cannot index term vector offsets while using custom TermFrequencyAttribute", e.GetMessage());
        IOUtils.Dispose(w, dir);
    }

    public virtual void TestTermVectors()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        fieldType.SetStoreTermVectors(true);
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        fieldType.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        field = new Org.Apache.Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 50, 60, 70, 80 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        IndexReader r = DirectoryReader.Open(w);
        Fields fields = r.TermVectors()[0];
        Org.Apache.Lucene.Index.TermsEnum termsEnum = fields.Terms("field").GetEnumerator();
        AssertTrue(termsEnum.SeekExact(NewBytesRef("bar")));
        AssertEquals(228, termsEnum.TotalTermFreq());
        PostingsEnum postings = termsEnum.Postings(null);
        AssertNotNull(postings);
        AssertEquals(0, postings.NextDoc());
        AssertEquals(228, postings.Freq());
        AssertEquals(NO_MORE_DOCS, postings.NextDoc());
        AssertTrue(termsEnum.SeekExact(NewBytesRef("foo")));
        AssertEquals(59, termsEnum.TotalTermFreq());
        postings = termsEnum.Postings(null);
        AssertNotNull(postings);
        AssertEquals(0, postings.NextDoc());
        AssertEquals(59, postings.Freq());
        AssertEquals(NO_MORE_DOCS, postings.NextDoc());
        fields = r.TermVectors()[1];
        termsEnum = fields.Terms("field").GetEnumerator();
        AssertTrue(termsEnum.SeekExact(NewBytesRef("bar")));
        AssertEquals(140, termsEnum.TotalTermFreq());
        postings = termsEnum.Postings(null);
        AssertNotNull(postings);
        AssertEquals(0, postings.NextDoc());
        AssertEquals(140, postings.Freq());
        AssertEquals(NO_MORE_DOCS, postings.NextDoc());
        AssertTrue(termsEnum.SeekExact(NewBytesRef("foo")));
        AssertEquals(120, termsEnum.TotalTermFreq());
        postings = termsEnum.Postings(null);
        AssertNotNull(postings);
        AssertEquals(0, postings.NextDoc());
        AssertEquals(120, postings.Freq());
        AssertEquals(NO_MORE_DOCS, postings.NextDoc());
        IOUtils.Dispose(r, w, dir);
    }

    /// <summary>
    /// Similarity holds onto the FieldInvertState for subsequent verification.
    /// </summary>
    private class NeverForgetsSimilarity : Similarity
    {
        public FieldInvertState lastState;
        private static readonly NeverForgetsSimilarity INSTANCE = new NeverForgetsSimilarity();
        private NeverForgetsSimilarity()
        {
        }

        public override long ComputeNorm(FieldInvertState state)
        {
            this.lastState = state;
            return 1;
        }

        public override Org.Apache.Lucene.Search.Similarities.Similarity.SimScorer Scorer(float boost, CollectionStatistics collectionStats, params TermStatistics[] termStats)
        {
            throw new NotSupportedException();
        }
    }

    public virtual void TestFieldInvertState()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        iwc.SetSimilarity(NeverForgetsSimilarity.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType fieldType = new FieldType(TextField.TYPE_NOT_STORED);
        fieldType.SetIndexOptions(IndexOptions.DOCS_AND_FREQS);
        Org.Apache.Lucene.Document.Field field = new Org.Apache.Lucene.Document.Field("field", new CannedTermFreqs(new string[] { "foo", "bar", "foo", "bar" }, new int[] { 42, 128, 17, 100 }), fieldType);
        doc.Add(field);
        w.AddDocument(doc);
        FieldInvertState fis = NeverForgetsSimilarity.INSTANCE.lastState;
        AssertEquals(228, fis.GetMaxTermFrequency());
        AssertEquals(2, fis.GetUniqueTermCount());
        AssertEquals(0, fis.GetNumOverlap());
        AssertEquals(287, fis.GetLength());
        IOUtils.Dispose(w, dir);
    }
}