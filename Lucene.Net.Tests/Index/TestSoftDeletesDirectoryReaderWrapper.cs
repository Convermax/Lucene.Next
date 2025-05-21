using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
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
public class TestSoftDeletesDirectoryReaderWrapper : LuceneTestCase
{
    public virtual void TestDropFullyDeletedSegments()
    {
        Org.Apache.Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        string softDeletesField = "soft_delete";
        indexWriterConfig.SetSoftDeletesField(softDeletesField);
        indexWriterConfig.SetMergePolicy(new SoftDeletesRetentionMergePolicy(softDeletesField, MatchAllDocsQuery.New(), NoMergePolicy.INSTANCE));
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, indexWriterConfig))
        {
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", "1", Field.Store.YES));
            doc.Add(new StringField("version", "1", Field.Store.YES));
            writer.AddDocument(doc);
            writer.Commit();
            doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", "2", Field.Store.YES));
            doc.Add(new StringField("version", "1", Field.Store.YES));
            writer.AddDocument(doc);
            writer.Commit();
            using (Org.Apache.Lucene.Index.DirectoryReader reader = new SoftDeletesDirectoryReaderWrapper(DirectoryReader.Open(dir), softDeletesField))
            {
                AssertEquals(2, reader.Leaves().Count);
                AssertEquals(2, reader.NumDocs());
                AssertEquals(2, reader.MaxDoc());
                AssertEquals(0, reader.NumDeletedDocs());
            }

            writer.UpdateDocValues(new Term("id", "1"), new NumericDocValuesField(softDeletesField, 1));
            writer.Commit();
            using (Org.Apache.Lucene.Index.DirectoryReader reader = new SoftDeletesDirectoryReaderWrapper(DirectoryReader.Open(writer), softDeletesField))
            {
                AssertEquals(1, reader.NumDocs());
                AssertEquals(1, reader.MaxDoc());
                AssertEquals(0, reader.NumDeletedDocs());
                AssertEquals(1, reader.Leaves().Count);
            }

            using (Org.Apache.Lucene.Index.DirectoryReader reader = new SoftDeletesDirectoryReaderWrapper(DirectoryReader.Open(dir), softDeletesField))
            {
                AssertEquals(1, reader.NumDocs());
                AssertEquals(1, reader.MaxDoc());
                AssertEquals(0, reader.NumDeletedDocs());
                AssertEquals(1, reader.Leaves().Count);
            }

            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
            {
                AssertEquals(2, reader.NumDocs());
                AssertEquals(2, reader.MaxDoc());
                AssertEquals(0, reader.NumDeletedDocs());
                AssertEquals(2, reader.Leaves().Count);
            }
        }
    }

    public virtual void TestReuseUnchangedLeafReader()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        string softDeletesField = "soft_delete";
        indexWriterConfig.SetSoftDeletesField(softDeletesField);
        indexWriterConfig.SetMergePolicy(NoMergePolicy.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, indexWriterConfig);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Commit();
        Org.Apache.Lucene.Index.DirectoryReader reader = new SoftDeletesDirectoryReaderWrapper(DirectoryReader.Open(dir), softDeletesField);
        AssertEquals(2, reader.NumDocs());
        AssertEquals(2, reader.MaxDoc());
        AssertEquals(0, reader.NumDeletedDocs());
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "2", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "3", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Commit();
        Org.Apache.Lucene.Index.DirectoryReader newReader = DirectoryReader.OpenIfChanged(reader);
        AssertNotSame(newReader, reader);
        reader.Dispose();
        reader = newReader;
        AssertEquals(3, reader.NumDocs());
        AssertEquals(4, reader.MaxDoc());
        AssertEquals(1, reader.NumDeletedDocs());
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "3", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        writer.Commit();
        newReader = DirectoryReader.OpenIfChanged(reader);
        AssertNotSame(newReader, reader);
        AssertEquals(3, newReader.GetSequentialSubReaders().Count);
        AssertEquals(2, reader.GetSequentialSubReaders().Count);
        AssertSame(reader.GetSequentialSubReaders()[0], newReader.GetSequentialSubReaders()[0]);
        AssertNotSame(reader.GetSequentialSubReaders()[1], newReader.GetSequentialSubReaders()[1]);
        AssertTrue(IsWrapped(reader.GetSequentialSubReaders()[0]));
        // last one has no soft deletes
        AssertFalse(IsWrapped(reader.GetSequentialSubReaders()[1]));
        AssertTrue(IsWrapped(newReader.GetSequentialSubReaders()[0]));
        AssertTrue(IsWrapped(newReader.GetSequentialSubReaders()[1]));
        // last one has no soft deletes
        AssertFalse(IsWrapped(newReader.GetSequentialSubReaders()[2]));
        reader.Dispose();
        reader = newReader;
        AssertEquals(3, reader.NumDocs());
        AssertEquals(5, reader.MaxDoc());
        AssertEquals(2, reader.NumDeletedDocs());
        IOUtils.Dispose(reader, writer, dir);
    }

    private bool IsWrapped(LeafReader reader)
    {
        return reader is SoftDeletesDirectoryReaderWrapper.SoftDeletesFilterLeafReader || reader is SoftDeletesDirectoryReaderWrapper.SoftDeletesFilterCodecReader;
    }

    public virtual void TestMixSoftAndHardDeletes()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        string softDeletesField = "soft_delete";
        indexWriterConfig.SetSoftDeletesField(softDeletesField);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, indexWriterConfig);
        HashSet<int> uniqueDocs = new HashSet();
        for (int i = 0; i < 100; i++)
        {
            int docId = Random().NextInt(5);
            uniqueDocs.Add(docId);
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", String.ValueOf(docId), Field.Store.YES));
            if (docId % 2 == 0)
            {
                writer.UpdateDocument(new Term("id", String.ValueOf(docId)), doc);
            }
            else
            {
                writer.SoftUpdateDocument(new Term("id", String.ValueOf(docId)), doc, new NumericDocValuesField(softDeletesField, 0));
            }
        }

        writer.Commit();
        writer.Dispose();
        Org.Apache.Lucene.Index.DirectoryReader reader = new SoftDeletesDirectoryReaderWrapper(DirectoryReader.Open(dir), softDeletesField);
        AssertEquals(uniqueDocs.Count, reader.NumDocs());
        IndexSearcher searcher = new IndexSearcher(reader);
        foreach (int docId in uniqueDocs)
        {
            AssertEquals(1, searcher.Count(new TermQuery(new Term("id", docId.ToString()))));
        }

        IOUtils.Dispose(reader, dir);
    }

    public virtual void TestReaderCacheKey()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        string softDeletesField = "soft_delete";
        indexWriterConfig.SetSoftDeletesField(softDeletesField);
        indexWriterConfig.SetMergePolicy(NoMergePolicy.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, indexWriterConfig);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Commit();
        Org.Apache.Lucene.Index.DirectoryReader reader = new SoftDeletesDirectoryReaderWrapper(DirectoryReader.Open(dir), softDeletesField);
        IndexReader.CacheHelper readerCacheHelper = reader.Leaves()[0].Reader().GetReaderCacheHelper();
        AtomicInt32 leafCalled = new AtomicInt32(0);
        AtomicInt32 dirCalled = new AtomicInt32(0);
        readerCacheHelper.AddClosedListener(((key) =>
        {
            leafCalled.IncrementAndGet();
            AssertSame(key, readerCacheHelper.GetKey());
        }));
        IndexReader.CacheHelper dirReaderCacheHelper = reader.GetReaderCacheHelper();
        dirReaderCacheHelper.AddClosedListener(((key) =>
        {
            dirCalled.IncrementAndGet();
            AssertSame(key, dirReaderCacheHelper.GetKey());
        }));
        AssertEquals(2, reader.NumDocs());
        AssertEquals(2, reader.MaxDoc());
        AssertEquals(0, reader.NumDeletedDocs());
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "2", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "3", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Commit();
        AssertEquals(0, leafCalled.Get());
        AssertEquals(0, dirCalled.Get());
        Org.Apache.Lucene.Index.DirectoryReader newReader = DirectoryReader.OpenIfChanged(reader);
        AssertEquals(0, leafCalled.Get());
        AssertEquals(0, dirCalled.Get());
        AssertNotSame(newReader.GetReaderCacheHelper().GetKey(), reader.GetReaderCacheHelper().GetKey());
        AssertNotSame(newReader, reader);
        reader.Dispose();
        reader = newReader;
        AssertEquals(1, dirCalled.Get());
        AssertEquals(1, leafCalled.Get());
        IOUtils.Dispose(reader, writer, dir);
    }

    public virtual void TestAvoidWrappingReadersWithoutSoftDeletes()
    {
        Org.Apache.Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        string softDeletesField = "soft_deletes";
        iwc.SetSoftDeletesField(softDeletesField);
        MergePolicy mergePolicy = iwc.mergePolicy;
        iwc.SetMergePolicy(new SoftDeletesRetentionMergePolicy(softDeletesField, MatchAllDocsQuery.New(), mergePolicy));
        using (Org.Apache.Lucene.Store.Directory dir = NewDirectory())
        using (Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, iwc))
        {
            int numDocs = 1 + Random().NextInt(10);
            for (int i = 0; i < numDocs; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                string docId = Convert.ToString(i);
                doc.Add(new StringField("id", docId, Field.Store.YES));
                writer.AddDocument(doc);
            }

            int numDeletes = 1 + Random().NextInt(5);
            for (int i = 0; i < numDeletes; i++)
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                string docId = Convert.ToString(Random().NextInt(numDocs));
                doc.Add(new StringField("id", docId, Field.Store.YES));
                writer.SoftUpdateDocument(new Term("id", docId), doc, new NumericDocValuesField(softDeletesField, 0));
            }

            writer.Flush();
            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                SoftDeletesDirectoryReaderWrapper wrapped = new SoftDeletesDirectoryReaderWrapper(reader, softDeletesField);
                AssertEquals(numDocs, wrapped.NumDocs());
                AssertEquals(numDeletes, wrapped.NumDeletedDocs());
            }

            writer.GetConfig().SetMergePolicy(new SoftDeletesRetentionMergePolicy(softDeletesField, MatchNoDocsQuery.New(), mergePolicy));
            writer.ForceMerge(1);
            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                SoftDeletesDirectoryReaderWrapper wrapped = new SoftDeletesDirectoryReaderWrapper(reader, softDeletesField);
                AssertEquals(numDocs, wrapped.NumDocs());
                AssertEquals(0, wrapped.NumDeletedDocs());
                foreach (LeafReaderContext leaf in wrapped.Leaves())
                {
                    AssertThat(leaf.Reader(), InstanceOf(typeof(SegmentReader)));
                }
            }
        }
    }
}