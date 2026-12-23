using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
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
using static System.MatcherAssert;
using static System.MatcherAssert.Matchers;

namespace Lucene.Index;
public class TestSoftDeletesDirectoryReaderWrapper : LuceneTestCase
{
    public virtual void TestDropFullyDeletedSegments()
    {
        Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        string softDeletesField = "soft_delete";
        indexWriterConfig.SetSoftDeletesField(softDeletesField);
        indexWriterConfig.SetMergePolicy(new SoftDeletesRetentionMergePolicy(softDeletesField, () => MatchAllDocsQuery.INSTANCE, NoMergePolicy.INSTANCE));
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, indexWriterConfig))
        {
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("id", "1", Field.Store.YES));
            doc.Add(new StringField("version", "1", Field.Store.YES));
            writer.AddDocument(doc);
            writer.Commit();
            doc = new Lucene.Document.Document();
            doc.Add(new StringField("id", "2", Field.Store.YES));
            doc.Add(new StringField("version", "1", Field.Store.YES));
            writer.AddDocument(doc);
            writer.Commit();
            using (Lucene.Index.DirectoryReader reader = new SoftDeletesDirectoryReaderWrapper(DirectoryReader.Open(dir), softDeletesField))
            {
                AssertEquals(2, reader.Leaves().Count);
                AssertEquals(2, reader.NumDocs());
                AssertEquals(2, reader.MaxDoc());
                AssertEquals(0, reader.NumDeletedDocs());
            }

            writer.UpdateDocValues(new Term("id", "1"), new NumericDocValuesField(softDeletesField, 1));
            writer.Commit();
            using (Lucene.Index.DirectoryReader reader = new SoftDeletesDirectoryReaderWrapper(DirectoryReader.Open(writer), softDeletesField))
            {
                AssertEquals(1, reader.NumDocs());
                AssertEquals(1, reader.MaxDoc());
                AssertEquals(0, reader.NumDeletedDocs());
                AssertEquals(1, reader.Leaves().Count);
            }

            using (Lucene.Index.DirectoryReader reader = new SoftDeletesDirectoryReaderWrapper(DirectoryReader.Open(dir), softDeletesField))
            {
                AssertEquals(1, reader.NumDocs());
                AssertEquals(1, reader.MaxDoc());
                AssertEquals(0, reader.NumDeletedDocs());
                AssertEquals(1, reader.Leaves().Count);
            }

            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir))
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        string softDeletesField = "soft_delete";
        indexWriterConfig.SetSoftDeletesField(softDeletesField);
        indexWriterConfig.SetMergePolicy(NoMergePolicy.INSTANCE);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, indexWriterConfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Commit();
        Lucene.Index.DirectoryReader reader = new SoftDeletesDirectoryReaderWrapper(DirectoryReader.Open(dir), softDeletesField);
        AssertEquals(2, reader.NumDocs());
        AssertEquals(2, reader.MaxDoc());
        AssertEquals(0, reader.NumDeletedDocs());
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "2", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "3", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Commit();
        Lucene.Index.DirectoryReader newReader = DirectoryReader.OpenIfChanged(reader);
        AssertNotSame(newReader, reader);
        reader.Dispose();
        reader = newReader;
        AssertEquals(3, reader.NumDocs());
        AssertEquals(4, reader.MaxDoc());
        AssertEquals(1, reader.NumDeletedDocs());
        doc = new Lucene.Document.Document();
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

    private bool IsWrapped(IndexReader reader)
    {
        return reader is SoftDeletesDirectoryReaderWrapper.SoftDeletesFilterLeafReader || reader is SoftDeletesDirectoryReaderWrapper.SoftDeletesFilterCodecReader;
    }

    public virtual void TestMixSoftAndHardDeletes()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        string softDeletesField = "soft_delete";
        indexWriterConfig.SetSoftDeletesField(softDeletesField);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, indexWriterConfig);
        HashSet<int> uniqueDocs = new HashSet<int>();
        for (int i = 0; i < 100; i++)
        {
            int docId = Random().NextInt(5);
            uniqueDocs.Add(docId);
            Lucene.Document.Document doc = new Lucene.Document.Document();
            doc.Add(new StringField("id", Convert.ToString(docId), Field.Store.YES));
            if (docId % 2 == 0)
            {
                writer.UpdateDocument(new Term("id", Convert.ToString(docId)), doc);
            }
            else
            {
                writer.SoftUpdateDocument(new Term("id", Convert.ToString(docId)), doc, new NumericDocValuesField(softDeletesField, 0));
            }
        }

        writer.Commit();
        writer.Dispose();
        Lucene.Index.DirectoryReader reader = new SoftDeletesDirectoryReaderWrapper(DirectoryReader.Open(dir), softDeletesField);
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
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        string softDeletesField = "soft_delete";
        indexWriterConfig.SetSoftDeletesField(softDeletesField);
        indexWriterConfig.SetMergePolicy(NoMergePolicy.INSTANCE);
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, indexWriterConfig);
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Commit();
        Lucene.Index.DirectoryReader reader = new SoftDeletesDirectoryReaderWrapper(DirectoryReader.Open(dir), softDeletesField);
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
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "2", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "3", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        writer.AddDocument(doc);
        writer.Commit();
        AssertEquals(0, leafCalled.Get());
        AssertEquals(0, dirCalled.Get());
        Lucene.Index.DirectoryReader newReader = DirectoryReader.OpenIfChanged(reader);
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
        Lucene.Index.IndexWriterConfig iwc = NewIndexWriterConfig();
        string softDeletesField = "soft_deletes";
        iwc.SetSoftDeletesField(softDeletesField);
        MergePolicy mergePolicy = iwc.mergePolicy;
        iwc.SetMergePolicy(new SoftDeletesRetentionMergePolicy(softDeletesField, () => MatchAllDocsQuery.INSTANCE, mergePolicy));
        using (Lucene.Store.Directory dir = NewDirectory())
        using (Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, iwc))
        {
            int numDocs = 1 + Random().NextInt(10);
            for (int i = 0; i < numDocs; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                string docId = Convert.ToString(i);
                doc.Add(new StringField("id", docId, Field.Store.YES));
                writer.AddDocument(doc);
            }

            int numDeletes = 1 + Random().NextInt(5);
            for (int i = 0; i < numDeletes; i++)
            {
                Lucene.Document.Document doc = new Lucene.Document.Document();
                string docId = Convert.ToString(Random().NextInt(numDocs));
                doc.Add(new StringField("id", docId, Field.Store.YES));
                writer.SoftUpdateDocument(new Term("id", docId), doc, new NumericDocValuesField(softDeletesField, 0));
            }

            writer.Flush();
            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                SoftDeletesDirectoryReaderWrapper wrapped = new SoftDeletesDirectoryReaderWrapper(reader, softDeletesField);
                int expectedNumDeletes = 0;
                for (int i = 0; i < wrapped.Leaves().Count; i++)
                {
                    expectedNumDeletes += wrapped.Leaves()[i].Reader().NumDeletedDocs();
                }

                AssertEquals(numDocs, wrapped.NumDocs());
                AssertEquals(expectedNumDeletes, wrapped.NumDeletedDocs());
            }

            writer.GetConfig().SetMergePolicy(new SoftDeletesRetentionMergePolicy(softDeletesField, () => MatchNoDocsQuery.INSTANCE, mergePolicy));
            writer.ForceMerge(1);
            using (Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                foreach (LeafReaderContext leafContext in reader.Leaves())
                {
                    AssertThat(leafContext.Reader(), InstanceOf(typeof(SegmentReader)));
                    SegmentReader segmentReader = (SegmentReader)(leafContext.Reader());
                    AssertNull(segmentReader.GetLiveDocs());
                    AssertNull(segmentReader.GetHardLiveDocs());
                }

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