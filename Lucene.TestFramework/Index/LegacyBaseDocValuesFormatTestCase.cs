using static Lucene.Search.DocIdSetIterator;
using Lucene.Analysis;
using Lucene.Codecs;
using Lucene.Codecs.Simpletext;
using Lucene.Document;
using Lucene.Index;
using static Lucene.Index.CheckIndex.Status;
using static Lucene.Index.TermsEnum;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Automaton;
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

namespace Lucene.Tests.Index;
public abstract class LegacyBaseDocValuesFormatTestCase : BaseIndexFileFormatTestCase
{
    private RandomLongValues longValues;

    // the values of a test come from the same distribution, so that patterns in the values show
    private long NextLongValue()
    {
        if (longValues == null)
        {
            longValues = RandomLongValues.Random(Random());
        }

        return longValues.NextValue();
    }

    protected override void AddRandomFields(Lucene.Document.Document doc)
    {
        if (Usually())
        {
            doc.Add(new NumericDocValuesField("ndv", Random().NextInt(1 << 12)));
            doc.Add(new BinaryDocValuesField("bdv", NewBytesRef(TestUtil.RandomSimpleString(Random()))));
            doc.Add(new SortedDocValuesField("sdv", NewBytesRef(TestUtil.RandomSimpleString(Random(), 2))));
        }

        int numValues = Random().NextInt(5);
        for (int i = 0; i < numValues; ++i)
        {
            doc.Add(new SortedSetDocValuesField("ssdv", NewBytesRef(TestUtil.RandomSimpleString(Random(), 2))));
        }

        numValues = Random().NextInt(5);
        for (int i = 0; i < numValues; ++i)
        {
            doc.Add(new SortedNumericDocValuesField("sndv", NextLongValue()));
        }
    }

