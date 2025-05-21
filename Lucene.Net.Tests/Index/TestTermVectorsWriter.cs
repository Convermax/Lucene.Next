using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Analysis;
using Org.Apache.Lucene.Tests.Index;
using Org.Apache.Lucene.Tests.Store;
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
public class TestTermVectorsWriter : LuceneTestCase
{
    // LUCENE-1442
    public virtual void TestDoubleOffsetCounting()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(StringField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorOffsets(true);
        Org.Apache.Lucene.Document.Field f = NewField("field", "abcd", customType);
        doc.Add(f);
        doc.Add(f);
        Org.Apache.Lucene.Document.Field f2 = NewField("field", "", customType);
        doc.Add(f2);
        doc.Add(f);
        w.AddDocument(doc);
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        Terms vector = r.TermVectors()[0].Terms("field");
        AssertNotNull(vector);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = vector.GetEnumerator();
        AssertNotNull(termsEnum.Next());
        AssertEquals("", termsEnum.Term().Utf8ToString());
        // Token "" occurred once
        AssertEquals(1, termsEnum.TotalTermFreq());
        PostingsEnum dpEnum = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        dpEnum.NextPosition();
        AssertEquals(8, dpEnum.StartOffset());
        AssertEquals(8, dpEnum.EndOffset());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dpEnum.NextDoc());
        // Token "abcd" occurred three times
        AssertEquals(new BytesRef("abcd"), termsEnum.Next());
        dpEnum = termsEnum.Postings(dpEnum, PostingsEnum.ALL);
        AssertEquals(3, termsEnum.TotalTermFreq());
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        dpEnum.NextPosition();
        AssertEquals(0, dpEnum.StartOffset());
        AssertEquals(4, dpEnum.EndOffset());
        dpEnum.NextPosition();
        AssertEquals(4, dpEnum.StartOffset());
        AssertEquals(8, dpEnum.EndOffset());
        dpEnum.NextPosition();
        AssertEquals(8, dpEnum.StartOffset());
        AssertEquals(12, dpEnum.EndOffset());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dpEnum.NextDoc());
        AssertNull(termsEnum.Next());
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-1442
    public virtual void TestDoubleOffsetCounting2()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorOffsets(true);
        Org.Apache.Lucene.Document.Field f = NewField("field", "abcd", customType);
        doc.Add(f);
        doc.Add(f);
        w.AddDocument(doc);
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = r.TermVectors()[0].Terms("field").GetEnumerator();
        AssertNotNull(termsEnum.Next());
        PostingsEnum dpEnum = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertEquals(2, termsEnum.TotalTermFreq());
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        dpEnum.NextPosition();
        AssertEquals(0, dpEnum.StartOffset());
        AssertEquals(4, dpEnum.EndOffset());
        dpEnum.NextPosition();
        AssertEquals(5, dpEnum.StartOffset());
        AssertEquals(9, dpEnum.EndOffset());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dpEnum.NextDoc());
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-1448
    public virtual void TestEndOffsetPositionCharAnalyzer()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorOffsets(true);
        Org.Apache.Lucene.Document.Field f = NewField("field", "abcd   ", customType);
        doc.Add(f);
        doc.Add(f);
        w.AddDocument(doc);
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = r.TermVectors()[0].Terms("field").GetEnumerator();
        AssertNotNull(termsEnum.Next());
        PostingsEnum dpEnum = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertEquals(2, termsEnum.TotalTermFreq());
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        dpEnum.NextPosition();
        AssertEquals(0, dpEnum.StartOffset());
        AssertEquals(4, dpEnum.EndOffset());
        dpEnum.NextPosition();
        AssertEquals(8, dpEnum.StartOffset());
        AssertEquals(12, dpEnum.EndOffset());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dpEnum.NextDoc());
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-1448
    public virtual void TestEndOffsetPositionWithCachingTokenFilter()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Analyzer analyzer = new MockAnalyzer(Random());
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(analyzer));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        using (TokenStream stream = new CachingTokenFilter(analyzer.TokenStream("field", "abcd   ")))
        {
            FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
            customType.SetStoreTermVectors(true);
            customType.SetStoreTermVectorPositions(true);
            customType.SetStoreTermVectorOffsets(true);
            Org.Apache.Lucene.Document.Field f = new Org.Apache.Lucene.Document.Field("field", stream, customType);
            doc.Add(f);
            doc.Add(f);
            w.AddDocument(doc);
        }

        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = r.TermVectors()[0].Terms("field").GetEnumerator();
        AssertNotNull(termsEnum.Next());
        PostingsEnum dpEnum = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertEquals(2, termsEnum.TotalTermFreq());
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        dpEnum.NextPosition();
        AssertEquals(0, dpEnum.StartOffset());
        AssertEquals(4, dpEnum.EndOffset());
        dpEnum.NextPosition();
        AssertEquals(8, dpEnum.StartOffset());
        AssertEquals(12, dpEnum.EndOffset());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dpEnum.NextDoc());
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-1448
    public virtual void TestEndOffsetPositionStopFilter()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random(), MockTokenizer.SIMPLE, true, MockTokenFilter.ENGLISH_STOPSET)));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorOffsets(true);
        Org.Apache.Lucene.Document.Field f = NewField("field", "abcd the", customType);
        doc.Add(f);
        doc.Add(f);
        w.AddDocument(doc);
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = r.TermVectors()[0].Terms("field").GetEnumerator();
        AssertNotNull(termsEnum.Next());
        PostingsEnum dpEnum = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertEquals(2, termsEnum.TotalTermFreq());
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        dpEnum.NextPosition();
        AssertEquals(0, dpEnum.StartOffset());
        AssertEquals(4, dpEnum.EndOffset());
        dpEnum.NextPosition();
        AssertEquals(9, dpEnum.StartOffset());
        AssertEquals(13, dpEnum.EndOffset());
        AssertEquals(DocIdSetIterator.NO_MORE_DOCS, dpEnum.NextDoc());
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-1448
    public virtual void TestEndOffsetPositionStandard()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorOffsets(true);
        Org.Apache.Lucene.Document.Field f = NewField("field", "abcd the  ", customType);
        Org.Apache.Lucene.Document.Field f2 = NewField("field", "crunch man", customType);
        doc.Add(f);
        doc.Add(f2);
        w.AddDocument(doc);
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = r.TermVectors()[0].Terms("field").GetEnumerator();
        AssertNotNull(termsEnum.Next());
        PostingsEnum dpEnum = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        dpEnum.NextPosition();
        AssertEquals(0, dpEnum.StartOffset());
        AssertEquals(4, dpEnum.EndOffset());
        AssertNotNull(termsEnum.Next());
        dpEnum = termsEnum.Postings(dpEnum, PostingsEnum.ALL);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        dpEnum.NextPosition();
        AssertEquals(11, dpEnum.StartOffset());
        AssertEquals(17, dpEnum.EndOffset());
        AssertNotNull(termsEnum.Next());
        dpEnum = termsEnum.Postings(dpEnum, PostingsEnum.ALL);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        dpEnum.NextPosition();
        AssertEquals(18, dpEnum.StartOffset());
        AssertEquals(21, dpEnum.EndOffset());
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-1448
    public virtual void TestEndOffsetPositionStandardEmptyField()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorOffsets(true);
        Org.Apache.Lucene.Document.Field f = NewField("field", "", customType);
        Org.Apache.Lucene.Document.Field f2 = NewField("field", "crunch man", customType);
        doc.Add(f);
        doc.Add(f2);
        w.AddDocument(doc);
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = r.TermVectors()[0].Terms("field").GetEnumerator();
        AssertNotNull(termsEnum.Next());
        PostingsEnum dpEnum = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertEquals(1, (int)(termsEnum.TotalTermFreq()));
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        dpEnum.NextPosition();
        AssertEquals(1, dpEnum.StartOffset());
        AssertEquals(7, dpEnum.EndOffset());
        AssertNotNull(termsEnum.Next());
        dpEnum = termsEnum.Postings(dpEnum, PostingsEnum.ALL);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        dpEnum.NextPosition();
        AssertEquals(8, dpEnum.StartOffset());
        AssertEquals(11, dpEnum.EndOffset());
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-1448
    public virtual void TestEndOffsetPositionStandardEmptyField2()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter w = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        customType.SetStoreTermVectorPositions(true);
        customType.SetStoreTermVectorOffsets(true);
        Org.Apache.Lucene.Document.Field f = NewField("field", "abcd", customType);
        doc.Add(f);
        doc.Add(NewField("field", "", customType));
        Org.Apache.Lucene.Document.Field f2 = NewField("field", "crunch", customType);
        doc.Add(f2);
        w.AddDocument(doc);
        w.Dispose();
        IndexReader r = DirectoryReader.Open(dir);
        Org.Apache.Lucene.Index.TermsEnum termsEnum = r.TermVectors()[0].Terms("field").GetEnumerator();
        AssertNotNull(termsEnum.Next());
        PostingsEnum dpEnum = termsEnum.Postings(null, PostingsEnum.ALL);
        AssertEquals(1, (int)(termsEnum.TotalTermFreq()));
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        dpEnum.NextPosition();
        AssertEquals(0, dpEnum.StartOffset());
        AssertEquals(4, dpEnum.EndOffset());
        AssertNotNull(termsEnum.Next());
        dpEnum = termsEnum.Postings(dpEnum, PostingsEnum.ALL);
        AssertTrue(dpEnum.NextDoc() != DocIdSetIterator.NO_MORE_DOCS);
        dpEnum.NextPosition();
        AssertEquals(6, dpEnum.StartOffset());
        AssertEquals(12, dpEnum.EndOffset());
        r.Dispose();
        dir.Dispose();
    }

    // LUCENE-1168
    public virtual void TestTermVectorCorruption()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        for (int iter = 0; iter < 2; iter++)
        {
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergeScheduler(new SerialMergeScheduler()).SetMergePolicy(new LogDocMergePolicy()));
            Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
            FieldType customType = new FieldType();
            customType.SetStored(true);
            Org.Apache.Lucene.Document.Field storedField = NewField("stored", "stored", customType);
            document.Add(storedField);
            writer.AddDocument(document);
            writer.AddDocument(document);
            document = new Org.Apache.Lucene.Document.Document();
            document.Add(storedField);
            FieldType customType2 = new FieldType(StringField.TYPE_NOT_STORED);
            customType2.SetStoreTermVectors(true);
            customType2.SetStoreTermVectorPositions(true);
            customType2.SetStoreTermVectorOffsets(true);
            Org.Apache.Lucene.Document.Field termVectorField = NewField("termVector", "termVector", customType2);
            document.Add(termVectorField);
            writer.AddDocument(document);
            writer.ForceMerge(1);
            writer.Dispose();
            IndexReader reader = DirectoryReader.Open(dir);
            StoredFields storedFields = reader.StoredFields();
            TermVectors termVectors = reader.TermVectors();
            for (int i = 0; i < reader.NumDocs(); i++)
            {
                storedFields.Document(i);
                termVectors[i];
            }

            reader.Dispose();
            writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergeScheduler(new SerialMergeScheduler()).SetMergePolicy(new LogDocMergePolicy()));
            Org.Apache.Lucene.Store.Directory[] indexDirs = new[]
            {
                new MockDirectoryWrapper(Random(), TestUtil.RamCopyOf(dir))
            };
            writer.AddIndexes(indexDirs);
            writer.ForceMerge(1);
            writer.Dispose();
        }

        dir.Dispose();
    }

    // LUCENE-1168
    public virtual void TestTermVectorCorruption2()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        for (int iter = 0; iter < 2; iter++)
        {
            Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergeScheduler(new SerialMergeScheduler()).SetMergePolicy(new LogDocMergePolicy()));
            Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
            FieldType customType = new FieldType();
            customType.SetStored(true);
            Org.Apache.Lucene.Document.Field storedField = NewField("stored", "stored", customType);
            document.Add(storedField);
            writer.AddDocument(document);
            writer.AddDocument(document);
            document = new Org.Apache.Lucene.Document.Document();
            document.Add(storedField);
            FieldType customType2 = new FieldType(StringField.TYPE_NOT_STORED);
            customType2.SetStoreTermVectors(true);
            customType2.SetStoreTermVectorPositions(true);
            customType2.SetStoreTermVectorOffsets(true);
            Org.Apache.Lucene.Document.Field termVectorField = NewField("termVector", "termVector", customType2);
            document.Add(termVectorField);
            writer.AddDocument(document);
            writer.ForceMerge(1);
            writer.Dispose();
            IndexReader reader = DirectoryReader.Open(dir);
            AssertNull(reader.TermVectors()[0]);
            AssertNull(reader.TermVectors()[1]);
            AssertNotNull(reader.TermVectors()[2]);
            reader.Dispose();
        }

        dir.Dispose();
    }

    // LUCENE-1168
    public virtual void TestTermVectorCorruption3()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergeScheduler(new SerialMergeScheduler()).SetMergePolicy(new LogDocMergePolicy()));
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType();
        customType.SetStored(true);
        Org.Apache.Lucene.Document.Field storedField = NewField("stored", "stored", customType);
        document.Add(storedField);
        FieldType customType2 = new FieldType(StringField.TYPE_NOT_STORED);
        customType2.SetStoreTermVectors(true);
        customType2.SetStoreTermVectorPositions(true);
        customType2.SetStoreTermVectorOffsets(true);
        Org.Apache.Lucene.Document.Field termVectorField = NewField("termVector", "termVector", customType2);
        document.Add(termVectorField);
        for (int i = 0; i < 10; i++)
            writer.AddDocument(document);
        writer.Dispose();
        writer = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())).SetMaxBufferedDocs(2).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetMergeScheduler(new SerialMergeScheduler()).SetMergePolicy(new LogDocMergePolicy()));
        for (int i = 0; i < 6; i++)
            writer.AddDocument(document);
        writer.ForceMerge(1);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        StoredFields storedFields = reader.StoredFields();
        TermVectors termVectors = reader.TermVectors();
        for (int i = 0; i < 10; i++)
        {
            termVectors[i];
            storedFields.Document(i);
        }

        reader.Dispose();
        dir.Dispose();
    }

    // LUCENE-1008
    public virtual void TestNoTermVectorAfterTermVector()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        FieldType customType2 = new FieldType(TextField.TYPE_NOT_STORED);
        customType2.SetStoreTermVectors(true);
        customType2.SetStoreTermVectorPositions(true);
        customType2.SetStoreTermVectorOffsets(true);
        document.Add(NewField("tvtest", "a b c", customType2));
        iw.AddDocument(document);
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(NewTextField("tvtest", "x y z", Field.Store.NO));
        iw.AddDocument(document);
        // Make first segment
        iw.Commit();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(NewField("tvtest", "a b c", customType));
        iw.AddDocument(document);
        // Make 2nd segment
        iw.Commit();
        iw.ForceMerge(1);
        iw.Dispose();
        dir.Dispose();
    }

    // LUCENE-1010
    public virtual void TestNoTermVectorAfterTermVectorMerge()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(new MockAnalyzer(Random())));
        Org.Apache.Lucene.Document.Document document = new Org.Apache.Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_NOT_STORED);
        customType.SetStoreTermVectors(true);
        document.Add(NewField("tvtest", "a b c", customType));
        iw.AddDocument(document);
        iw.Commit();
        document = new Org.Apache.Lucene.Document.Document();
        document.Add(NewTextField("tvtest", "x y z", Field.Store.NO));
        iw.AddDocument(document);
        // Make first segment
        iw.Commit();
        iw.ForceMerge(1);
        FieldType customType2 = new FieldType(TextField.TYPE_NOT_STORED);
        customType2.SetStoreTermVectors(true);
        document.Add(NewField("tvtest", "a b c", customType2));
        document = new Org.Apache.Lucene.Document.Document();
        iw.AddDocument(document);
        // Make 2nd segment
        iw.Commit();
        iw.ForceMerge(1);
        iw.Dispose();
        dir.Dispose();
    }

    /// <summary>
    /// In a single doc, for the same field, mix the term vectors up
    /// </summary>
    public virtual void TestInconsistentTermVectorOptions()
    {
        FieldType a, b;
        // no vectors + vectors
        a = new FieldType(TextField.TYPE_NOT_STORED);
        b = new FieldType(TextField.TYPE_NOT_STORED);
        b.SetStoreTermVectors(true);
        DoTestMixup(a, b);
        // vectors + vectors with pos
        a = new FieldType(TextField.TYPE_NOT_STORED);
        a.SetStoreTermVectors(true);
        b = new FieldType(TextField.TYPE_NOT_STORED);
        b.SetStoreTermVectors(true);
        b.SetStoreTermVectorPositions(true);
        DoTestMixup(a, b);
        // vectors + vectors with off
        a = new FieldType(TextField.TYPE_NOT_STORED);
        a.SetStoreTermVectors(true);
        b = new FieldType(TextField.TYPE_NOT_STORED);
        b.SetStoreTermVectors(true);
        b.SetStoreTermVectorOffsets(true);
        DoTestMixup(a, b);
        // vectors with pos + vectors with pos + off
        a = new FieldType(TextField.TYPE_NOT_STORED);
        a.SetStoreTermVectors(true);
        a.SetStoreTermVectorPositions(true);
        b = new FieldType(TextField.TYPE_NOT_STORED);
        b.SetStoreTermVectors(true);
        b.SetStoreTermVectorPositions(true);
        b.SetStoreTermVectorOffsets(true);
        DoTestMixup(a, b);
        // vectors with pos + vectors with pos + pay
        a = new FieldType(TextField.TYPE_NOT_STORED);
        a.SetStoreTermVectors(true);
        a.SetStoreTermVectorPositions(true);
        b = new FieldType(TextField.TYPE_NOT_STORED);
        b.SetStoreTermVectors(true);
        b.SetStoreTermVectorPositions(true);
        b.SetStoreTermVectorPayloads(true);
        DoTestMixup(a, b);
    }

    private void DoTestMixup(FieldType ft1, FieldType ft2)
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        RandomIndexWriter iw = new RandomIndexWriter(Random(), dir);
        // add 3 good docs
        for (int i = 0; i < 3; i++)
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", Convert.ToString(i), Field.Store.NO));
            iw.AddDocument(doc);
        }

        // add broken doc
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new Org.Apache.Lucene.Document.Field("field", "value1", ft1));
        doc.Add(new Org.Apache.Lucene.Document.Field("field", "value2", ft2));
        // ensure broken doc hits exception
        ArgumentException expected = ExpectThrows(typeof(ArgumentException), (() => iw.AddDocument(doc)));
        AssertNotNull(expected.GetMessage());
        MatcherAssert.AssertThat(expected.GetMessage(), AnyOf(StartsWith("all instances of a given field name must have the same term vectors settings"), StartsWith("Inconsistency of field data structures across documents for field [field]")));
        // ensure good docs are still ok
        IndexReader ir = iw.GetReader();
        AssertEquals(3, ir.NumDocs());
        ir.Dispose();
        iw.Dispose();
        dir.Dispose();
    }

    // LUCENE-5611: don't abort segment when term vector settings are wrong
    public virtual void TestNoAbortOnBadTVSettings()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        // Don't use RandomIndexWriter because we want to be sure both docs go to 1 seg:
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = new Org.Apache.Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Org.Apache.Lucene.Index.IndexWriter iw = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        iw.AddDocument(doc);
        FieldType ft = new FieldType(StoredField.TYPE);
        ft.SetStoreTermVectors(true);
        ft.Freeze();
        doc.Add(new Org.Apache.Lucene.Document.Field("field", "value", ft));
        ExpectThrows(typeof(ArgumentException), (() =>
        {
            iw.AddDocument(doc);
        }));
        IndexReader r = DirectoryReader.Open(iw);
        // Make sure the exc didn't lose our first document:
        AssertEquals(1, r.NumDocs());
        iw.Dispose();
        r.Dispose();
        dir.Dispose();
    }
}