    public virtual void TestOneNumber()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        string longTerm = "longtermlongtermlongtermlongtermlongtermlongtermlongtermlongterm" + "longtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongterm";
        string text = "This is the text to be indexed. " + longTerm;
        doc.Add(NewTextField("fieldname", text, Field.Store.YES));
        doc.Add(new NumericDocValuesField("dv", 5));
        iwriter.AddDocument(doc);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        IndexSearcher isearcher = new IndexSearcher(ireader);
        StoredFields storedFields = isearcher.StoredFields();
        AssertEquals(1, isearcher.Count(new TermQuery(new Term("fieldname", longTerm))));
        Query query = new TermQuery(new Term("fieldname", "text"));
        TopDocs hits = isearcher.Search(query, 1);
        AssertEquals(1, hits.totalHits.value);
        // Iterate through the results:
        for (int i = 0; i < hits.scoreDocs.Length; i++)
        {
            Lucene.Document.Document hitDoc = storedFields.Document(hits.scoreDocs[i].doc);
            AssertEquals(text, hitDoc["fieldname"]);
            if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
                throw new InvalidOperationException("ireader.Leaves().Count==1");
            NumericDocValues dv = ireader.Leaves()[0].Reader().GetNumericDocValues("dv");
            int docID = hits.scoreDocs[i].doc;
            AssertEquals(docID, dv.Advance(docID));
            AssertEquals(5, dv.LongValue());
        }

        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestOneFloat()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        string longTerm = "longtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongterm";
        string text = "This is the text to be indexed. " + longTerm;
        doc.Add(NewTextField("fieldname", text, Field.Store.YES));
        doc.Add(new FloatDocValuesField("dv", 5.7F));
        iwriter.AddDocument(doc);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        IndexSearcher isearcher = new IndexSearcher(ireader);
        StoredFields storedFields = isearcher.StoredFields();
        AssertEquals(1, isearcher.Count(new TermQuery(new Term("fieldname", longTerm))));
        Query query = new TermQuery(new Term("fieldname", "text"));
        TopDocs hits = isearcher.Search(query, 1);
        AssertEquals(1, hits.totalHits.value);
        // Iterate through the results:
        for (int i = 0; i < hits.scoreDocs.Length; i++)
        {
            int docID = hits.scoreDocs[i].doc;
            Lucene.Document.Document hitDoc = storedFields.Document(docID);
            AssertEquals(text, hitDoc["fieldname"]);
            if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
                throw new InvalidOperationException("ireader.Leaves().Count==1");
            NumericDocValues dv = ireader.Leaves()[0].Reader().GetNumericDocValues("dv");
            AssertEquals(docID, dv.Advance(docID));
            AssertEquals(FloatUtils.FloatToRawIntBits(5.7F), dv.LongValue());
        }

        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestTwoNumbers()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        string longTerm = "longtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongterm";
        string text = "This is the text to be indexed. " + longTerm;
        doc.Add(NewTextField("fieldname", text, Field.Store.YES));
        doc.Add(new NumericDocValuesField("dv1", 5));
        doc.Add(new NumericDocValuesField("dv2", 17));
        iwriter.AddDocument(doc);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        IndexSearcher isearcher = new IndexSearcher(ireader);
        StoredFields storedFields = isearcher.StoredFields();
        AssertEquals(1, isearcher.Count(new TermQuery(new Term("fieldname", longTerm))));
        Query query = new TermQuery(new Term("fieldname", "text"));
        TopDocs hits = isearcher.Search(query, 1);
        AssertEquals(1, hits.totalHits.value);
        // Iterate through the results:
        for (int i = 0; i < hits.scoreDocs.Length; i++)
        {
            int docID = hits.scoreDocs[i].doc;
            Lucene.Document.Document hitDoc = storedFields.Document(docID);
            AssertEquals(text, hitDoc["fieldname"]);
            if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
                throw new InvalidOperationException("ireader.Leaves().Count==1");
            NumericDocValues dv = ireader.Leaves()[0].Reader().GetNumericDocValues("dv1");
            AssertEquals(docID, dv.Advance(docID));
            AssertEquals(5, dv.LongValue());
            dv = ireader.Leaves()[0].Reader().GetNumericDocValues("dv2");
            AssertEquals(docID, dv.Advance(docID));
            AssertEquals(17, dv.LongValue());
        }

        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestTwoBinaryValues()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        string longTerm = "longtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongterm";
        string text = "This is the text to be indexed. " + longTerm;
        doc.Add(NewTextField("fieldname", text, Field.Store.YES));
        doc.Add(new BinaryDocValuesField("dv1", NewBytesRef(longTerm)));
        doc.Add(new BinaryDocValuesField("dv2", NewBytesRef(text)));
        iwriter.AddDocument(doc);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        IndexSearcher isearcher = new IndexSearcher(ireader);
        StoredFields storedFields = isearcher.StoredFields();
        AssertEquals(1, isearcher.Count(new TermQuery(new Term("fieldname", longTerm))));
        Query query = new TermQuery(new Term("fieldname", "text"));
        TopDocs hits = isearcher.Search(query, 1);
        AssertEquals(1, hits.totalHits.value);
        // Iterate through the results:
        for (int i = 0; i < hits.scoreDocs.Length; i++)
        {
            int hitDocID = hits.scoreDocs[i].doc;
            Lucene.Document.Document hitDoc = storedFields.Document(hitDocID);
            AssertEquals(text, hitDoc["fieldname"]);
            if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
                throw new InvalidOperationException("ireader.Leaves().Count==1");
            BinaryDocValues dv = ireader.Leaves()[0].Reader().GetBinaryDocValues("dv1");
            AssertEquals(hitDocID, dv.Advance(hitDocID));
            BytesRef scratch = dv.BinaryValue();
            AssertEquals(NewBytesRef(longTerm), scratch);
            dv = ireader.Leaves()[0].Reader().GetBinaryDocValues("dv2");
            AssertEquals(hitDocID, dv.Advance(hitDocID));
            scratch = dv.BinaryValue();
            AssertEquals(NewBytesRef(text), scratch);
        }

        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestVariouslyCompressibleBinaryValues()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory);
        int numDocs = 1 + Random().NextInt(100);
        Dictionary<int, BytesRef> writtenValues = new Dictionary<int, BytesRef>();
        // Small vocabulary ranges will be highly compressible
        int vocabRange = 1 + Random().NextInt(byte.MaxValue - 1);
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            // Generate random-sized byte array with random choice of bytes in vocab range
            byte[] value = new byte[500 + Random().NextInt(1024)];
            for (int j = 0; j < value.Length; j++)
            {
                value[j] = (byte)(Random().NextInt(vocabRange));
            }

            BytesRef bytesRef = NewBytesRef(value);
            writtenValues.Put(i, bytesRef);
            doc.Add(NewTextField("id", Convert.ToString(i), Field.Store.YES));
            doc.Add(new BinaryDocValuesField("dv1", bytesRef));
            iwriter.AddDocument(doc);
        }

        iwriter.ForceMerge(1);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        IndexSearcher isearcher = new IndexSearcher(ireader);
        StoredFields storedFields = isearcher.StoredFields();
        for (int i = 0; i < numDocs; i++)
        {
            string id = Convert.ToString(i);
            Query query = new TermQuery(new Term("id", id));
            TopDocs hits = isearcher.Search(query, 1);
            AssertEquals(1, hits.totalHits.value);
            // Iterate through the results:
            int hitDocID = hits.scoreDocs[0].doc;
            Lucene.Document.Document hitDoc = storedFields.Document(hitDocID);
            AssertEquals(id, hitDoc["id"]);
            if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
                throw new InvalidOperationException("ireader.Leaves().Count==1");
            BinaryDocValues dv = ireader.Leaves()[0].Reader().GetBinaryDocValues("dv1");
            AssertEquals(hitDocID, dv.Advance(hitDocID));
            BytesRef scratch = dv.BinaryValue();
            AssertEquals(writtenValues[i], scratch);
        }

        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestTwoFieldsMixed()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        string longTerm = "longtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongterm";
        string text = "This is the text to be indexed. " + longTerm;
        doc.Add(NewTextField("fieldname", text, Field.Store.YES));
        doc.Add(new NumericDocValuesField("dv1", 5));
        doc.Add(new BinaryDocValuesField("dv2", NewBytesRef("hello world")));
        iwriter.AddDocument(doc);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        IndexSearcher isearcher = new IndexSearcher(ireader);
        StoredFields storedFields = isearcher.StoredFields();
        AssertEquals(1, isearcher.Count(new TermQuery(new Term("fieldname", longTerm))));
        Query query = new TermQuery(new Term("fieldname", "text"));
        TopDocs hits = isearcher.Search(query, 1);
        AssertEquals(1, hits.totalHits.value);
        // Iterate through the results:
        for (int i = 0; i < hits.scoreDocs.Length; i++)
        {
            int docID = hits.scoreDocs[i].doc;
            Lucene.Document.Document hitDoc = storedFields.Document(docID);
            AssertEquals(text, hitDoc["fieldname"]);
            if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
                throw new InvalidOperationException("ireader.Leaves().Count==1");
            NumericDocValues dv = ireader.Leaves()[0].Reader().GetNumericDocValues("dv1");
            AssertEquals(docID, dv.Advance(docID));
            AssertEquals(5, dv.LongValue());
            BinaryDocValues dv2 = ireader.Leaves()[0].Reader().GetBinaryDocValues("dv2");
            AssertEquals(docID, dv2.Advance(docID));
            AssertEquals(NewBytesRef("hello world"), dv2.BinaryValue());
        }

        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestThreeFieldsMixed()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        string longTerm = "longtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongterm";
        string text = "This is the text to be indexed. " + longTerm;
        doc.Add(NewTextField("fieldname", text, Field.Store.YES));
        doc.Add(new SortedDocValuesField("dv1", NewBytesRef("hello hello")));
        doc.Add(new NumericDocValuesField("dv2", 5));
        doc.Add(new BinaryDocValuesField("dv3", NewBytesRef("hello world")));
        iwriter.AddDocument(doc);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        IndexSearcher isearcher = new IndexSearcher(ireader);
        AssertEquals(1, isearcher.Count(new TermQuery(new Term("fieldname", longTerm))));
        Query query = new TermQuery(new Term("fieldname", "text"));
        TopDocs hits = isearcher.Search(query, 1);
        StoredFields storedFields = isearcher.StoredFields();
        AssertEquals(1, hits.totalHits.value);
        // Iterate through the results:
        for (int i = 0; i < hits.scoreDocs.Length; i++)
        {
            int docID = hits.scoreDocs[i].doc;
            Lucene.Document.Document hitDoc = storedFields.Document(docID);
            AssertEquals(text, hitDoc["fieldname"]);
            if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
                throw new InvalidOperationException("ireader.Leaves().Count==1");
            SortedDocValues dv = ireader.Leaves()[0].Reader().GetSortedDocValues("dv1");
            AssertEquals(docID, dv.Advance(docID));
            int ord = dv.OrdValue();
            BytesRef scratch = dv.LookupOrd(ord);
            AssertEquals(NewBytesRef("hello hello"), scratch);
            NumericDocValues dv2 = ireader.Leaves()[0].Reader().GetNumericDocValues("dv2");
            AssertEquals(docID, dv2.Advance(docID));
            AssertEquals(5, dv2.LongValue());
            BinaryDocValues dv3 = ireader.Leaves()[0].Reader().GetBinaryDocValues("dv3");
            AssertEquals(docID, dv3.Advance(docID));
            AssertEquals(NewBytesRef("hello world"), dv3.BinaryValue());
        }

        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestThreeFieldsMixed2()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        string longTerm = "longtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongterm";
        string text = "This is the text to be indexed. " + longTerm;
        doc.Add(NewTextField("fieldname", text, Field.Store.YES));
        doc.Add(new BinaryDocValuesField("dv1", NewBytesRef("hello world")));
        doc.Add(new SortedDocValuesField("dv2", NewBytesRef("hello hello")));
        doc.Add(new NumericDocValuesField("dv3", 5));
        iwriter.AddDocument(doc);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        IndexSearcher isearcher = new IndexSearcher(ireader);
        StoredFields storedFields = isearcher.StoredFields();
        AssertEquals(1, isearcher.Count(new TermQuery(new Term("fieldname", longTerm))));
        Query query = new TermQuery(new Term("fieldname", "text"));
        TopDocs hits = isearcher.Search(query, 1);
        AssertEquals(1, hits.totalHits.value);
        BytesRef scratch;
        // Iterate through the results:
        for (int i = 0; i < hits.scoreDocs.Length; i++)
        {
            int docID = hits.scoreDocs[i].doc;
            Lucene.Document.Document hitDoc = storedFields.Document(docID);
            AssertEquals(text, hitDoc["fieldname"]);
            if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
                throw new InvalidOperationException("ireader.Leaves().Count==1");
            SortedDocValues dv = ireader.Leaves()[0].Reader().GetSortedDocValues("dv2");
            AssertEquals(docID, dv.Advance(docID));
            int ord = dv.OrdValue();
            scratch = dv.LookupOrd(ord);
            AssertEquals(NewBytesRef("hello hello"), scratch);
            NumericDocValues dv2 = ireader.Leaves()[0].Reader().GetNumericDocValues("dv3");
            AssertEquals(docID, dv2.Advance(docID));
            AssertEquals(5, dv2.LongValue());
            BinaryDocValues dv3 = ireader.Leaves()[0].Reader().GetBinaryDocValues("dv1");
            AssertEquals(docID, dv3.Advance(docID));
            AssertEquals(NewBytesRef("hello world"), dv3.BinaryValue());
        }

        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestTwoDocumentsNumeric()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv", 1));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv", 2));
        iwriter.AddDocument(doc);
        iwriter.ForceMerge(1);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
            throw new InvalidOperationException("ireader.Leaves().Count==1");
        NumericDocValues dv = ireader.Leaves()[0].Reader().GetNumericDocValues("dv");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(1, dv.LongValue());
        AssertEquals(1, dv.NextDoc());
        AssertEquals(2, dv.LongValue());
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestTwoDocumentsMerged()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewField("id", "0", StringField.TYPE_STORED));
        doc.Add(new NumericDocValuesField("dv", -10));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        doc = new Lucene.Document.Document();
        doc.Add(NewField("id", "1", StringField.TYPE_STORED));
        doc.Add(new NumericDocValuesField("dv", 99));
        iwriter.AddDocument(doc);
        iwriter.ForceMerge(1);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
            throw new InvalidOperationException("ireader.Leaves().Count==1");
        NumericDocValues dv = ireader.Leaves()[0].Reader().GetNumericDocValues("dv");
        StoredFields storedFields = ireader.Leaves()[0].Reader().StoredFields();
        for (int i = 0; i < 2; i++)
        {
            Lucene.Document.Document doc2 = storedFields.Document(i);
            long expected;
            if (doc2["id"].Equals("0"))
            {
                expected = -10;
            }
            else
            {
                expected = 99;
            }

            AssertEquals(i, dv.NextDoc());
            AssertEquals(expected, dv.LongValue());
        }

        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestBigNumericRange()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv", long.MinValue));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv", long.MaxValue));
        iwriter.AddDocument(doc);
        iwriter.ForceMerge(1);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
            throw new InvalidOperationException("ireader.Leaves().Count==1");
        NumericDocValues dv = ireader.Leaves()[0].Reader().GetNumericDocValues("dv");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(long.MinValue, dv.LongValue());
        AssertEquals(1, dv.NextDoc());
        AssertEquals(long.MaxValue, dv.LongValue());
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestBigNumericRange2()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv", -8841491950446638677L));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new NumericDocValuesField("dv", 9062230939892376225L));
        iwriter.AddDocument(doc);
        iwriter.ForceMerge(1);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
            throw new InvalidOperationException("ireader.Leaves().Count==1");
        NumericDocValues dv = ireader.Leaves()[0].Reader().GetNumericDocValues("dv");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(-8841491950446638677L, dv.LongValue());
        AssertEquals(1, dv.NextDoc());
        AssertEquals(9062230939892376225L, dv.LongValue());
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestBytes()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        string longTerm = "longtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongterm";
        string text = "This is the text to be indexed. " + longTerm;
        doc.Add(NewTextField("fieldname", text, Field.Store.YES));
        doc.Add(new BinaryDocValuesField("dv", NewBytesRef("hello world")));
        iwriter.AddDocument(doc);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        IndexSearcher isearcher = new IndexSearcher(ireader);
        StoredFields storedFields = isearcher.StoredFields();
        AssertEquals(1, isearcher.Count(new TermQuery(new Term("fieldname", longTerm))));
        Query query = new TermQuery(new Term("fieldname", "text"));
        TopDocs hits = isearcher.Search(query, 1);
        AssertEquals(1, hits.totalHits.value);
        // Iterate through the results:
        for (int i = 0; i < hits.scoreDocs.Length; i++)
        {
            int hitDocID = hits.scoreDocs[i].doc;
            Lucene.Document.Document hitDoc = storedFields.Document(hitDocID);
            AssertEquals(text, hitDoc["fieldname"]);
            if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
                throw new InvalidOperationException("ireader.Leaves().Count==1");
            BinaryDocValues dv = ireader.Leaves()[0].Reader().GetBinaryDocValues("dv");
            AssertEquals(hitDocID, dv.Advance(hitDocID));
            AssertEquals(NewBytesRef("hello world"), dv.BinaryValue());
        }

        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestBytesTwoDocumentsMerged()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewField("id", "0", StringField.TYPE_STORED));
        doc.Add(new BinaryDocValuesField("dv", NewBytesRef("hello world 1")));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        doc = new Lucene.Document.Document();
        doc.Add(NewField("id", "1", StringField.TYPE_STORED));
        doc.Add(new BinaryDocValuesField("dv", NewBytesRef("hello 2")));
        iwriter.AddDocument(doc);
        iwriter.ForceMerge(1);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
            throw new InvalidOperationException("ireader.Leaves().Count==1");
        BinaryDocValues dv = ireader.Leaves()[0].Reader().GetBinaryDocValues("dv");
        StoredFields storedFields = ireader.Leaves()[0].Reader().StoredFields();
        for (int i = 0; i < 2; i++)
        {
            Lucene.Document.Document doc2 = storedFields.Document(i);
            string expected;
            if (doc2["id"].Equals("0"))
            {
                expected = "hello world 1";
            }
            else
            {
                expected = "hello 2";
            }

            AssertEquals(i, dv.NextDoc());
            AssertEquals(expected, dv.BinaryValue().Utf8ToString());
        }

        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestBytesMergeAwayAllValues()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.NO));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(new BinaryDocValuesField("field", NewBytesRef("hi")));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        BinaryDocValues dv = GetOnlyLeafReader(ireader).GetBinaryDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedBytes()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        string longTerm = "longtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongtermlongterm";
        string text = "This is the text to be indexed. " + longTerm;
        doc.Add(NewTextField("fieldname", text, Field.Store.YES));
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("hello world")));
        iwriter.AddDocument(doc);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        IndexSearcher isearcher = new IndexSearcher(ireader);
        AssertEquals(1, isearcher.Count(new TermQuery(new Term("fieldname", longTerm))));
        Query query = new TermQuery(new Term("fieldname", "text"));
        TopDocs hits = isearcher.Search(query, 1);
        AssertEquals(1, hits.totalHits.value);
        BytesRef scratch;
        // Iterate through the results:
        StoredFields storedFields = isearcher.StoredFields();
        for (int i = 0; i < hits.scoreDocs.Length; i++)
        {
            int docID = hits.scoreDocs[i].doc;
            Lucene.Document.Document hitDoc = storedFields.Document(docID);
            AssertEquals(text, hitDoc["fieldname"]);
            if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
                throw new InvalidOperationException("ireader.Leaves().Count==1");
            SortedDocValues dv = ireader.Leaves()[0].Reader().GetSortedDocValues("dv");
            AssertEquals(docID, dv.Advance(docID));
            scratch = dv.LookupOrd(dv.OrdValue());
            AssertEquals(NewBytesRef("hello world"), scratch);
        }

        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedBytesTwoDocuments()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("hello world 1")));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("hello world 2")));
        iwriter.AddDocument(doc);
        iwriter.ForceMerge(1);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
            throw new InvalidOperationException("ireader.Leaves().Count==1");
        SortedDocValues dv = ireader.Leaves()[0].Reader().GetSortedDocValues("dv");
        BytesRef scratch;
        AssertEquals(0, dv.NextDoc());
        scratch = dv.LookupOrd(dv.OrdValue());
        AssertEquals("hello world 1", scratch.Utf8ToString());
        AssertEquals(1, dv.NextDoc());
        scratch = dv.LookupOrd(dv.OrdValue());
        AssertEquals("hello world 2", scratch.Utf8ToString());
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedBytesThreeDocuments()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("hello world 1")));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("hello world 2")));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("hello world 1")));
        iwriter.AddDocument(doc);
        iwriter.ForceMerge(1);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
            throw new InvalidOperationException("ireader.Leaves().Count==1");
        SortedDocValues dv = ireader.Leaves()[0].Reader().GetSortedDocValues("dv");
        AssertEquals(2, dv.GetValueCount());
        AssertEquals(0, dv.NextDoc());
        AssertEquals(0, dv.OrdValue());
        BytesRef scratch = dv.LookupOrd(0);
        AssertEquals("hello world 1", scratch.Utf8ToString());
        AssertEquals(1, dv.NextDoc());
        AssertEquals(1, dv.OrdValue());
        scratch = dv.LookupOrd(1);
        AssertEquals("hello world 2", scratch.Utf8ToString());
        AssertEquals(2, dv.NextDoc());
        AssertEquals(0, dv.OrdValue());
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedBytesTwoDocumentsMerged()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(NewField("id", "0", StringField.TYPE_STORED));
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("hello world 1")));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        doc = new Lucene.Document.Document();
        doc.Add(NewField("id", "1", StringField.TYPE_STORED));
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("hello world 2")));
        iwriter.AddDocument(doc);
        iwriter.ForceMerge(1);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
            throw new InvalidOperationException("ireader.Leaves().Count==1");
        SortedDocValues dv = ireader.Leaves()[0].Reader().GetSortedDocValues("dv");
        // 2 ords
        AssertEquals(2, dv.GetValueCount());
        AssertEquals(0, dv.NextDoc());
        BytesRef scratch = dv.LookupOrd(dv.OrdValue());
        AssertEquals(NewBytesRef("hello world 1"), scratch);
        scratch = dv.LookupOrd(1);
        AssertEquals(NewBytesRef("hello world 2"), scratch);
        StoredFields storedFields = ireader.Leaves()[0].Reader().StoredFields();
        for (int i = 0; i < 2; i++)
        {
            Lucene.Document.Document doc2 = storedFields.Document(i);
            string expected;
            if (doc2["id"].Equals("0"))
            {
                expected = "hello world 1";
            }
            else
            {
                expected = "hello world 2";
            }

            if (dv.DocID() < i)
            {
                AssertEquals(i, dv.NextDoc());
            }

            scratch = dv.LookupOrd(dv.OrdValue());
            AssertEquals(expected, scratch.Utf8ToString());
        }

        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedMergeAwayAllValues()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.NO));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(new SortedDocValuesField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedDocValues dv = GetOnlyLeafReader(ireader).GetSortedDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        Lucene.Index.TermsEnum termsEnum = dv.TermsEnum();
        AssertFalse(termsEnum.SeekExact(new BytesRef("lucene")));
        AssertEquals(SeekStatus.END, termsEnum.SeekCeil(new BytesRef("lucene")));
        AssertEquals(-1, dv.LookupTerm(new BytesRef("lucene")));
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestBytesWithNewline()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new BinaryDocValuesField("dv", NewBytesRef("hello\nworld\r1")));
        iwriter.AddDocument(doc);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
            throw new InvalidOperationException("ireader.Leaves().Count==1");
        BinaryDocValues dv = ireader.Leaves()[0].Reader().GetBinaryDocValues("dv");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(NewBytesRef("hello\nworld\r1"), dv.BinaryValue());
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestMissingSortedBytes()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("hello world 2")));
        iwriter.AddDocument(doc);
        // 2nd doc missing the DV field
        iwriter.AddDocument(new Lucene.Document.Document());
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
            throw new InvalidOperationException("ireader.Leaves().Count==1");
        SortedDocValues dv = ireader.Leaves()[0].Reader().GetSortedDocValues("dv");
        AssertEquals(0, dv.NextDoc());
        BytesRef scratch = dv.LookupOrd(dv.OrdValue());
        AssertEquals(NewBytesRef("hello world 2"), scratch);
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedTermsEnum()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("field", NewBytesRef("world")));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("field", NewBytesRef("beer")));
        iwriter.AddDocument(doc);
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedDocValues dv = GetOnlyLeafReader(ireader).GetSortedDocValues("field");
        AssertEquals(3, dv.GetValueCount());
        Lucene.Index.TermsEnum termsEnum = dv.TermsEnum();
        // next()
        AssertEquals("beer", termsEnum.Next().Utf8ToString());
        AssertEquals(0, termsEnum.Ord());
        AssertEquals("hello", termsEnum.Next().Utf8ToString());
        AssertEquals(1, termsEnum.Ord());
        AssertEquals("world", termsEnum.Next().Utf8ToString());
        AssertEquals(2, termsEnum.Ord());
        // seekCeil()
        AssertEquals(SeekStatus.NOT_FOUND, termsEnum.SeekCeil(NewBytesRef("ha!")));
        AssertEquals("hello", termsEnum.Term().Utf8ToString());
        AssertEquals(1, termsEnum.Ord());
        AssertEquals(SeekStatus.FOUND, termsEnum.SeekCeil(NewBytesRef("beer")));
        AssertEquals("beer", termsEnum.Term().Utf8ToString());
        AssertEquals(0, termsEnum.Ord());
        AssertEquals(SeekStatus.END, termsEnum.SeekCeil(NewBytesRef("zzz")));
        AssertEquals(SeekStatus.NOT_FOUND, termsEnum.SeekCeil(NewBytesRef("aba")));
        AssertEquals(0, termsEnum.Ord());
        // seekExact()
        AssertTrue(termsEnum.SeekExact(NewBytesRef("beer")));
        AssertEquals("beer", termsEnum.Term().Utf8ToString());
        AssertEquals(0, termsEnum.Ord());
        AssertTrue(termsEnum.SeekExact(NewBytesRef("hello")));
        AssertEquals(Codec.GetDefault().ToString(), "hello", termsEnum.Term().Utf8ToString());
        AssertEquals(1, termsEnum.Ord());
        AssertTrue(termsEnum.SeekExact(NewBytesRef("world")));
        AssertEquals("world", termsEnum.Term().Utf8ToString());
        AssertEquals(2, termsEnum.Ord());
        AssertFalse(termsEnum.SeekExact(NewBytesRef("bogus")));
        // seek(ord)
        termsEnum.SeekExact(0);
        AssertEquals("beer", termsEnum.Term().Utf8ToString());
        AssertEquals(0, termsEnum.Ord());
        termsEnum.SeekExact(1);
        AssertEquals("hello", termsEnum.Term().Utf8ToString());
        AssertEquals(1, termsEnum.Ord());
        termsEnum.SeekExact(2);
        AssertEquals("world", termsEnum.Term().Utf8ToString());
        AssertEquals(2, termsEnum.Ord());
        // NORMAL automaton
        termsEnum = dv.Intersect(new CompiledAutomaton(Operations.Determinize(new RegExp(".*l.*").ToAutomaton(), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT)));
        AssertEquals("hello", termsEnum.Next().Utf8ToString());
        AssertEquals(1, termsEnum.Ord());
        AssertEquals("world", termsEnum.Next().Utf8ToString());
        AssertEquals(2, termsEnum.Ord());
        AssertNull(termsEnum.Next());
        // SINGLE automaton
        termsEnum = dv.Intersect(new CompiledAutomaton(new RegExp("hello").ToAutomaton()));
        AssertEquals("hello", termsEnum.Next().Utf8ToString());
        AssertEquals(1, termsEnum.Ord());
        AssertNull(termsEnum.Next());
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestEmptySortedBytes()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("")));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("")));
        iwriter.AddDocument(doc);
        iwriter.ForceMerge(1);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
            throw new InvalidOperationException("ireader.Leaves().Count==1");
        SortedDocValues dv = ireader.Leaves()[0].Reader().GetSortedDocValues("dv");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(0, dv.OrdValue());
        AssertEquals(1, dv.NextDoc());
        AssertEquals(0, dv.OrdValue());
        BytesRef scratch = dv.LookupOrd(0);
        AssertEquals("", scratch.Utf8ToString());
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestEmptyBytes()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new BinaryDocValuesField("dv", NewBytesRef("")));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new BinaryDocValuesField("dv", NewBytesRef("")));
        iwriter.AddDocument(doc);
        iwriter.ForceMerge(1);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
            throw new InvalidOperationException("ireader.Leaves().Count==1");
        BinaryDocValues dv = ireader.Leaves()[0].Reader().GetBinaryDocValues("dv");
        AssertEquals(0, dv.NextDoc());
        AssertEquals("", dv.BinaryValue().Utf8ToString());
        AssertEquals(1, dv.NextDoc());
        AssertEquals("", dv.BinaryValue().Utf8ToString());
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestVeryLargeButLegalBytes()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        byte[] bytes = new byte[32766];
        Random().NextBytes(bytes);
        BytesRef b = NewBytesRef(bytes);
        doc.Add(new BinaryDocValuesField("dv", b));
        iwriter.AddDocument(doc);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
            throw new InvalidOperationException("ireader.Leaves().Count==1");
        BinaryDocValues dv = ireader.Leaves()[0].Reader().GetBinaryDocValues("dv");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(NewBytesRef(bytes), dv.BinaryValue());
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestVeryLargeButLegalSortedBytes()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        byte[] bytes = new byte[32766];
        Random().NextBytes(bytes);
        BytesRef b = NewBytesRef(bytes);
        doc.Add(new SortedDocValuesField("dv", b));
        iwriter.AddDocument(doc);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
            throw new InvalidOperationException("ireader.Leaves().Count==1");
        SortedDocValues dv = DocValues.GetSorted(ireader.Leaves()[0].Reader(), "dv");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(NewBytesRef(bytes), dv.LookupOrd(dv.OrdValue()));
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestCodecUsesOwnBytes()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new BinaryDocValuesField("dv", NewBytesRef("boo!")));
        iwriter.AddDocument(doc);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
            throw new InvalidOperationException("ireader.Leaves().Count==1");
        BinaryDocValues dv = ireader.Leaves()[0].Reader().GetBinaryDocValues("dv");
        AssertEquals(0, dv.NextDoc());
        AssertEquals("boo!", dv.BinaryValue().Utf8ToString());
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestCodecUsesOwnSortedBytes()
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedDocValuesField("dv", NewBytesRef("boo!")));
        iwriter.AddDocument(doc);
        iwriter.Dispose();
        // Now search the index:
        IndexReader ireader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory)); // read-only=true
        if (Asserts.Enabled && !(ireader.Leaves().Count == 1))
            throw new InvalidOperationException("ireader.Leaves().Count==1");
        SortedDocValues dv = DocValues.GetSorted(ireader.Leaves()[0].Reader(), "dv");
        byte[] mybytes = new byte[20];
        AssertEquals(0, dv.NextDoc());
        AssertEquals("boo!", dv.LookupOrd(dv.OrdValue()).Utf8ToString());
        AssertFalse(dv.LookupOrd(dv.OrdValue()).bytes == mybytes);
        ireader.Dispose();
        directory.Dispose();
    }

    /*
     * Simple test case to show how to use the API
     */
    public virtual void TestDocValuesSimple()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NewLogMergePolicy());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, conf);
        for (int i = 0; i < 5; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new NumericDocValuesField("docId", i));
            doc.Add(new TextField("docId", "" + i, Field.Store.NO));
            writer.AddDocument(doc);
        }

        writer.Commit();
        writer.ForceMerge(1, true);
        writer.Dispose();
        Lucene.Index.DirectoryReader reader = MaybeWrapWithMergingReader(DirectoryReader.Open(dir));
        AssertEquals(1, reader.Leaves().Count);
        IndexSearcher searcher = new IndexSearcher(reader);
        BooleanQuery.Builder query = new BooleanQuery.Builder();
        query.Add(new TermQuery(new Term("docId", "0")), BooleanClause.Occur.SHOULD);
        query.Add(new TermQuery(new Term("docId", "1")), BooleanClause.Occur.SHOULD);
        query.Add(new TermQuery(new Term("docId", "2")), BooleanClause.Occur.SHOULD);
        query.Add(new TermQuery(new Term("docId", "3")), BooleanClause.Occur.SHOULD);
        query.Add(new TermQuery(new Term("docId", "4")), BooleanClause.Occur.SHOULD);
        TopDocs search = searcher.Search(query.Build(), 10);
        AssertEquals(5, search.totalHits.value);
        ScoreDoc[] scoreDocs = search.scoreDocs;
        NumericDocValues docValues = GetOnlyLeafReader(reader).GetNumericDocValues("docId");
        for (int i = 0; i < scoreDocs.Length; i++)
        {
            AssertEquals(i, scoreDocs[i].doc);
            AssertEquals(i, docValues.Advance(i));
            AssertEquals(i, docValues.LongValue());
        }

        reader.Dispose();
        dir.Dispose();
    }

    public virtual void TestRandomSortedBytes()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig cfg = NewIndexWriterConfig(new MockAnalyzer(Random()));
        RandomIndexWriter w = new RandomIndexWriter(Random(), dir, cfg);
        int numDocs = AtLeast(100);
        BytesRefHash hash = new BytesRefHash();
        Dictionary<string, string> docToString = new Dictionary<string, string>();
        int maxLength = TestUtil.NextInt(Random(), 1, 50);
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("id", "" + i, Field.Store.YES));
            string @string = TestUtil.RandomRealisticUnicodeString(Random(), 1, maxLength);
            BytesRef br = NewBytesRef(@string);
            doc.Add(new SortedDocValuesField("field", br));
            hash.Add(br);
            docToString.Put("" + i, @string);
            w.AddDocument(doc);
        }

        if (Rarely())
        {
            w.Commit();
        }

        int numDocsNoValue = AtLeast(10);
        for (int i = 0; i < numDocsNoValue; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(NewTextField("id", "noValue", Field.Store.YES));
            w.AddDocument(doc);
        }

        if (Rarely())
        {
            w.Commit();
        }

        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            string id = "" + (i + numDocs);
            doc.Add(NewTextField("id", id, Field.Store.YES));
            string @string = TestUtil.RandomRealisticUnicodeString(Random(), 1, maxLength);
            BytesRef br = NewBytesRef(@string);
            hash.Add(br);
            docToString.Put(id, @string);
            doc.Add(new SortedDocValuesField("field", br));
            w.AddDocument(doc);
        }

        w.Commit();
        IndexReader reader = w.GetReader();
        SortedDocValues docValues = MultiDocValues.GetSortedValues(reader, "field");
        int[] sort = hash.Sort();
        BytesRef expected = NewBytesRef();
        AssertEquals(hash.Size(), docValues.GetValueCount());
        for (int i = 0; i < hash.Size(); i++)
        {
            hash.Get(sort[i], expected);
            BytesRef actual = docValues.LookupOrd(i);
            AssertEquals(expected.Utf8ToString(), actual.Utf8ToString());
            int ord = docValues.LookupTerm(expected);
            AssertEquals(i, ord);
        }

        IEnumerable<KeyValuePair<string, string>> entrySet = docToString.EntrySet();
        foreach (KeyValuePair<string, string> entry in entrySet)
        {
            // pk lookup
            PostingsEnum termPostingsEnum = TestUtil.Docs(Random(), reader, "id", NewBytesRef(entry.GetKey()), null, 0);
            int docId = termPostingsEnum.NextDoc();
            expected = NewBytesRef(entry.GetValue());
            docValues = MultiDocValues.GetSortedValues(reader, "field");
            AssertEquals(docId, docValues.Advance(docId));
            BytesRef actual = docValues.LookupOrd(docValues.OrdValue());
            AssertEquals(expected, actual);
        }

        reader.Dispose();
        w.Dispose();
        dir.Dispose();
    }

    private void DoTestNumericsVsStoredFields(double density, LongSupplier longs)
    {
        DoTestNumericsVsStoredFields(density, longs, 256);
    }

    private void DoTestNumericsVsStoredFields(double density, LongSupplier longs, int minDocs)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field idField = new StringField("id", "", Field.Store.NO);
        Lucene.Document.Field storedField = NewStringField("stored", "", Field.Store.YES);
        Lucene.Document.Field dvField = new NumericDocValuesField("dv", 0);
        doc.Add(idField);
        doc.Add(storedField);
        doc.Add(dvField);
        // index some docs
        int numDocs = AtLeast((int)((minDocs * 1.172)));
        // numDocs should be always > 256 so that in case of a codec that optimizes
        // for numbers of values <= 256, all storage layouts are tested
        if (Asserts.Enabled && !(numDocs > 256))
            throw new InvalidOperationException("numDocs>256");
        for (int i = 0; i < numDocs; i++)
        {
            if (Random().NextDouble() > density)
            {
                writer.AddDocument(new Lucene.Document.Document());
                continue;
            }

            idField.SetStringValue(Convert.ToString(i));
            long value = longs();
            storedField.SetStringValue(Convert.ToString(value));
            dvField.SetLongValue(value);
            writer.AddDocument(doc);
            if (Random().NextInt(31) == 0)
            {
                writer.Commit();
            }
        }

        // delete some docs
        int numDeletions = Random().NextInt(numDocs / 10);
        for (int i = 0; i < numDeletions; i++)
        {
            int id = Random().NextInt(numDocs);
            writer.DeleteDocuments(new Term("id", Convert.ToString(id)));
        }

        // merge some segments and ensure that at least one of them has more than
        // max(256, minDocs) values
        writer.ForceMerge(numDocs / Math.Max(256, minDocs));
        writer.Dispose();
        // compare
        AssertDVIterate(dir);
        dir.Dispose();
    }

    // Asserts equality of stored value vs. DocValue by iterating DocValues one at a time
    protected virtual void AssertDVIterate(Lucene.Store.Directory dir)
    {
        Lucene.Index.DirectoryReader ir = MaybeWrapWithMergingReader(DirectoryReader.Open(dir));
        TestUtil.CheckReader(ir);
        foreach (LeafReaderContext context in ir.Leaves())
        {
            LeafReader r = context.Reader();
            NumericDocValues docValues = DocValues.GetNumeric(r, "dv");
            docValues.NextDoc();
            StoredFields storedFields = r.StoredFields();
            for (int i = 0; i < r.MaxDoc(); i++)
            {
                string storedValue = storedFields.Document(i)["stored"];
                if (storedValue == null)
                {
                    AssertTrue(docValues.DocID() > i);
                }
                else
                {
                    AssertEquals(i, docValues.DocID());
                    AssertEquals(long.Parse(storedValue), docValues.LongValue());
                    docValues.NextDoc();
                }
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docValues.DocID());
        }

        ir.Dispose();
    }

    protected virtual void CompareStoredFieldWithSortedNumericsDV(Lucene.Index.DirectoryReader directoryReader, string storedField, string dvField)
    {
        foreach (LeafReaderContext leaf in directoryReader.Leaves())
        {
            LeafReader reader = leaf.Reader();
            StoredFields storedFields = reader.StoredFields();
            SortedNumericDocValues docValues = reader.GetSortedNumericDocValues(dvField);
            if (docValues == null)
            {
                // no stored values at all
                for (int doc = 0; doc < reader.MaxDoc(); doc++)
                {
                    AssertArrayEquals(new string[0], storedFields.Document(doc).GetValues(storedField));
                }

                continue;
            }

            for (int doc = 0; doc < reader.MaxDoc(); doc++)
            {
                string[] storedValues = storedFields.Document(doc).GetValues(storedField);
                if (storedValues.Length == 0)
                {
                    AssertFalse(docValues.AdvanceExact(doc));
                    continue;
                }

                switch (Random().NextInt(3))
                {
                    case 0:
                        AssertEquals(doc, docValues.NextDoc());
                        break;
                    case 1:
                        AssertEquals(doc, docValues.Advance(doc));
                        break;
                    default:
                        AssertTrue(docValues.AdvanceExact(doc));
                        break;
                }

                AssertEquals(doc, docValues.DocID());
                int repeats = 1 + Random().NextInt(3);
                for (int r = 0; r < repeats; r++)
                {
                    if (r > 0 || Random().NextBoolean())
                    {
                        AssertTrue(docValues.AdvanceExact(doc));
                    }

                    AssertEquals(storedValues.Length, docValues.DocValueCount());
                    for (int v = 0; v < docValues.DocValueCount(); v++)
                    {
                        AssertEquals(storedValues[v], Convert.ToString(docValues.NextValue()));
                    }
                }
            }

            // jump with advanceExact
            int iters = 1 + Random().NextInt(3);
            for (int i = 0; i < iters; i++)
            {
                docValues = reader.GetSortedNumericDocValues(dvField);
                for (int doc = Random().NextInt(leaf.Reader().MaxDoc()); doc < reader.MaxDoc(); doc++)
                {
                    string[] storedValues = storedFields.Document(doc).GetValues(storedField);
                    if (docValues.AdvanceExact(doc))
                    {
                        AssertEquals(doc, docValues.DocID());
                        int repeats = 1 + Random().NextInt(3);
                        for (int r = 0; r < repeats; r++)
                        {
                            if (r > 0 || Random().NextBoolean())
                            {
                                AssertTrue(docValues.AdvanceExact(doc));
                            }

                            AssertEquals(storedValues.Length, docValues.DocValueCount());
                            for (int v = 0; v < docValues.DocValueCount(); v++)
                            {
                                AssertEquals(storedValues[v], Convert.ToString(docValues.NextValue()));
                            }
                        }
                    }
                    else
                    {
                        AssertArrayEquals(new string[0], storedValues);
                    }

                    // skip some docs
                    doc += Random().NextInt(5);
                }
            }

            // jump with advance
            for (int i = 0; i < iters; i++)
            {
                docValues = reader.GetSortedNumericDocValues(dvField);
                int doc = Random().NextInt(leaf.Reader().MaxDoc());
                while (doc != NO_MORE_DOCS)
                {
                    int nextDoc = docValues.Advance(doc);
                    // no stored fields in between
                    for (int d = doc; d < (nextDoc == NO_MORE_DOCS ? reader.MaxDoc() : nextDoc); d++)
                    {
                        string[] storedValues = storedFields.Document(d).GetValues(storedField);
                        AssertArrayEquals(new string[0], storedValues);
                    }

                    doc = nextDoc;
                    if (doc != NO_MORE_DOCS)
                    {
                        string[] storedValues = storedFields.Document(doc).GetValues(storedField);
                        int repeats = 1 + Random().NextInt(3);
                        for (int r = 0; r < repeats; r++)
                        {
                            if (r > 0 || Random().NextBoolean())
                            {
                                AssertTrue(docValues.AdvanceExact(doc));
                            }

                            AssertEquals(storedValues.Length, docValues.DocValueCount());
                            for (int v = 0; v < docValues.DocValueCount(); v++)
                            {
                                AssertEquals(storedValues[v], Convert.ToString(docValues.NextValue()));
                            }
                        }

                        doc = nextDoc + 1;
                        // skip some docs
                        doc += Random().NextInt(5);
                    }
                }
            }
        }
    }

    private void DoTestSortedNumericsVsStoredFields(LongSupplier counts, LongSupplier values)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, conf);
        // index some docs
        int numDocs = AtLeast(300);
        // numDocs should be always > 256 so that in case of a codec that optimizes
        // for numbers of values <= 256, all storage layouts are tested
        if (Asserts.Enabled && !(numDocs > 256))
            throw new InvalidOperationException("numDocs>256");
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("id", Convert.ToString(i), Field.Store.NO));
            int valueCount = (int)(counts());
            long[] valueArray = new long[valueCount];
            for (int j = 0; j < valueCount; j++)
            {
                long value = values();
                valueArray[j] = value;
                doc.Add(new SortedNumericDocValuesField("dv", value));
            }

            DummyArrays.Sort(valueArray);
            for (int j = 0; j < valueCount; j++)
            {
                doc.Add(new StoredField("stored", Convert.ToString(valueArray[j])));
            }

            writer.AddDocument(doc);
            if (Random().NextInt(31) == 0)
            {
                writer.Commit();
            }
        }

        // delete some docs
        int numDeletions = Random().NextInt(numDocs / 10);
        for (int i = 0; i < numDeletions; i++)
        {
            int id = Random().NextInt(numDocs);
            writer.DeleteDocuments(new Term("id", Convert.ToString(id)));
        }

        writer.Commit();
        using (Lucene.Index.DirectoryReader reader = MaybeWrapWithMergingReader(DirectoryReader.Open(dir)))
        {
            TestUtil.CheckReader(reader);
            CompareStoredFieldWithSortedNumericsDV(reader, "stored", "dv");
        }

        // merge some segments and ensure that at least one of them has more than
        // 256 values
        writer.ForceMerge(numDocs / 256);
        using (Lucene.Index.DirectoryReader reader = MaybeWrapWithMergingReader(DirectoryReader.Open(dir)))
        {
            TestUtil.CheckReader(reader);
            CompareStoredFieldWithSortedNumericsDV(reader, "stored", "dv");
        }

        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestBooleanNumericsVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestNumericsVsStoredFields(1, (() => Random().NextInt(2)));
        }
    }

    public virtual void TestSparseBooleanNumericsVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestNumericsVsStoredFields(Random().NextDouble(), (() => Random().NextInt(2)));
        }
    }

    public virtual void TestByteNumericsVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestNumericsVsStoredFields(1, (() => TestUtil.NextInt(Random(), byte.MinValue, byte.MaxValue)));
        }
    }

    public virtual void TestSparseByteNumericsVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestNumericsVsStoredFields(Random().NextDouble(), (() => TestUtil.NextInt(Random(), byte.MinValue, byte.MaxValue)));
        }
    }

    public virtual void TestShortNumericsVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestNumericsVsStoredFields(1, (() => TestUtil.NextInt(Random(), short.MinValue, short.MaxValue)));
        }
    }

    public virtual void TestSparseShortNumericsVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestNumericsVsStoredFields(Random().NextDouble(), (() => TestUtil.NextInt(Random(), short.MinValue, short.MaxValue)));
        }
    }

    public virtual void TestIntNumericsVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestNumericsVsStoredFields(1, () => Random().NextInt());
        }
    }

    public virtual void TestSparseIntNumericsVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestNumericsVsStoredFields(Random().NextDouble(), () => Random().NextInt());
        }
    }

    public virtual void TestLongNumericsVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestNumericsVsStoredFields(1, RandomLongValues.Random(Random()).NextValue);
        }
    }

    public virtual void TestSparseLongNumericsVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestNumericsVsStoredFields(Random().NextDouble(), RandomLongValues.Random(Random()).NextValue);
        }
    }

    private void DoTestBinaryVsStoredFields(double density, Func<byte[]> bytes)
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field idField = new StringField("id", "", Field.Store.NO);
        Lucene.Document.Field storedField = new StoredField("stored", new byte[0]);
        Lucene.Document.Field dvField = new BinaryDocValuesField("dv", NewBytesRef());
        doc.Add(idField);
        doc.Add(storedField);
        doc.Add(dvField);
        // index some docs
        int numDocs = AtLeast(300);
        for (int i = 0; i < numDocs; i++)
        {
            if (Random().NextDouble() > density)
            {
                writer.AddDocument(new Lucene.Document.Document());
                continue;
            }

            idField.SetStringValue(Convert.ToString(i));
            byte[] buffer = bytes.Get();
            storedField.SetBytesValue(buffer);
            dvField.SetBytesValue(buffer);
            writer.AddDocument(doc);
            if (Random().NextInt(31) == 0)
            {
                writer.Commit();
            }
        }

        // delete some docs
        int numDeletions = Random().NextInt(numDocs / 10);
        for (int i = 0; i < numDeletions; i++)
        {
            int id = Random().NextInt(numDocs);
            writer.DeleteDocuments(new Term("id", Convert.ToString(id)));
        }

        // compare
        Lucene.Index.DirectoryReader ir = writer.GetReader();
        TestUtil.CheckReader(ir);
        foreach (LeafReaderContext context in ir.Leaves())
        {
            LeafReader r = context.Reader();
            StoredFields storedFields = r.StoredFields();
            BinaryDocValues docValues = DocValues.GetBinary(r, "dv");
            docValues.NextDoc();
            for (int i = 0; i < r.MaxDoc(); i++)
            {
                BytesRef binaryValue = storedFields.Document(i).GetBinaryValue("stored");
                if (binaryValue == null)
                {
                    AssertTrue(docValues.DocID() > i);
                }
                else
                {
                    AssertEquals(i, docValues.DocID());
                    AssertEquals(binaryValue, docValues.BinaryValue());
                    docValues.NextDoc();
                }
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docValues.DocID());
        }

        ir.Dispose();
        // compare again
        writer.ForceMerge(1);
        ir = writer.GetReader();
        TestUtil.CheckReader(ir);
        foreach (LeafReaderContext context in ir.Leaves())
        {
            LeafReader r = context.Reader();
            StoredFields storedFields = r.StoredFields();
            BinaryDocValues docValues = DocValues.GetBinary(r, "dv");
            docValues.NextDoc();
            for (int i = 0; i < r.MaxDoc(); i++)
            {
                BytesRef binaryValue = storedFields.Document(i).GetBinaryValue("stored");
                if (binaryValue == null)
                {
                    AssertTrue(docValues.DocID() > i);
                }
                else
                {
                    AssertEquals(i, docValues.DocID());
                    AssertEquals(binaryValue, docValues.BinaryValue());
                    docValues.NextDoc();
                }
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docValues.DocID());
        }

        ir.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestBinaryFixedLengthVsStoredFields()
    {
        DoTestBinaryFixedLengthVsStoredFields(1);
    }

    public virtual void TestSparseBinaryFixedLengthVsStoredFields()
    {
        DoTestBinaryFixedLengthVsStoredFields(Random().NextDouble());
    }

    private void DoTestBinaryFixedLengthVsStoredFields(double density)
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            int fixedLength = TestUtil.NextInt(Random(), 0, 10);
            DoTestBinaryVsStoredFields(density, (() =>
            {
                byte[] buffer = new byte[fixedLength];
                Random().NextBytes(buffer);
                return buffer;
            }));
        }
    }

    public virtual void TestBinaryVariableLengthVsStoredFields()
    {
        DoTestBinaryVariableLengthVsStoredFields(1);
    }

    public virtual void TestSparseBinaryVariableLengthVsStoredFields()
    {
        DoTestBinaryVariableLengthVsStoredFields(Random().NextDouble());
    }

    public virtual void DoTestBinaryVariableLengthVsStoredFields(double density)
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestBinaryVsStoredFields(density, (() =>
            {
                int length = Random().NextInt(10);
                byte[] buffer = new byte[length];
                Random().NextBytes(buffer);
                return buffer;
            }));
        }
    }

    protected virtual void DoTestSortedVsStoredFields(int numDocs, double density, Func<byte[]> bytes)
    {
        Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir("dvduel"));
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field idField = new StringField("id", "", Field.Store.NO);
        Lucene.Document.Field storedField = new StoredField("stored", new byte[0]);
        Lucene.Document.Field dvField = new SortedDocValuesField("dv", NewBytesRef());
        doc.Add(idField);
        doc.Add(storedField);
        doc.Add(dvField);
        // index some docs
        for (int i = 0; i < numDocs; i++)
        {
            if (Random().NextDouble() > density)
            {
                writer.AddDocument(new Lucene.Document.Document());
                continue;
            }

            idField.SetStringValue(Convert.ToString(i));
            byte[] buffer = bytes.Get();
            storedField.SetBytesValue(buffer);
            dvField.SetBytesValue(buffer);
            writer.AddDocument(doc);
            if (Random().NextInt(31) == 0)
            {
                writer.Commit();
            }
        }

        // delete some docs
        int numDeletions = Random().NextInt(numDocs / 10);
        for (int i = 0; i < numDeletions; i++)
        {
            int id = Random().NextInt(numDocs);
            writer.DeleteDocuments(new Term("id", Convert.ToString(id)));
        }

        // compare
        Lucene.Index.DirectoryReader ir = writer.GetReader();
        TestUtil.CheckReader(ir);
        foreach (LeafReaderContext context in ir.Leaves())
        {
            LeafReader r = context.Reader();
            StoredFields storedFields = r.StoredFields();
            SortedDocValues docValues = DocValues.GetSorted(r, "dv");
            docValues.NextDoc();
            for (int i = 0; i < r.MaxDoc(); i++)
            {
                BytesRef binaryValue = storedFields.Document(i).GetBinaryValue("stored");
                if (binaryValue == null)
                {
                    AssertTrue(docValues.DocID() > i);
                }
                else
                {
                    AssertEquals(i, docValues.DocID());
                    AssertEquals(binaryValue, docValues.LookupOrd(docValues.OrdValue()));
                    docValues.NextDoc();
                }
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docValues.DocID());
        }

        ir.Dispose();
        writer.ForceMerge(1);
        // compare again
        ir = writer.GetReader();
        TestUtil.CheckReader(ir);
        foreach (LeafReaderContext context in ir.Leaves())
        {
            LeafReader r = context.Reader();
            StoredFields storedFields = r.StoredFields();
            SortedDocValues docValues = DocValues.GetSorted(r, "dv");
            docValues.NextDoc();
            for (int i = 0; i < r.MaxDoc(); i++)
            {
                BytesRef binaryValue = storedFields.Document(i).GetBinaryValue("stored");
                if (binaryValue == null)
                {
                    AssertTrue(docValues.DocID() > i);
                }
                else
                {
                    AssertEquals(i, docValues.DocID());
                    AssertEquals(binaryValue, docValues.LookupOrd(docValues.OrdValue()));
                    docValues.NextDoc();
                }
            }

            AssertEquals(DocIdSetIterator.NO_MORE_DOCS, docValues.DocID());
        }

        ir.Dispose();
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestSortedFixedLengthVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            int fixedLength = TestUtil.NextInt(Random(), 1, 10);
            DoTestSortedVsStoredFields(AtLeast(300), 1, fixedLength, fixedLength);
        }
    }

    public virtual void TestSparseSortedFixedLengthVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            int fixedLength = TestUtil.NextInt(Random(), 1, 10);
            DoTestSortedVsStoredFields(AtLeast(300), Random().NextDouble(), fixedLength, fixedLength);
        }
    }

    public virtual void TestSortedVariableLengthVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestSortedVsStoredFields(AtLeast(300), 1, 1, 10);
        }
    }

    public virtual void TestSparseSortedVariableLengthVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestSortedVsStoredFields(AtLeast(300), Random().NextDouble(), 1, 10);
        }
    }

    protected virtual void DoTestSortedVsStoredFields(int numDocs, double density, int minLength, int maxLength)
    {
        DoTestSortedVsStoredFields(numDocs, density, (() =>
        {
            int length = TestUtil.NextInt(Random(), minLength, maxLength);
            byte[] buffer = new byte[length];
            Random().NextBytes(buffer);
            return buffer;
        }));
    }

    public virtual void TestSortedSetOneValue()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedSetDocValues dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(1, dv.DocValueCount());
        AssertEquals(0, dv.NextOrd());
        BytesRef bytes = dv.LookupOrd(0);
        AssertEquals(NewBytesRef("hello"), bytes);
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedSetTwoFields()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("hello")));
        doc.Add(new SortedSetDocValuesField("field2", NewBytesRef("world")));
        iwriter.AddDocument(doc);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedSetDocValues dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(1, dv.DocValueCount());
        AssertEquals(0, dv.NextOrd());
        BytesRef bytes = dv.LookupOrd(0);
        AssertEquals(NewBytesRef("hello"), bytes);
        dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field2");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(1, dv.DocValueCount());
        AssertEquals(0, dv.NextOrd());
        bytes = dv.LookupOrd(0);
        AssertEquals(NewBytesRef("world"), bytes);
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedSetTwoDocumentsMerged()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("world")));
        iwriter.AddDocument(doc);
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedSetDocValues dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field");
        AssertEquals(2, dv.GetValueCount());
        AssertEquals(0, dv.NextDoc());
        AssertEquals(1, dv.DocValueCount());
        AssertEquals(0, dv.NextOrd());
        BytesRef bytes = dv.LookupOrd(0);
        AssertEquals(NewBytesRef("hello"), bytes);
        AssertEquals(1, dv.NextDoc());
        AssertEquals(1, dv.DocValueCount());
        AssertEquals(1, dv.NextOrd());
        bytes = dv.LookupOrd(1);
        AssertEquals(NewBytesRef("world"), bytes);
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedSetTwoValues()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("hello")));
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("world")));
        iwriter.AddDocument(doc);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedSetDocValues dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(2, dv.DocValueCount());
        AssertEquals(0, dv.NextOrd());
        AssertEquals(1, dv.NextOrd());
        BytesRef bytes = dv.LookupOrd(0);
        AssertEquals(NewBytesRef("hello"), bytes);
        bytes = dv.LookupOrd(1);
        AssertEquals(NewBytesRef("world"), bytes);
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedSetTwoValuesUnordered()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("world")));
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedSetDocValues dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(2, dv.DocValueCount());
        AssertEquals(0, dv.NextOrd());
        AssertEquals(1, dv.NextOrd());
        BytesRef bytes = dv.LookupOrd(0);
        AssertEquals(NewBytesRef("hello"), bytes);
        bytes = dv.LookupOrd(1);
        AssertEquals(NewBytesRef("world"), bytes);
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedSetThreeValuesTwoDocs()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("hello")));
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("world")));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("hello")));
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("beer")));
        iwriter.AddDocument(doc);
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedSetDocValues dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field");
        AssertEquals(3, dv.GetValueCount());
        AssertEquals(0, dv.NextDoc());
        AssertEquals(2, dv.DocValueCount());
        AssertEquals(1, dv.NextOrd());
        AssertEquals(2, dv.NextOrd());
        AssertEquals(1, dv.NextDoc());
        AssertEquals(2, dv.DocValueCount());
        AssertEquals(0, dv.NextOrd());
        AssertEquals(1, dv.NextOrd());
        BytesRef bytes = dv.LookupOrd(0);
        AssertEquals(NewBytesRef("beer"), bytes);
        bytes = dv.LookupOrd(1);
        AssertEquals(NewBytesRef("hello"), bytes);
        bytes = dv.LookupOrd(2);
        AssertEquals(NewBytesRef("world"), bytes);
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedSetTwoDocumentsLastMissing()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        iwriter.AddDocument(doc);
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedSetDocValues dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field");
        AssertEquals(1, dv.GetValueCount());
        AssertEquals(0, dv.NextDoc());
        AssertEquals(1, dv.DocValueCount());
        AssertEquals(0, dv.NextOrd());
        BytesRef bytes = dv.LookupOrd(0);
        AssertEquals(NewBytesRef("hello"), bytes);
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedSetTwoDocumentsLastMissingMerge()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        doc = new Lucene.Document.Document();
        iwriter.AddDocument(doc);
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedSetDocValues dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field");
        AssertEquals(1, dv.GetValueCount());
        AssertEquals(0, dv.NextDoc());
        AssertEquals(1, dv.DocValueCount());
        AssertEquals(0, dv.NextOrd());
        BytesRef bytes = dv.LookupOrd(0);
        AssertEquals(NewBytesRef("hello"), bytes);
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedSetTwoDocumentsFirstMissing()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedSetDocValues dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field");
        AssertEquals(1, dv.GetValueCount());
        AssertEquals(1, dv.NextDoc());
        AssertEquals(1, dv.DocValueCount());
        AssertEquals(0, dv.NextOrd());
        BytesRef bytes = dv.LookupOrd(0);
        AssertEquals(NewBytesRef("hello"), bytes);
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedSetTwoDocumentsFirstMissingMerge()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        iwriter.AddDocument(doc);
        iwriter.Commit();
        doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedSetDocValues dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field");
        AssertEquals(1, dv.GetValueCount());
        AssertEquals(1, dv.NextDoc());
        AssertEquals(1, dv.DocValueCount());
        AssertEquals(0, dv.NextOrd());
        BytesRef bytes = dv.LookupOrd(0);
        AssertEquals(NewBytesRef("hello"), bytes);
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedSetMergeAwayAllValues()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.NO));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedSetDocValues dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field");
        AssertEquals(0, dv.GetValueCount());
        Lucene.Index.TermsEnum termsEnum = dv.TermsEnum();
        AssertFalse(termsEnum.SeekExact(new BytesRef("lucene")));
        AssertEquals(SeekStatus.END, termsEnum.SeekCeil(new BytesRef("lucene")));
        AssertEquals(-1, dv.LookupTerm(new BytesRef("lucene")));
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedSetTermsEnum()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("hello")));
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("world")));
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("beer")));
        iwriter.AddDocument(doc);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedSetDocValues dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field");
        AssertEquals(3, dv.GetValueCount());
        Lucene.Index.TermsEnum termsEnum = dv.TermsEnum();
        // next()
        AssertEquals("beer", termsEnum.Next().Utf8ToString());
        AssertEquals(0, termsEnum.Ord());
        AssertEquals("hello", termsEnum.Next().Utf8ToString());
        AssertEquals(1, termsEnum.Ord());
        AssertEquals("world", termsEnum.Next().Utf8ToString());
        AssertEquals(2, termsEnum.Ord());
        // seekCeil()
        AssertEquals(SeekStatus.NOT_FOUND, termsEnum.SeekCeil(NewBytesRef("ha!")));
        AssertEquals("hello", termsEnum.Term().Utf8ToString());
        AssertEquals(1, termsEnum.Ord());
        AssertEquals(SeekStatus.FOUND, termsEnum.SeekCeil(NewBytesRef("beer")));
        AssertEquals("beer", termsEnum.Term().Utf8ToString());
        AssertEquals(0, termsEnum.Ord());
        AssertEquals(SeekStatus.END, termsEnum.SeekCeil(NewBytesRef("zzz")));
        // seekExact()
        AssertTrue(termsEnum.SeekExact(NewBytesRef("beer")));
        AssertEquals("beer", termsEnum.Term().Utf8ToString());
        AssertEquals(0, termsEnum.Ord());
        AssertTrue(termsEnum.SeekExact(NewBytesRef("hello")));
        AssertEquals("hello", termsEnum.Term().Utf8ToString());
        AssertEquals(1, termsEnum.Ord());
        AssertTrue(termsEnum.SeekExact(NewBytesRef("world")));
        AssertEquals("world", termsEnum.Term().Utf8ToString());
        AssertEquals(2, termsEnum.Ord());
        AssertFalse(termsEnum.SeekExact(NewBytesRef("bogus")));
        // seek(ord)
        termsEnum.SeekExact(0);
        AssertEquals("beer", termsEnum.Term().Utf8ToString());
        AssertEquals(0, termsEnum.Ord());
        termsEnum.SeekExact(1);
        AssertEquals("hello", termsEnum.Term().Utf8ToString());
        AssertEquals(1, termsEnum.Ord());
        termsEnum.SeekExact(2);
        AssertEquals("world", termsEnum.Term().Utf8ToString());
        AssertEquals(2, termsEnum.Ord());
        // NORMAL automaton
        termsEnum = dv.Intersect(new CompiledAutomaton(Operations.Determinize(new RegExp(".*l.*").ToAutomaton(), Operations.DEFAULT_DETERMINIZE_WORK_LIMIT)));
        AssertEquals("hello", termsEnum.Next().Utf8ToString());
        AssertEquals(1, termsEnum.Ord());
        AssertEquals("world", termsEnum.Next().Utf8ToString());
        AssertEquals(2, termsEnum.Ord());
        AssertNull(termsEnum.Next());
        // SINGLE automaton
        termsEnum = dv.Intersect(new CompiledAutomaton(new RegExp("hello").ToAutomaton()));
        AssertEquals("hello", termsEnum.Next().Utf8ToString());
        AssertEquals(1, termsEnum.Ord());
        AssertNull(termsEnum.Next());
        ireader.Dispose();
        directory.Dispose();
    }

    protected virtual void CompareStoredFieldWithSortedSetDV(Lucene.Index.DirectoryReader directoryReader, string storedField, string dvField)
    {
        foreach (LeafReaderContext leaf in directoryReader.Leaves())
        {
            LeafReader reader = leaf.Reader();
            StoredFields storedFields = reader.StoredFields();
            SortedSetDocValues docValues = reader.GetSortedSetDocValues(dvField);
            if (docValues == null)
            {
                // no stored values at all
                for (int doc = 0; doc < reader.MaxDoc(); doc++)
                {
                    AssertArrayEquals(new string[0], storedFields.Document(doc).GetValues(storedField));
                }

                continue;
            }

            // sequentially
            for (int doc = 0; doc < reader.MaxDoc(); doc++)
            {
                string[] storedValues = storedFields.Document(doc).GetValues(storedField);
                if (storedValues.Length == 0)
                {
                    AssertFalse(docValues.AdvanceExact(doc));
                    continue;
                }

                switch (Random().NextInt(3))
                {
                    case 0:
                        AssertEquals(doc, docValues.NextDoc());
                        break;
                    case 1:
                        AssertEquals(doc, docValues.Advance(doc));
                        break;
                    default:
                        AssertTrue(docValues.AdvanceExact(doc));
                        break;
                }

                AssertEquals(doc, docValues.DocID());
                AssertEquals(storedValues.Length, docValues.DocValueCount());
                int repeats = 1 + Random().NextInt(3);
                for (int r = 0; r < repeats; r++)
                {
                    if (r > 0 || Random().NextBoolean())
                    {
                        AssertTrue(docValues.AdvanceExact(doc));
                    }

                    for (int v = 0; v < docValues.DocValueCount(); v++)
                    {
                        long ord = docValues.NextOrd();
                        AssertEquals(storedValues[v], docValues.LookupOrd(ord).Utf8ToString());
                    }
                }
            }

            // jump with advanceExact
            int iters = 1 + Random().NextInt(3);
            for (int i = 0; i < iters; i++)
            {
                docValues = reader.GetSortedSetDocValues(dvField);
                for (int doc = Random().NextInt(leaf.Reader().MaxDoc()); doc < reader.MaxDoc(); doc++)
                {
                    string[] storedValues = storedFields.Document(doc).GetValues(storedField);
                    if (docValues.AdvanceExact(doc))
                    {
                        AssertEquals(doc, docValues.DocID());
                        AssertEquals(storedValues.Length, docValues.DocValueCount());
                        int repeats = 1 + Random().NextInt(3);
                        for (int r = 0; r < repeats; r++)
                        {
                            if (r > 0 || Random().NextBoolean())
                            {
                                AssertTrue(docValues.AdvanceExact(doc));
                            }

                            for (int v = 0; v < docValues.DocValueCount(); v++)
                            {
                                long ord = docValues.NextOrd();
                                AssertEquals(storedValues[v], docValues.LookupOrd(ord).Utf8ToString());
                            }
                        }
                    }
                    else
                    {
                        AssertArrayEquals(new string[0], storedValues);
                    }

                    // skip some docs
                    doc += Random().NextInt(5);
                }
            }

            // jump with advance
            for (int i = 0; i < iters; i++)
            {
                docValues = reader.GetSortedSetDocValues(dvField);
                int doc = Random().NextInt(leaf.Reader().MaxDoc());
                while (doc != NO_MORE_DOCS)
                {
                    int nextDoc = docValues.Advance(doc);
                    // no stored fields in between
                    for (int d = doc; d < (nextDoc == NO_MORE_DOCS ? reader.MaxDoc() : nextDoc); d++)
                    {
                        string[] storedValues = storedFields.Document(d).GetValues(storedField);
                        AssertArrayEquals(new string[0], storedValues);
                    }

                    doc = nextDoc;
                    if (doc != NO_MORE_DOCS)
                    {
                        int repeats = 1 + Random().NextInt(3);
                        string[] storedValues = storedFields.Document(doc).GetValues(storedField);
                        for (int r = 0; r < repeats; r++)
                        {
                            if (r > 0 || Random().NextBoolean())
                            {
                                AssertTrue(docValues.AdvanceExact(doc));
                            }

                            for (int v = 0; v < docValues.DocValueCount(); v++)
                            {
                                long ord = docValues.NextOrd();
                                AssertEquals(storedValues[v], docValues.LookupOrd(ord).Utf8ToString());
                            }
                        }

                        doc = nextDoc + 1;
                        // skip some docs
                        doc += Random().NextInt(5);
                    }
                }
            }
        }
    }

    protected virtual void DoTestSortedSetVsStoredFields(int numDocs, int minLength, int maxLength, int maxValuesPerDoc, int maxUniqueValues)
    {
        Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir("dvduel"));
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, conf);
        HashSet<string> valueSet = new HashSet<string>();
        for (int i = 0; i < 10000 && valueSet.Count < maxUniqueValues; ++i)
        {
            int length = TestUtil.NextInt(Random(), minLength, maxLength);
            valueSet.Add(TestUtil.RandomSimpleString(Random(), length));
        }

        string[] uniqueValues = valueSet.ToArray();
        // index some docs
        if (VERBOSE)
        {
            DummySystem.@out.Println("\nTEST: now add numDocs=" + numDocs);
        }

        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            Lucene.Document.Field idField = new StringField("id", Convert.ToString(i), Field.Store.NO);
            doc.Add(idField);
            int numValues = TestUtil.NextInt(Random(), 0, maxValuesPerDoc);
            // create a random set of strings
            ISet<string> values = new TreeSet<string>();
            for (int v = 0; v < numValues; v++)
            {
                values.Add(RandomPicks.RandomFrom(Random(), uniqueValues));
            }

            // add ordered to the stored field
            foreach (string v in values)
            {
                doc.Add(new StoredField("stored", v));
            }

            // add in any order to the dv field
            List<string> unordered = new List<string>(values);
            Collections.Shuffle(unordered, Random());
            foreach (string v in unordered)
            {
                doc.Add(new SortedSetDocValuesField("dv", NewBytesRef(v)));
            }

            writer.AddDocument(doc);
            if (Random().NextInt(31) == 0)
            {
                writer.Commit();
            }
        }

        // delete some docs
        int numDeletions = Random().NextInt(numDocs / 10);
        for (int i = 0; i < numDeletions; i++)
        {
            int id = Random().NextInt(numDocs);
            writer.DeleteDocuments(new Term("id", Convert.ToString(id)));
        }

        using (Lucene.Index.DirectoryReader reader = writer.GetReader())
        {
            TestUtil.CheckReader(reader);
            CompareStoredFieldWithSortedSetDV(reader, "stored", "dv");
        }

        writer.ForceMerge(1);
        using (Lucene.Index.DirectoryReader reader = writer.GetReader())
        {
            TestUtil.CheckReader(reader);
            CompareStoredFieldWithSortedSetDV(reader, "stored", "dv");
        }

        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestSortedSetFixedLengthVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            int fixedLength = TestUtil.NextInt(Random(), 1, 10);
            DoTestSortedSetVsStoredFields(AtLeast(100), fixedLength, fixedLength, 16, 100);
        }
    }

    public virtual void TestSortedNumericsSingleValuedVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestSortedNumericsVsStoredFields((() => 1), RandomLongValues.Random(Random()).NextValue);
        }
    }

    public virtual void TestSortedNumericsSingleValuedMissingVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestSortedNumericsVsStoredFields((() => Random().NextBoolean() ? 0 : 1), RandomLongValues.Random(Random()).NextValue);
        }
    }

    // TODO: incredibly slow
    [Nightly]
    public virtual void TestSortedNumericsMultipleValuesVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestSortedNumericsVsStoredFields((() => TestUtil.NextLong(Random(), 0, 50)), RandomLongValues.Random(Random()).NextValue);
        }
    }

    public virtual void TestSortedNumericsFewUniqueSetsVsStoredFields()
    {
        RandomLongValues distribution = RandomLongValues.Random(Random());
        long[] values = new long[TestUtil.NextInt(Random(), 2, 6)];
        for (int i = 0; i < values.Length; ++i)
        {
            values[i] = distribution.NextValue();
        }

        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestSortedNumericsVsStoredFields((() => TestUtil.NextLong(Random(), 0, 6)), (() => values[Random().NextInt(values.Length)]));
        }
    }

    public virtual void TestSortedSetVariableLengthVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestSortedSetVsStoredFields(AtLeast(300), 1, 10, 16, 100);
        }
    }

    public virtual void TestSortedSetFixedLengthSingleValuedVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            int fixedLength = TestUtil.NextInt(Random(), 1, 10);
            DoTestSortedSetVsStoredFields(AtLeast(300), fixedLength, fixedLength, 1, 100);
        }
    }

    public virtual void TestSortedSetVariableLengthSingleValuedVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestSortedSetVsStoredFields(AtLeast(300), 1, 10, 1, 100);
        }
    }

    public virtual void TestSortedSetFixedLengthFewUniqueSetsVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestSortedSetVsStoredFields(AtLeast(300), 10, 10, 6, 6);
        }
    }

    public virtual void TestSortedSetVariableLengthFewUniqueSetsVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestSortedSetVsStoredFields(AtLeast(300), 1, 10, 6, 6);
        }
    }

    public virtual void TestSortedSetVariableLengthManyValuesPerDocVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestSortedSetVsStoredFields(AtLeast(20), 1, 10, 50, 1000);
        }
    }

    public virtual void TestSortedSetFixedLengthManyValuesPerDocVsStoredFields()
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            DoTestSortedSetVsStoredFields(AtLeast(20), 10, 10, 50, 1000);
        }
    }

    public virtual void TestGCDCompression()
    {
        DoTestGCDCompression(1);
    }

    public virtual void TestSparseGCDCompression()
    {
        DoTestGCDCompression(Random().NextDouble());
    }

    private void DoTestGCDCompression(double density)
    {
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            long min = -(((long)(Random().NextInt(1 << 30))) << 32);
            long mul = Random().NextInt() & 0xFFFFFFFFL;
            LongSupplier longs = (() => min + mul * Random().NextInt(1 << 20));
            DoTestNumericsVsStoredFields(density, longs);
        }
    }

    public virtual void TestZeros()
    {
        DoTestNumericsVsStoredFields(1, (() => 0));
    }

    public virtual void TestSparseZeros()
    {
        DoTestNumericsVsStoredFields(Random().NextDouble(), (() => 0));
    }

    public virtual void TestZeroOrMin()
    {
        // try to make GCD compression fail if the format did not anticipate that
        // the GCD of 0 and MIN_VALUE is negative
        int numIterations = AtLeast(1);
        for (int i = 0; i < numIterations; i++)
        {
            LongSupplier longs = (() => Random().NextBoolean() ? 0 : long.MinValue);
            DoTestNumericsVsStoredFields(1, longs);
        }
    }

    public virtual void TestTwoNumbersOneMissing()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig();
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.YES));
        doc.Add(new NumericDocValuesField("dv1", 0));
        iw.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        iw.AddDocument(doc);
        iw.ForceMerge(1);
        iw.Dispose();
        IndexReader ir = MaybeWrapWithMergingReader(DirectoryReader.Open(directory));
        AssertEquals(1, ir.Leaves().Count);
        LeafReader ar = ir.Leaves()[0].Reader();
        NumericDocValues dv = ar.GetNumericDocValues("dv1");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(0, dv.LongValue());
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        ir.Dispose();
        directory.Dispose();
    }

    public virtual void TestTwoNumbersOneMissingWithMerging()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig();
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.YES));
        doc.Add(new NumericDocValuesField("dv1", 0));
        iw.AddDocument(doc);
        iw.Commit();
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        iw.AddDocument(doc);
        iw.ForceMerge(1);
        iw.Dispose();
        IndexReader ir = MaybeWrapWithMergingReader(DirectoryReader.Open(directory));
        AssertEquals(1, ir.Leaves().Count);
        LeafReader ar = ir.Leaves()[0].Reader();
        NumericDocValues dv = ar.GetNumericDocValues("dv1");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(0, dv.LongValue());
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        ir.Dispose();
        directory.Dispose();
    }

    public virtual void TestThreeNumbersOneMissingWithMerging()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig();
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.YES));
        doc.Add(new NumericDocValuesField("dv1", 0));
        iw.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        iw.AddDocument(doc);
        iw.Commit();
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        doc.Add(new NumericDocValuesField("dv1", 5));
        iw.AddDocument(doc);
        iw.ForceMerge(1);
        iw.Dispose();
        IndexReader ir = MaybeWrapWithMergingReader(DirectoryReader.Open(directory));
        AssertEquals(1, ir.Leaves().Count);
        LeafReader ar = ir.Leaves()[0].Reader();
        NumericDocValues dv = ar.GetNumericDocValues("dv1");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(0, dv.LongValue());
        AssertEquals(2, dv.NextDoc());
        AssertEquals(5, dv.LongValue());
        ir.Dispose();
        directory.Dispose();
    }

    public virtual void TestTwoBytesOneMissing()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig();
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.YES));
        doc.Add(new BinaryDocValuesField("dv1", NewBytesRef()));
        iw.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        iw.AddDocument(doc);
        iw.ForceMerge(1);
        iw.Dispose();
        IndexReader ir = MaybeWrapWithMergingReader(DirectoryReader.Open(directory));
        AssertEquals(1, ir.Leaves().Count);
        LeafReader ar = ir.Leaves()[0].Reader();
        BinaryDocValues dv = ar.GetBinaryDocValues("dv1");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(NewBytesRef(), dv.BinaryValue());
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        ir.Dispose();
        directory.Dispose();
    }

    public virtual void TestTwoBytesOneMissingWithMerging()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig();
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.YES));
        doc.Add(new BinaryDocValuesField("dv1", NewBytesRef()));
        iw.AddDocument(doc);
        iw.Commit();
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        iw.AddDocument(doc);
        iw.ForceMerge(1);
        iw.Dispose();
        IndexReader ir = MaybeWrapWithMergingReader(DirectoryReader.Open(directory));
        AssertEquals(1, ir.Leaves().Count);
        LeafReader ar = ir.Leaves()[0].Reader();
        BinaryDocValues dv = ar.GetBinaryDocValues("dv1");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(NewBytesRef(), dv.BinaryValue());
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        ir.Dispose();
        directory.Dispose();
    }

    public virtual void TestThreeBytesOneMissingWithMerging()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig();
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iw = new RandomIndexWriter(Random(), directory, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.YES));
        doc.Add(new BinaryDocValuesField("dv1", NewBytesRef()));
        iw.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        iw.AddDocument(doc);
        iw.Commit();
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        doc.Add(new BinaryDocValuesField("dv1", NewBytesRef("boo")));
        iw.AddDocument(doc);
        iw.ForceMerge(1);
        iw.Dispose();
        IndexReader ir = MaybeWrapWithMergingReader(DirectoryReader.Open(directory));
        AssertEquals(1, ir.Leaves().Count);
        LeafReader ar = ir.Leaves()[0].Reader();
        BinaryDocValues dv = ar.GetBinaryDocValues("dv1");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(NewBytesRef(), dv.BinaryValue());
        AssertEquals(2, dv.NextDoc());
        AssertEquals(NewBytesRef("boo"), dv.BinaryValue());
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        ir.Dispose();
        directory.Dispose();
    }

    /// <summary>
    /// Tests dv against stored fields with threads (binary/numeric/sorted, no missing)
    /// </summary>
    public virtual void TestThreads()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, conf);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        Lucene.Document.Field idField = new StringField("id", "", Field.Store.NO);
        Lucene.Document.Field storedBinField = new StoredField("storedBin", new byte[0]);
        Lucene.Document.Field dvBinField = new BinaryDocValuesField("dvBin", NewBytesRef());
        Lucene.Document.Field dvSortedField = new SortedDocValuesField("dvSorted", NewBytesRef());
        Lucene.Document.Field storedNumericField = new StoredField("storedNum", "");
        Lucene.Document.Field dvNumericField = new NumericDocValuesField("dvNum", 0);
        doc.Add(idField);
        doc.Add(storedBinField);
        doc.Add(dvBinField);
        doc.Add(dvSortedField);
        doc.Add(storedNumericField);
        doc.Add(dvNumericField);
        // index some docs
        int numDocs = AtLeast(300);
        for (int i = 0; i < numDocs; i++)
        {
            idField.SetStringValue(Convert.ToString(i));
            int length = TestUtil.NextInt(Random(), 0, 8);
            byte[] buffer = new byte[length];
            Random().NextBytes(buffer);
            storedBinField.SetBytesValue(buffer);
            dvBinField.SetBytesValue(buffer);
            dvSortedField.SetBytesValue(buffer);
            long numericValue = NextLongValue();
            storedNumericField.SetStringValue(Convert.ToString(numericValue));
            dvNumericField.SetLongValue(numericValue);
            writer.AddDocument(doc);
            if (Random().NextInt(31) == 0)
            {
                writer.Commit();
            }
        }

        // delete some docs
        int numDeletions = Random().NextInt(numDocs / 10);
        for (int i = 0; i < numDeletions; i++)
        {
            int id = Random().NextInt(numDocs);
            writer.DeleteDocuments(new Term("id", Convert.ToString(id)));
        }

        writer.Dispose();
        // compare
        Lucene.Index.DirectoryReader ir = MaybeWrapWithMergingReader(DirectoryReader.Open(dir));
        int numThreads = TestUtil.NextInt(Random(), 2, 7);
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        CountDownLatch startingGun = new CountDownLatch(1);
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new AnonymousThreadWrapper(startingGun, ir);
            threads[i].Start();
        }

        startingGun.CountDown();
        foreach (ThreadWrapper t in threads)
        {
            t.Join();
        }

        ir.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                startingGun.Await();
                foreach (LeafReaderContext context in ir.Leaves())
                {
                    LeafReader r = context.Reader();
                    StoredFields storedFields = r.StoredFields();
                    BinaryDocValues binaries = r.GetBinaryDocValues("dvBin");
                    SortedDocValues sorted = r.GetSortedDocValues("dvSorted");
                    NumericDocValues numerics = r.GetNumericDocValues("dvNum");
                    for (int j = 0; j < r.MaxDoc(); j++)
                    {
                        BytesRef binaryValue = storedFields.Document(j).GetBinaryValue("storedBin");
                        AssertEquals(j, binaries.NextDoc());
                        BytesRef scratch = binaries.BinaryValue();
                        AssertEquals(binaryValue, scratch);
                        AssertEquals(j, sorted.NextDoc());
                        scratch = sorted.LookupOrd(sorted.OrdValue());
                        AssertEquals(binaryValue, scratch);
                        string expected = storedFields.Document(j)["storedNum"];
                        AssertEquals(j, numerics.NextDoc());
                        AssertEquals(long.Parse(expected), numerics.LongValue());
                    }
                }

                TestUtil.CheckReader(ir);
            }
            catch (Exception e)
            {
                throw new Exception(nameof(Exception), e);
            }
        }

        private readonly CountDownLatch startingGun;
        private readonly // compare
        Lucene.Index.DirectoryReader ir;
        public AnonymousThreadWrapper(CountDownLatch startingGun, // compare
        Lucene.Index.DirectoryReader ir)
        {
            this.startingGun = startingGun;
            this.ir = ir;
        }
    }

    /// <summary>
    /// Tests dv against stored fields with threads (all types + missing)
    /// </summary>
    [Nightly]
    public virtual void TestThreads2()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, conf);
        Lucene.Document.Field idField = new StringField("id", "", Field.Store.NO);
        Lucene.Document.Field storedBinField = new StoredField("storedBin", new byte[0]);
        Lucene.Document.Field dvBinField = new BinaryDocValuesField("dvBin", NewBytesRef());
        Lucene.Document.Field dvSortedField = new SortedDocValuesField("dvSorted", NewBytesRef());
        Lucene.Document.Field storedNumericField = new StoredField("storedNum", "");
        Lucene.Document.Field dvNumericField = new NumericDocValuesField("dvNum", 0);
        // index some docs
        int numDocs = TestUtil.NextInt(Random(), 1025, 2047);
        for (int i = 0; i < numDocs; i++)
        {
            idField.SetStringValue(Convert.ToString(i));
            int length = TestUtil.NextInt(Random(), 0, 8);
            byte[] buffer = new byte[length];
            Random().NextBytes(buffer);
            storedBinField.SetBytesValue(buffer);
            dvBinField.SetBytesValue(buffer);
            dvSortedField.SetBytesValue(buffer);
            long numericValue = NextLongValue();
            storedNumericField.SetStringValue(Convert.ToString(numericValue));
            dvNumericField.SetLongValue(numericValue);
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(idField);
            if (Random().NextInt(4) > 0)
            {
                doc.Add(storedBinField);
                doc.Add(dvBinField);
                doc.Add(dvSortedField);
            }

            if (Random().NextInt(4) > 0)
            {
                doc.Add(storedNumericField);
                doc.Add(dvNumericField);
            }

            int numSortedSetFields = Random().NextInt(3);
            ISet<string> values = new TreeSet<string>();
            for (int j = 0; j < numSortedSetFields; j++)
            {
                values.Add(TestUtil.RandomSimpleString(Random()));
            }

            foreach (string v in values)
            {
                doc.Add(new SortedSetDocValuesField("dvSortedSet", NewBytesRef(v)));
                doc.Add(new StoredField("storedSortedSet", v));
            }

            int numSortedNumericFields = Random().NextInt(3);
            ISet<long> numValues = new TreeSet<long>();
            for (int j = 0; j < numSortedNumericFields; j++)
            {
                numValues.Add(NextLongValue());
            }

            foreach (long l in numValues)
            {
                doc.Add(new SortedNumericDocValuesField("dvSortedNumeric", l));
                doc.Add(new StoredField("storedSortedNumeric", Convert.ToString(l)));
            }

            writer.AddDocument(doc);
            if (Random().NextInt(31) == 0)
            {
                writer.Commit();
            }
        }

        // delete some docs
        int numDeletions = Random().NextInt(numDocs / 10);
        for (int i = 0; i < numDeletions; i++)
        {
            int id = Random().NextInt(numDocs);
            writer.DeleteDocuments(new Term("id", Convert.ToString(id)));
        }

        writer.Dispose();
        // compare
        Lucene.Index.DirectoryReader ir = MaybeWrapWithMergingReader(DirectoryReader.Open(dir));
        int numThreads = TestUtil.NextInt(Random(), 2, 7);
        ThreadWrapper[] threads = new ThreadWrapper[numThreads];
        CountDownLatch startingGun = new CountDownLatch(1);
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new AnonymousThreadWrapper1(startingGun, ir);
            threads[i].Start();
        }

        startingGun.CountDown();
        foreach (ThreadWrapper t in threads)
        {
            t.Join();
        }

        ir.Dispose();
        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper1 : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                startingGun.Await();
                foreach (LeafReaderContext context in ir.Leaves())
                {
                    LeafReader r = context.Reader();
                    StoredFields storedFields = r.StoredFields();
                    BinaryDocValues binaries = r.GetBinaryDocValues("dvBin");
                    SortedDocValues sorted = r.GetSortedDocValues("dvSorted");
                    NumericDocValues numerics = r.GetNumericDocValues("dvNum");
                    SortedSetDocValues sortedSet = r.GetSortedSetDocValues("dvSortedSet");
                    SortedNumericDocValues sortedNumeric = r.GetSortedNumericDocValues("dvSortedNumeric");
                    for (int j = 0; j < r.MaxDoc(); j++)
                    {
                        BytesRef binaryValue = storedFields.Document(j).GetBinaryValue("storedBin");
                        if (binaryValue != null)
                        {
                            if (binaries != null)
                            {
                                AssertEquals(j, binaries.NextDoc());
                                BytesRef scratch = binaries.BinaryValue();
                                AssertEquals(binaryValue, scratch);
                                AssertEquals(j, sorted.NextDoc());
                                scratch = sorted.LookupOrd(sorted.OrdValue());
                                AssertEquals(binaryValue, scratch);
                            }
                        }

                        string number = storedFields.Document(j)["storedNum"];
                        if (number != null)
                        {
                            if (numerics != null)
                            {
                                AssertEquals(j, numerics.Advance(j));
                                AssertEquals(long.Parse(number), numerics.LongValue());
                            }
                        }

                        string[] values = storedFields.Document(j).GetValues("storedSortedSet");
                        if (values.Length > 0)
                        {
                            AssertNotNull(sortedSet);
                            AssertEquals(j, sortedSet.NextDoc());
                            AssertEquals(values.Length, sortedSet.DocValueCount());
                            foreach (string s in values)
                            {
                                long ord = sortedSet.NextOrd();
                                BytesRef value = sortedSet.LookupOrd(ord);
                                AssertEquals(s, value.Utf8ToString());
                            }
                        }

                        string[] numValues = storedFields.Document(j).GetValues("storedSortedNumeric");
                        if (numValues.Length > 0)
                        {
                            AssertNotNull(sortedNumeric);
                            AssertEquals(j, sortedNumeric.NextDoc());
                            AssertEquals(numValues.Length, sortedNumeric.DocValueCount());
                            foreach (string numValue in numValues)
                            {
                                long v = sortedNumeric.NextValue();
                                AssertEquals(numValue, Convert.ToString(v));
                            }
                        }
                    }
                }

                TestUtil.CheckReader(ir);
            }
            catch (Exception e)
            {
                throw new Exception(nameof(Exception), e);
            }
        }

        private readonly CountDownLatch startingGun;
        private readonly // compare
        Lucene.Index.DirectoryReader ir;
        public AnonymousThreadWrapper1(CountDownLatch startingGun, // compare
        Lucene.Index.DirectoryReader ir)
        {
            this.startingGun = startingGun;
            this.ir = ir;
        }
    }

    [Nightly]
    public virtual void TestThreads3()
    {
        Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir());
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        RandomIndexWriter writer = new RandomIndexWriter(Random(), dir, conf);
        int numSortedSets = Random().NextInt(21);
        int numBinaries = Random().NextInt(21);
        int numSortedNums = Random().NextInt(21);
        int numDocs = TestUtil.NextInt(Random(), 2025, 2047);
        for (int i = 0; i < numDocs; i++)
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            for (int j = 0; j < numSortedSets; j++)
            {
                doc.Add(new SortedSetDocValuesField("ss" + j, NewBytesRef(TestUtil.RandomSimpleString(Random()))));
                doc.Add(new SortedSetDocValuesField("ss" + j, NewBytesRef(TestUtil.RandomSimpleString(Random()))));
            }

            for (int j = 0; j < numBinaries; j++)
            {
                doc.Add(new BinaryDocValuesField("b" + j, NewBytesRef(TestUtil.RandomSimpleString(Random()))));
            }

            for (int j = 0; j < numSortedNums; j++)
            {
                doc.Add(new SortedNumericDocValuesField("sn" + j, NextLongValue()));
                doc.Add(new SortedNumericDocValuesField("sn" + j, NextLongValue()));
            }

            writer.AddDocument(doc);
        }

        writer.Dispose();
        // now check with threads
        for (int i = 0; i < 10; i++)
        {
            Lucene.Index.DirectoryReader r = MaybeWrapWithMergingReader(DirectoryReader.Open(dir));
            CountDownLatch startingGun = new CountDownLatch(1);
            ThreadWrapper[] threads = new ThreadWrapper[TestUtil.NextInt(Random(), 4, 10)];
            for (int tid = 0; tid < threads.Length; tid++)
            {
                threads[tid] = new AnonymousThreadWrapper2(startingGun, r);
            }

            foreach (ThreadWrapper thread in threads)
            {
                thread.Start();
            }

            startingGun.CountDown();
            foreach (ThreadWrapper thread in threads)
            {
                thread.Join();
            }

            r.Dispose();
        }

        dir.Dispose();
    }

    private sealed class AnonymousThreadWrapper2 : ThreadWrapper
    {
        public override void Run()
        {
            try
            {
                System.IO.MemoryStream bos = new System.IO.MemoryStream(1024);
                System.IO.StreamWriter infoStream = new System.IO.StreamWriter(bos, Encoding.UTF8);
                infoStream.AutoFlush = false;
                startingGun.Await();
                foreach (LeafReaderContext leaf in r.Leaves())
                {
                    Lucene.Index.CheckIndex.Status.DocValuesStatus status = CheckIndex.TestDocValues((CodecReader)(leaf.Reader()), infoStream, true);
                    if (status.error != null)
                    {
                        throw status.error;
                    }
                }
            }
            catch (Exception e)
            {
                throw new Exception(nameof(Exception), e);
            }
        }

        private readonly CountDownLatch startingGun;
        private readonly Lucene.Index.DirectoryReader r;
        public AnonymousThreadWrapper2(CountDownLatch startingGun, Lucene.Index.DirectoryReader r)
        {
            this.startingGun = startingGun;
            this.r = r;
        }
    }

    // LUCENE-5218
    // TODO: incredibly slow
    [Nightly]
    public virtual void TestEmptyBinaryValueOnPageSizes()
    {
        // Test larger and larger power-of-two sized values,
        // followed by empty string value:
        for (int i = 0; i < 20; i++)
        {
            if (i > 14 && CodecAcceptsHugeBinaryValues("field") == false)
            {
                break;
            }

            Lucene.Store.Directory dir = NewDirectory();
            RandomIndexWriter w = new RandomIndexWriter(Random(), dir);
            BytesRef bytes = NewBytesRef(new byte[1 << i], 0, 1 << i);
            for (int j = 0; j < 4; j++)
            {
                Lucene.Document.Document subdoc = new Lucene.Document.Document();
                subdoc.Add(new BinaryDocValuesField("field", bytes));
                w.AddDocument(subdoc);
            }

            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StoredField("id", "5"));
            doc.Add(new BinaryDocValuesField("field", NewBytesRef()));
            w.AddDocument(doc);
            IndexReader r = w.GetReader();
            w.Dispose();
            BinaryDocValues values = MultiDocValues.GetBinaryValues(r, "field");
            for (int j = 0; j < 5; j++)
            {
                AssertEquals(j, values.NextDoc());
                BytesRef result = values.BinaryValue();
                AssertTrue(result.length == 0 || result.length == 1 << i);
            }

            r.Dispose();
            dir.Dispose();
        }
    }

    public virtual void TestOneSortedNumber()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedNumericDocValuesField("dv", 5));
        writer.AddDocument(doc);
        writer.Dispose();
        // Now search the index:
        IndexReader reader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory));
        if (Asserts.Enabled && !(reader.Leaves().Count == 1))
            throw new InvalidOperationException("reader.Leaves().Count==1");
        SortedNumericDocValues dv = reader.Leaves()[0].Reader().GetSortedNumericDocValues("dv");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(1, dv.DocValueCount());
        AssertEquals(5, dv.NextValue());
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestOneSortedNumberOneMissing()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, new Lucene.Index.IndexWriterConfig(null));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedNumericDocValuesField("dv", 5));
        writer.AddDocument(doc);
        writer.AddDocument(new Lucene.Document.Document());
        writer.Dispose();
        // Now search the index:
        IndexReader reader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory));
        if (Asserts.Enabled && !(reader.Leaves().Count == 1))
            throw new InvalidOperationException("reader.Leaves().Count==1");
        SortedNumericDocValues dv = reader.Leaves()[0].Reader().GetSortedNumericDocValues("dv");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(1, dv.DocValueCount());
        AssertEquals(5, dv.NextValue());
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestNumberMergeAwayAllValues()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.NO));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(new NumericDocValuesField("field", 5));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        NumericDocValues dv = GetOnlyLeafReader(ireader).GetNumericDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestTwoSortedNumber()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedNumericDocValuesField("dv", 11));
        doc.Add(new SortedNumericDocValuesField("dv", -5));
        writer.AddDocument(doc);
        writer.Dispose();
        // Now search the index:
        IndexReader reader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory));
        if (Asserts.Enabled && !(reader.Leaves().Count == 1))
            throw new InvalidOperationException("reader.Leaves().Count==1");
        SortedNumericDocValues dv = reader.Leaves()[0].Reader().GetSortedNumericDocValues("dv");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(2, dv.DocValueCount());
        AssertEquals(-5, dv.NextValue());
        AssertEquals(11, dv.NextValue());
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestTwoSortedNumberSameValue()
    {
        Lucene.Store.Directory directory = NewDirectory();
        RandomIndexWriter writer = new RandomIndexWriter(Random(), directory);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedNumericDocValuesField("dv", 11));
        doc.Add(new SortedNumericDocValuesField("dv", 11));
        writer.AddDocument(doc);
        writer.Dispose();
        // Now search the index:
        IndexReader reader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory));
        if (Asserts.Enabled && !(reader.Leaves().Count == 1))
            throw new InvalidOperationException("reader.Leaves().Count==1");
        SortedNumericDocValues dv = reader.Leaves()[0].Reader().GetSortedNumericDocValues("dv");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(2, dv.DocValueCount());
        AssertEquals(11, dv.NextValue());
        AssertEquals(11, dv.NextValue());
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestTwoSortedNumberOneMissing()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, new Lucene.Index.IndexWriterConfig(null));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedNumericDocValuesField("dv", 11));
        doc.Add(new SortedNumericDocValuesField("dv", -5));
        writer.AddDocument(doc);
        writer.AddDocument(new Lucene.Document.Document());
        writer.Dispose();
        // Now search the index:
        IndexReader reader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory));
        if (Asserts.Enabled && !(reader.Leaves().Count == 1))
            throw new InvalidOperationException("reader.Leaves().Count==1");
        SortedNumericDocValues dv = reader.Leaves()[0].Reader().GetSortedNumericDocValues("dv");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(2, dv.DocValueCount());
        AssertEquals(-5, dv.NextValue());
        AssertEquals(11, dv.NextValue());
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedNumberMerge()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig(null);
        iwc.SetMergePolicy(NewLogMergePolicy());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, iwc);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new SortedNumericDocValuesField("dv", 11));
        writer.AddDocument(doc);
        writer.Commit();
        doc = new Lucene.Document.Document();
        doc.Add(new SortedNumericDocValuesField("dv", -5));
        writer.AddDocument(doc);
        writer.ForceMerge(1);
        writer.Dispose();
        // Now search the index:
        IndexReader reader = MaybeWrapWithMergingReader(DirectoryReader.Open(directory));
        if (Asserts.Enabled && !(reader.Leaves().Count == 1))
            throw new InvalidOperationException("reader.Leaves().Count==1");
        SortedNumericDocValues dv = reader.Leaves()[0].Reader().GetSortedNumericDocValues("dv");
        AssertEquals(0, dv.NextDoc());
        AssertEquals(1, dv.DocValueCount());
        AssertEquals(11, dv.NextValue());
        AssertEquals(1, dv.NextDoc());
        AssertEquals(1, dv.DocValueCount());
        AssertEquals(-5, dv.NextValue());
        reader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedNumberMergeAwayAllValues()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "0", Field.Store.NO));
        iwriter.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(new SortedNumericDocValuesField("field", 5));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedNumericDocValues dv = GetOnlyLeafReader(ireader).GetSortedNumericDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedEnumAdvanceIndependently()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        SortedDocValuesField field = new SortedDocValuesField("field", NewBytesRef("2"));
        doc.Add(field);
        iwriter.AddDocument(doc);
        field.SetBytesValue(NewBytesRef("1"));
        iwriter.AddDocument(doc);
        field.SetBytesValue(NewBytesRef("3"));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedDocValues dv = GetOnlyLeafReader(ireader).GetSortedDocValues("field");
        DoTestSortedSetEnumAdvanceIndependently(DocValues.Singleton(dv));
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestSortedSetEnumAdvanceIndependently()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        SortedSetDocValuesField field1 = new SortedSetDocValuesField("field", NewBytesRef("2"));
        SortedSetDocValuesField field2 = new SortedSetDocValuesField("field", NewBytesRef("3"));
        doc.Add(field1);
        doc.Add(field2);
        iwriter.AddDocument(doc);
        field1.SetBytesValue(NewBytesRef("1"));
        iwriter.AddDocument(doc);
        field2.SetBytesValue(NewBytesRef("2"));
        iwriter.AddDocument(doc);
        iwriter.Commit();
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedSetDocValues dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field");
        DoTestSortedSetEnumAdvanceIndependently(dv);
        ireader.Dispose();
        directory.Dispose();
    }

    protected virtual void DoTestSortedSetEnumAdvanceIndependently(SortedSetDocValues dv)
    {
        if (dv.GetValueCount() < 2)
        {
            return;
        }

        IList<BytesRef> terms = new List<BytesRef>();
        Lucene.Index.TermsEnum te = dv.TermsEnum();
        terms.Add(BytesRef.DeepCopyOf(te.Next()));
        terms.Add(BytesRef.DeepCopyOf(te.Next()));
        // Make sure that calls to next() does not modify the term of the other enum
        Lucene.Index.TermsEnum enum1 = dv.TermsEnum();
        Lucene.Index.TermsEnum enum2 = dv.TermsEnum();
        BytesRefBuilder term1 = new BytesRefBuilder();
        BytesRefBuilder term2 = new BytesRefBuilder();
        term1.CopyBytes(enum1.Next());
        term2.CopyBytes(enum2.Next());
        term1.CopyBytes(enum1.Next());
        AssertEquals(term1.Get(), enum1.Term());
        AssertEquals(term2.Get(), enum2.Term());
        // Same for seekCeil
        enum1 = dv.TermsEnum();
        enum2 = dv.TermsEnum();
        term1 = new BytesRefBuilder();
        term2 = new BytesRefBuilder();
        term2.CopyBytes(enum2.Next());
        BytesRefBuilder seekTerm = new BytesRefBuilder();
        seekTerm.Append(terms[0]);
        seekTerm.Append((byte)(0));
        enum1.SeekCeil(seekTerm.Get());
        term1.CopyBytes(enum1.Term());
        AssertEquals(term1.Get(), enum1.Term());
        AssertEquals(term2.Get(), enum2.Term());
        // Same for seekCeil on an exact value
        enum1 = dv.TermsEnum();
        enum2 = dv.TermsEnum();
        term1 = new BytesRefBuilder();
        term2 = new BytesRefBuilder();
        term2.CopyBytes(enum2.Next());
        enum1.SeekCeil(terms[1]);
        term1.CopyBytes(enum1.Term());
        AssertEquals(term1.Get(), enum1.Term());
        AssertEquals(term2.Get(), enum2.Term());
        // Same for seekExact
        enum1 = dv.TermsEnum();
        enum2 = dv.TermsEnum();
        term1 = new BytesRefBuilder();
        term2 = new BytesRefBuilder();
        term2.CopyBytes(enum2.Next());
        bool found = enum1.SeekExact(terms[1]);
        AssertTrue(found);
        term1.CopyBytes(enum1.Term());
        // Same for seek by ord
        enum1 = dv.TermsEnum();
        enum2 = dv.TermsEnum();
        term1 = new BytesRefBuilder();
        term2 = new BytesRefBuilder();
        term2.CopyBytes(enum2.Next());
        enum1.SeekExact(1);
        term1.CopyBytes(enum1.Term());
        AssertEquals(term1.Get(), enum1.Term());
        AssertEquals(term2.Get(), enum2.Term());
    }

    // same as testSortedMergeAwayAllValues but on more than 1024 docs to have sparse encoding on
    public virtual void TestSortedMergeAwayAllValuesLargeSegment()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(new SortedDocValuesField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        int numEmptyDocs = AtLeast(1024);
        for (int i = 0; i < numEmptyDocs; ++i)
        {
            iwriter.AddDocument(new Lucene.Document.Document());
        }

        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedDocValues dv = GetOnlyLeafReader(ireader).GetSortedDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        Lucene.Index.TermsEnum termsEnum = dv.TermsEnum();
        AssertFalse(termsEnum.SeekExact(new BytesRef("lucene")));
        AssertEquals(SeekStatus.END, termsEnum.SeekCeil(new BytesRef("lucene")));
        AssertEquals(-1, dv.LookupTerm(new BytesRef("lucene")));
        ireader.Dispose();
        directory.Dispose();
    }

    // same as testSortedSetMergeAwayAllValues but on more than 1024 docs to have sparse encoding on
    public virtual void TestSortedSetMergeAwayAllValuesLargeSegment()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(new SortedSetDocValuesField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        int numEmptyDocs = AtLeast(1024);
        for (int i = 0; i < numEmptyDocs; ++i)
        {
            iwriter.AddDocument(new Lucene.Document.Document());
        }

        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedSetDocValues dv = GetOnlyLeafReader(ireader).GetSortedSetDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        Lucene.Index.TermsEnum termsEnum = dv.TermsEnum();
        AssertFalse(termsEnum.SeekExact(new BytesRef("lucene")));
        AssertEquals(SeekStatus.END, termsEnum.SeekCeil(new BytesRef("lucene")));
        AssertEquals(-1, dv.LookupTerm(new BytesRef("lucene")));
        ireader.Dispose();
        directory.Dispose();
    }

    // same as testNumericMergeAwayAllValues but on more than 1024 docs to have sparse encoding on
    public virtual void TestNumericMergeAwayAllValuesLargeSegment()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(new NumericDocValuesField("field", 42L));
        iwriter.AddDocument(doc);
        int numEmptyDocs = AtLeast(1024);
        for (int i = 0; i < numEmptyDocs; ++i)
        {
            iwriter.AddDocument(new Lucene.Document.Document());
        }

        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        NumericDocValues dv = GetOnlyLeafReader(ireader).GetNumericDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        ireader.Dispose();
        directory.Dispose();
    }

    // same as testSortedNumericMergeAwayAllValues but on more than 1024 docs to have sparse encoding
    // on
    public virtual void TestSortedNumericMergeAwayAllValuesLargeSegment()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(new SortedNumericDocValuesField("field", 42L));
        iwriter.AddDocument(doc);
        int numEmptyDocs = AtLeast(1024);
        for (int i = 0; i < numEmptyDocs; ++i)
        {
            iwriter.AddDocument(new Lucene.Document.Document());
        }

        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        SortedNumericDocValues dv = GetOnlyLeafReader(ireader).GetSortedNumericDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        ireader.Dispose();
        directory.Dispose();
    }

    // same as testBinaryMergeAwayAllValues but on more than 1024 docs to have sparse encoding on
    public virtual void TestBinaryMergeAwayAllValuesLargeSegment()
    {
        Lucene.Store.Directory directory = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig iwconfig = NewIndexWriterConfig(analyzer);
        iwconfig.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter iwriter = new RandomIndexWriter(Random(), directory, iwconfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.NO));
        doc.Add(new BinaryDocValuesField("field", NewBytesRef("hello")));
        iwriter.AddDocument(doc);
        int numEmptyDocs = AtLeast(1024);
        for (int i = 0; i < numEmptyDocs; ++i)
        {
            iwriter.AddDocument(new Lucene.Document.Document());
        }

        iwriter.Commit();
        iwriter.DeleteDocuments(new Term("id", "1"));
        iwriter.ForceMerge(1);
        Lucene.Index.DirectoryReader ireader = iwriter.GetReader();
        iwriter.Dispose();
        BinaryDocValues dv = GetOnlyLeafReader(ireader).GetBinaryDocValues("field");
        AssertEquals(NO_MORE_DOCS, dv.NextDoc());
        ireader.Dispose();
        directory.Dispose();
    }

    public virtual void TestRandomAdvanceNumeric()
    {
        long longRange;
        if (Random().NextBoolean())
        {
            longRange = TestUtil.NextInt(Random(), 1, 1024);
        }
        else
        {
            longRange = TestUtil.NextLong(Random(), 1, long.MaxValue);
        }

        DoTestRandomAdvance(new AnonymousFieldCreator(longRange));
    }

    private sealed class AnonymousFieldCreator : FieldCreator
    {
        private long longRange;

        public AnonymousFieldCreator(long longRange)
        {
            this.longRange = longRange;
        }

        public Lucene.Document.Field Next()
        {
            return new NumericDocValuesField("field", TestUtil.NextLong(Random(), 0, longRange));
        }

        public DocIdSetIterator GetEnumerator(IndexReader r)
        {
            return MultiDocValues.GetNumericValues(r, "field");
        }
    }

    public virtual void TestRandomAdvanceBinary()
    {
        DoTestRandomAdvance(new AnonymousFieldCreator1());
    }

    private sealed class AnonymousFieldCreator1 : FieldCreator
    {
        public Lucene.Document.Field Next()
        {
            byte[] bytes = new byte[Random().NextInt(10)];
            Random().NextBytes(bytes);
            return new BinaryDocValuesField("field", NewBytesRef(bytes));
        }

        public DocIdSetIterator GetEnumerator(IndexReader r)
        {
            return MultiDocValues.GetBinaryValues(r, "field");
        }
    }

    /// <summary>
    /// Tests where a DVField uses a high number of packed bits to store its ords. See:
    /// https://issues.apache.org/jira/browse/LUCENE-10159
    /// </summary>
    [Nightly]
    public virtual void TestHighOrdsSortedSetDV()
    {
        AssumeFalse("This test with SimpleTextCodec requires a lot of memory", GetCodec() is SimpleTextCodec);
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig iwc = new Lucene.Index.IndexWriterConfig();
        iwc.SetRAMBufferSizeMB(8 + Random().NextInt(64));
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc);
        // many docs with some of them have very high ords
        int numDocs = 20000 + Random().NextInt(10000);
        for (int i = 1; i < numDocs; i++)
        {
            int numOrds;
            if (Random().NextInt(100) <= 5)
            {
                numOrds = 1000 + Random().NextInt(500);
            }
            else
            {
                numOrds = Random().NextInt(10);
            }

            Lucene.Document.Document doc = new Lucene.Document.Document();
            for (int ord = 0; ord < numOrds; ord++)
            {
                doc.Add(new SortedSetDocValuesField("sorted_set_dv", TestUtil.RandomBinaryTerm(Random(), 2)));
            }

            writer.AddDocument(doc);
        }

        writer.ForceMerge(1, true);
        using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
        {
            TestUtil.CheckReader(reader);
        }

        IOUtils.Dispose(writer, dir);
    }

    private interface FieldCreator
    {
        Lucene.Document.Field Next();
        DocIdSetIterator GetEnumerator(IndexReader r);
    }

    private void DoTestRandomAdvance(FieldCreator fieldCreator)
    {
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Store.Directory directory = NewDirectory();
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        conf.SetMergePolicy(NewLogMergePolicy());
        RandomIndexWriter w = new RandomIndexWriter(Random(), directory, conf);
        int numChunks = AtLeast(10);
        int id = 0;
        HashSet<int> missingSet = new HashSet<int>();
        for (int i = 0; i < numChunks; i++)
        {
            // change sparseness for each chunk
            double sparseChance = Random().NextDouble();
            int docCount = AtLeast(101);
            for (int j = 0; j < docCount; j++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(new StoredField("id", id));
                if (Random().NextDouble() > sparseChance)
                {
                    doc.Add(fieldCreator.Next());
                }
                else
                {
                    missingSet.Add(id);
                }

                id++;
                w.AddDocument(doc);
            }
        }

        if (Random().NextBoolean())
        {
            w.ForceMerge(1);
        }

        // Now search the index:
        IndexReader r = w.GetReader();
        StoredFields storedFields = r.StoredFields();
        Lucene.Util.BitSet missing = new FixedBitSet(r.MaxDoc());
        for (int docID = 0; docID < r.MaxDoc(); docID++)
        {
            Lucene.Document.Document doc = storedFields.Document(docID);
            if (missingSet.Contains(doc.GetField("id").NumericValue()))
            {
                missing.Set(docID);
            }
        }

        int numIters = AtLeast(3);
        for (int iter = 0; iter < numIters; iter++)
        {
            DocIdSetIterator values = fieldCreator.GetEnumerator(r);
            AssertEquals(-1, values.DocID());
            while (true)
            {
                int docID;
                if (Random().NextBoolean())
                {
                    docID = values.NextDoc();
                }
                else
                {
                    int range;
                    if (Random().NextInt(10) == 7)
                    {
                        // big jump
                        range = r.MaxDoc() - values.DocID();
                    }
                    else
                    {
                        // small jump
                        range = 25;
                    }

                    int inc = TestUtil.NextInt(Random(), 1, range);
                    docID = values.Advance(values.DocID() + inc);
                }

                if (docID == NO_MORE_DOCS)
                {
                    break;
                }

                AssertFalse(missing[docID]);
            }
        }

        IOUtils.Dispose(r, w, directory);
    }

    protected virtual bool CodecAcceptsHugeBinaryValues(string field)
    {
        return true;
    }
}
