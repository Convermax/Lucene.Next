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
public class TestSoftDeletesRetentionMergePolicy : LuceneTestCase
{
    public virtual void TestForceMergeFullyDeleted()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        AtomicBoolean letItGo = new AtomicBoolean(false);
        MergePolicy policy = new SoftDeletesRetentionMergePolicy("soft_delete", (() => letItGo.Get() ? new MatchNoDocsQuery() : new MatchAllDocsQuery()), new LogDocMergePolicy());
        Org.Apache.Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig().SetMergePolicy(policy).SetSoftDeletesField("soft_delete");
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, indexWriterConfig);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new NumericDocValuesField("soft_delete", 1));
        writer.AddDocument(doc);
        writer.Commit();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        doc.Add(new NumericDocValuesField("soft_delete", 1));
        writer.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        {
            AssertEquals(2, reader.Leaves().Count);
            SegmentReader segmentReader = (SegmentReader)(reader.Leaves()[0].Reader());
            AssertTrue(policy.KeepFullyDeletedSegment((() => segmentReader)));
            AssertEquals(0, policy.NumDeletesToMerge(segmentReader.GetSegmentInfo(), 0, (() => segmentReader)));
        }

        {
            SegmentReader segmentReader = (SegmentReader)(reader.Leaves()[1].Reader());
            AssertTrue(policy.KeepFullyDeletedSegment((() => segmentReader)));
            AssertEquals(0, policy.NumDeletesToMerge(segmentReader.GetSegmentInfo(), 0, (() => segmentReader)));
            writer.ForceMerge(1);
            reader.Dispose();
        }

        reader = DirectoryReader.Open(writer);
        {
            AssertEquals(1, reader.Leaves().Count);
            SegmentReader segmentReader = (SegmentReader)(reader.Leaves()[0].Reader());
            AssertEquals(2, reader.MaxDoc());
            AssertTrue(policy.KeepFullyDeletedSegment((() => segmentReader)));
            AssertEquals(0, policy.NumDeletesToMerge(segmentReader.GetSegmentInfo(), 0, (() => segmentReader)));
        }

        // make sure we don't merge this
        writer.ForceMerge(1);
        AssertNull(DirectoryReader.OpenIfChanged(reader));
        // make sure we don't merge this
        writer.ForceMergeDeletes();
        AssertNull(DirectoryReader.OpenIfChanged(reader));
        letItGo.Set(true);
        // make sure we don't merge this
        writer.ForceMergeDeletes();
        Org.Apache.Lucene.Index.DirectoryReader directoryReader = DirectoryReader.OpenIfChanged(reader);
        AssertNotNull(directoryReader);
        AssertEquals(0, directoryReader.NumDeletedDocs());
        AssertEquals(0, directoryReader.MaxDoc());
        IOUtils.Dispose(directoryReader, reader, writer, dir);
    }

    public virtual void TestKeepFullyDeletedSegments()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig().SetMergePolicy(NoMergePolicy.INSTANCE);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, indexWriterConfig);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new NumericDocValuesField("soft_delete", 1));
        writer.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        AssertEquals(1, reader.Leaves().Count);
        MergePolicy policy = new SoftDeletesRetentionMergePolicy("soft_delete", (() => new FieldExistsQuery("keep_around")), NoMergePolicy.INSTANCE);
        AssertFalse(policy.KeepFullyDeletedSegment((() => (SegmentReader)(reader.Leaves()[0].Reader()))));
        reader.Dispose();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new NumericDocValuesField("keep_around", 1));
        doc.Add(new NumericDocValuesField("soft_delete", 1));
        writer.AddDocument(doc);
        Org.Apache.Lucene.Index.DirectoryReader reader1 = DirectoryReader.Open(writer);
        AssertEquals(2, reader1.Leaves().Count);
        AssertFalse(policy.KeepFullyDeletedSegment((() => (SegmentReader)(reader1.Leaves()[0].Reader()))));
        AssertTrue(policy.KeepFullyDeletedSegment((() => (SegmentReader)(reader1.Leaves()[1].Reader()))));
        IOUtils.Dispose(reader1, writer, dir);
    }

    public virtual void TestFieldBasedRetention()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        Instant now = Instant.Now();
        Instant time24HoursAgo = now.Minus(Duration.OfDays(1));
        string softDeletesField = "soft_delete";
        Func<Query> docsOfLast24Hours = (() => LongPoint.NewRangeQuery("creation_date", time24HoursAgo.ToEpochMilli(), now.ToEpochMilli()));
        indexWriterConfig.SetMergePolicy(new SoftDeletesRetentionMergePolicy(softDeletesField, docsOfLast24Hours, new LogDocMergePolicy()));
        indexWriterConfig.SetSoftDeletesField(softDeletesField);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, indexWriterConfig);
        long time28HoursAgo = now.Minus(Duration.OfHours(28)).ToEpochMilli();
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "1", Field.Store.YES));
        doc.Add(new LongPoint("creation_date", time28HoursAgo));
        writer.AddDocument(doc);
        writer.Flush();
        long time26HoursAgo = now.Minus(Duration.OfHours(26)).ToEpochMilli();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "2", Field.Store.YES));
        doc.Add(new LongPoint("creation_date", time26HoursAgo));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        if (Random().NextBoolean())
        {
            writer.Flush();
        }

        long time23HoursAgo = now.Minus(Duration.OfHours(23)).ToEpochMilli();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "3", Field.Store.YES));
        doc.Add(new LongPoint("creation_date", time23HoursAgo));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        if (Random().NextBoolean())
        {
            writer.Flush();
        }

        long time12HoursAgo = now.Minus(Duration.OfHours(12)).ToEpochMilli();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "4", Field.Store.YES));
        doc.Add(new LongPoint("creation_date", time12HoursAgo));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        if (Random().NextBoolean())
        {
            writer.Flush();
        }

        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        doc.Add(new StringField("version", "5", Field.Store.YES));
        doc.Add(new LongPoint("creation_date", now.ToEpochMilli()));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        if (Random().NextBoolean())
        {
            writer.Flush();
        }

        writer.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        AssertEquals(1, reader.NumDocs());
        AssertEquals(3, reader.MaxDoc());
        HashSet<string> versions = new HashSet();
        versions.Add(reader.StoredFields().Document(0, Collections.Singleton("version"))["version"]);
        versions.Add(reader.StoredFields().Document(1, Collections.Singleton("version"))["version"]);
        versions.Add(reader.StoredFields().Document(2, Collections.Singleton("version"))["version"]);
        AssertTrue(versions.Contains("5"));
        AssertTrue(versions.Contains("4"));
        AssertTrue(versions.Contains("3"));
        IOUtils.Dispose(reader, writer, dir);
    }

    public virtual void TestKeepAllDocsAcrossMerges()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        indexWriterConfig.SetMergePolicy(new SoftDeletesRetentionMergePolicy("soft_delete", (() => new MatchAllDocsQuery()), new LogDocMergePolicy()));
        indexWriterConfig.SetSoftDeletesField("soft_delete");
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, indexWriterConfig);
        Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        writer.Commit();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        writer.Commit();
        doc = new Org.Apache.Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        // already deleted
        doc.Add(new NumericDocValuesField("soft_delete", 1));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        writer.Commit();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        AssertEquals(0, reader.NumDocs());
        AssertEquals(3, reader.MaxDoc());
        AssertEquals(0, writer.GetDocStats().numDocs);
        AssertEquals(3, writer.GetDocStats().maxDoc);
        AssertEquals(3, reader.Leaves().Count);
        reader.Dispose();
        writer.ForceMerge(1);
        reader = DirectoryReader.Open(writer);
        AssertEquals(0, reader.NumDocs());
        AssertEquals(3, reader.MaxDoc());
        AssertEquals(0, writer.GetDocStats().numDocs);
        AssertEquals(3, writer.GetDocStats().maxDoc);
        AssertEquals(1, reader.Leaves().Count);
        IOUtils.Dispose(reader, writer, dir);
    }

    /// <summary>
    /// tests soft deletes that carry over deleted documents on merge for history rentention.
    /// </summary>
    public virtual void TestSoftDeleteWithRetention()
    {
        AtomicInt32 seqIds = new AtomicInt32(0);
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        indexWriterConfig.SetMergePolicy(new SoftDeletesRetentionMergePolicy("soft_delete", (() => IntPoint.NewRangeQuery("seq_id", seqIds.IntValue() - 50, int.MaxValue)), indexWriterConfig.GetMergePolicy()));
        indexWriterConfig.SetSoftDeletesField("soft_delete");
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, indexWriterConfig);
        ThreadWrapper[] threads = new ThreadWrapper[2 + Random().NextInt(3)];
        CountDownLatch startLatch = new CountDownLatch(1);
        CountDownLatch started = new CountDownLatch(threads.Length);
        bool updateSeveralDocs = Random().NextBoolean();
        HashSet<string> ids = Collections.SynchronizedSet(new HashSet());
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new ThreadWrapper((() =>
            {
                try
                {
                    started.CountDown();
                    startLatch.Await();
                    for (int d = 0; d < 100; d++)
                    {
                        string id = String.ValueOf(Random().NextInt(10));
                        int seqId = seqIds.IncrementAndGet();
                        if (updateSeveralDocs)
                        {
                            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                            doc.Add(new StringField("id", id, Field.Store.YES));
                            doc.Add(new IntPoint("seq_id", seqId));
                            writer.SoftUpdateDocuments(new Term("id", id), DummyArrays.AsList(doc, doc), new NumericDocValuesField("soft_delete", 1));
                        }
                        else
                        {
                            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                            doc.Add(new StringField("id", id, Field.Store.YES));
                            doc.Add(new IntPoint("seq_id", seqId));
                            writer.SoftUpdateDocument(new Term("id", id), doc, new NumericDocValuesField("soft_delete", 1));
                        }

                        if (Rarely())
                        {
                            writer.Flush();
                        }

                        ids.Add(id);
                    }
                }
                catch (System.IO.IOException e)
                {
                    throw new InvalidOperationException(e);
                }
                catch (InterruptedException e)
                {
                    throw new InvalidOperationException(e);
                }
            }));
            threads[i].Start();
        }

        started.Await();
        startLatch.CountDown();
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i].Join();
        }

        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        IndexSearcher searcher = new IndexSearcher(reader);
        foreach (string id in ids)
        {
            TopDocs topDocs = searcher.Search(new TermQuery(new Term("id", id)), 10);
            if (updateSeveralDocs)
            {
                AssertEquals(2, topDocs.totalHits.Value());
                AssertEquals(Math.Abs(topDocs.scoreDocs[0].doc - topDocs.scoreDocs[1].doc), 1);
            }
            else
            {
                AssertEquals(1, topDocs.totalHits.Value());
            }
        }

        // add a dummy doc to trigger a segment here
        writer.AddDocument(new Org.Apache.Lucene.Document.Document());
        writer.Flush();
        writer.ForceMerge(1);
        Org.Apache.Lucene.Index.DirectoryReader oldReader = reader;
        reader = DirectoryReader.OpenIfChanged(reader, writer);
        if (reader != null)
        {
            oldReader.Dispose();
            AssertNotSame(oldReader, reader);
        }
        else
        {
            reader = oldReader;
        }

        AssertEquals(1, reader.Leaves().Count);
        LeafReaderContext leafReaderContext = reader.Leaves()[0];
        LeafReader leafReader = leafReaderContext.Reader();
        searcher = new IndexSearcher(new AnonymousFilterLeafReader(leafReader));
        TopDocs seq_id = searcher.Search(IntPoint.NewRangeQuery("seq_id", seqIds.IntValue() - 50, int.MaxValue), 10);
        AssertTrue(seq_id.totalHits.Value() + " hits", seq_id.totalHits.Value() >= 50);
        searcher = new IndexSearcher(reader);
        foreach (string id in ids)
        {
            if (updateSeveralDocs)
            {
                AssertEquals(2, searcher.Search(new TermQuery(new Term("id", id)), 10).totalHits.Value());
            }
            else
            {
                AssertEquals(1, searcher.Search(new TermQuery(new Term("id", id)), 10).totalHits.Value());
            }
        }

        IOUtils.Dispose(reader, writer, dir);
    }

    private sealed class AnonymousFilterLeafReader : FilterLeafReader
    {
        public override CacheHelper GetCoreCacheHelper()
        {
            return leafReader.GetCoreCacheHelper();
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return leafReader.GetReaderCacheHelper();
        }

        public override Bits GetLiveDocs()
        {
            return null;
        }

        public override int NumDocs()
        {
            return MaxDoc();
        }
    }

    public virtual void TestForceMergeDeletes()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetSoftDeletesField("soft_delete");
        config.SetMergePolicy(NewMergePolicy(Random(), false)); // no mock MP it might not select segments for force merge
        if (Random().NextBoolean())
        {
            config.SetMergePolicy(new SoftDeletesRetentionMergePolicy("soft_delete", (() => new MatchNoDocsQuery()), config.GetMergePolicy()));
        }

        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, config);
        // The first segment includes d1 and d2
        for (int i = 0; i < 2; i++)
        {
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            d.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
            writer.AddDocument(d);
        }

        writer.Flush();
        // The second segment includes only the tombstone
        Org.Apache.Lucene.Document.Document tombstone = new Org.Apache.Lucene.Document.Document();
        tombstone.Add(new NumericDocValuesField("soft_delete", 1));
        writer.SoftUpdateDocument(new Term("id", "1"), tombstone, new NumericDocValuesField("soft_delete", 1));
        writer.Flush(false, true); // flush pending updates but don't trigger a merge, we run forceMergeDeletes below
        // Now we have have two segments - both having soft-deleted documents.
        // We expect any MP to merge these segments into one segment
        // when calling forceMergeDeletes.
        writer.ForceMergeDeletes(true);
        AssertEquals(1, writer.CloneSegmentInfos().Count);
        AssertEquals(1, writer.GetDocStats().numDocs);
        AssertEquals(1, writer.GetDocStats().maxDoc);
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestDropFullySoftDeletedSegment()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        string softDelete = Random().NextBoolean() ? null : "soft_delete";
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetSoftDeletesField(softDelete);
        config.SetMergePolicy(NewMergePolicy(Random(), true));
        if (softDelete != null && Random().NextBoolean())
        {
            config.SetMergePolicy(new SoftDeletesRetentionMergePolicy(softDelete, (() => new MatchNoDocsQuery()), config.GetMergePolicy()));
        }

        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, config);
        for (int i = 0; i < 2; i++)
        {
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            d.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
            writer.AddDocument(d);
        }

        writer.Flush();
        AssertEquals(1, writer.CloneSegmentInfos().Count);
        if (softDelete != null)
        {
            // the newly created segment should be dropped as it is fully deleted (i.e. only contains
            // deleted docs).
            if (Random().NextBoolean())
            {
                Org.Apache.Lucene.Document.Document tombstone = new Org.Apache.Lucene.Document.Document();
                tombstone.Add(new NumericDocValuesField(softDelete, 1));
                writer.SoftUpdateDocument(new Term("id", "1"), tombstone, new NumericDocValuesField(softDelete, 1));
            }
            else
            {
                Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                doc.Add(new StringField("id", Convert.ToString(1), Field.Store.YES));
                if (Random().NextBoolean())
                {
                    writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField(softDelete, 1));
                }
                else
                {
                    writer.AddDocument(doc);
                }

                writer.UpdateDocValues(new Term("id", "1"), new NumericDocValuesField(softDelete, 1));
            }
        }
        else
        {
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            d.Add(new StringField("id", "1", Field.Store.YES));
            writer.AddDocument(d);
            writer.DeleteDocuments(new Term("id", "1"));
        }

        writer.Commit();
        IndexReader reader = DirectoryReader.Open(writer);
        AssertEquals(reader.NumDocs(), 1);
        reader.Dispose();
        AssertEquals(1, writer.CloneSegmentInfos().Count);
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestSoftDeleteWhileMergeSurvives()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        string softDelete = "soft_delete";
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetSoftDeletesField(softDelete);
        AtomicBoolean update = new AtomicBoolean(true);
        config.SetReaderPooling(true);
        config.SetMergePolicy(new SoftDeletesRetentionMergePolicy("soft_delete", (() => new FieldExistsQuery("keep")), new LogDocMergePolicy()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, config);
        writer.GetConfig().SetMergedSegmentWarmer(((sr) =>
        {
            if (update.CompareAndSet(true, false))
            {
                try
                {
                    writer.SoftUpdateDocument(new Term("id", "0"), new Org.Apache.Lucene.Document.Document(), new NumericDocValuesField(softDelete, 1), new NumericDocValuesField("keep", 1));
                    writer.Commit();
                }
                catch (System.IO.IOException e)
                {
                    throw new InvalidOperationException(e);
                }
            }
        }));
        bool preExistingDeletes = Random().NextBoolean();
        for (int i = 0; i < 2; i++)
        {
            Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
            d.Add(new StringField("id", Convert.ToString(i), Field.Store.YES));
            if (preExistingDeletes && Random().NextBoolean())
            {
                // randomly add a preexisting hard-delete that we don't carry over
                writer.AddDocument(d);
                writer.DeleteDocuments(new Term("id", Convert.ToString(i)));
                d.Add(new NumericDocValuesField("keep", 1));
                writer.AddDocument(d);
            }
            else
            {
                d.Add(new NumericDocValuesField("keep", 1));
                writer.AddDocument(d);
            }

            writer.Flush();
        }

        writer.ForceMerge(1);
        writer.Commit();
        AssertFalse(update.Get());
        Org.Apache.Lucene.Index.DirectoryReader open = DirectoryReader.Open(dir);
        AssertEquals(0, open.NumDeletedDocs());
        AssertEquals(3, open.MaxDoc());
        IOUtils.Dispose(open, writer, dir);
    }

    /*
     * This test is trying to hard-delete a particular document while the segment is merged which is already soft-deleted
     * This requires special logic inside IndexWriter#carryOverHardDeletes since docMaps are not created for this document.
     */
    public virtual void TestDeleteDocWhileMergeThatIsSoftDeleted()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        string softDelete = "soft_delete";
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetSoftDeletesField(softDelete);
        AtomicBoolean delete = new AtomicBoolean(true);
        config.SetReaderPooling(true);
        config.SetMergePolicy(new LogDocMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, config);
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        d.Add(new StringField("id", "0", Field.Store.YES));
        writer.AddDocument(d);
        d = new Org.Apache.Lucene.Document.Document();
        d.Add(new StringField("id", "1", Field.Store.YES));
        writer.AddDocument(d);
        if (Random().NextBoolean())
        {
            // randomly run with a preexisting hard delete
            d = new Org.Apache.Lucene.Document.Document();
            d.Add(new StringField("id", "2", Field.Store.YES));
            writer.AddDocument(d);
            writer.DeleteDocuments(new Term("id", "2"));
        }

        writer.Flush();
        Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        writer.SoftUpdateDocument(new Term("id", "0"), new Org.Apache.Lucene.Document.Document(), new NumericDocValuesField(softDelete, 1));
        writer.Flush();
        writer.GetConfig().SetMergedSegmentWarmer(((sr) =>
        {
            if (delete.CompareAndSet(true, false))
            {
                try
                {
                    long seqNo = writer.TryDeleteDocument(reader, 0);
                    AssertTrue("seqId was -1", seqNo != -1);
                }
                catch (System.IO.IOException e)
                {
                    throw new InvalidOperationException(e);
                }
            }
        }));
        writer.ForceMerge(1);
        AssertEquals(2, writer.GetDocStats().numDocs);
        AssertEquals(2, writer.GetDocStats().maxDoc);
        AssertFalse(delete.Get());
        IOUtils.Dispose(reader, writer, dir);
    }

    public virtual void TestUndeleteDocument()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        string softDelete = "soft_delete";
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetSoftDeletesField(softDelete).SetMergePolicy(new SoftDeletesRetentionMergePolicy("soft_delete", MatchAllDocsQuery.New(), new LogDocMergePolicy()));
        config.SetReaderPooling(true);
        config.SetMergePolicy(new LogDocMergePolicy());
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, config);
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        d.Add(new StringField("id", "0", Field.Store.YES));
        d.Add(new StringField("seq_id", "0", Field.Store.YES));
        writer.AddDocument(d);
        d = new Org.Apache.Lucene.Document.Document();
        d.Add(new StringField("id", "1", Field.Store.YES));
        writer.AddDocument(d);
        writer.UpdateDocValues(new Term("id", "0"), new NumericDocValuesField("soft_delete", 1));
        using (IndexReader reader = DirectoryReader.Open(writer))
        {
            AssertEquals(2, reader.MaxDoc());
            AssertEquals(1, reader.NumDocs());
        }

        DoUpdate(new Term("id", "0"), writer, new NumericDocValuesField("soft_delete", null));
        using (IndexReader reader = DirectoryReader.Open(writer))
        {
            AssertEquals(2, reader.MaxDoc());
            AssertEquals(2, reader.NumDocs());
        }

        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestMergeSoftDeleteAndHardDelete()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        string softDelete = "soft_delete";
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetSoftDeletesField(softDelete).SetMergePolicy(new SoftDeletesRetentionMergePolicy("soft_delete", MatchAllDocsQuery.New(), new LogDocMergePolicy()));
        config.SetReaderPooling(true);
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, config);
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        d.Add(new StringField("id", "0", Field.Store.YES));
        writer.AddDocument(d);
        d = new Org.Apache.Lucene.Document.Document();
        d.Add(new StringField("id", "1", Field.Store.YES));
        d.Add(new NumericDocValuesField("soft_delete", 1));
        writer.AddDocument(d);
        using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
        {
            AssertEquals(2, reader.MaxDoc());
            AssertEquals(1, reader.NumDocs());
        }

        while (true)
        {
            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                TopDocs topDocs = new IndexSearcher(new IncludeSoftDeletesWrapper(reader)).Search(new TermQuery(new Term("id", "1")), 1);
                AssertEquals(1, topDocs.totalHits.Value());
                if (writer.TryDeleteDocument(reader, topDocs.scoreDocs[0].doc) > 0)
                {
                    break;
                }
            }
        }

        writer.ForceMergeDeletes(true);
        AssertEquals(1, writer.CloneSegmentInfos().Count);
        SegmentCommitInfo si = writer.CloneSegmentInfos().Info(0);
        // hard-delete should supersede the soft-delete
        AssertEquals(0, si.GetSoftDelCount());
        AssertEquals(0, si.GetDelCount());
        AssertEquals(1, si.info.MaxDoc());
        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestSoftDeleteWithTryUpdateDocValue()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetSoftDeletesField("soft_delete").SetMergePolicy(new SoftDeletesRetentionMergePolicy("soft_delete", MatchAllDocsQuery.New(), NewLogMergePolicy()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, config);
        SearcherManager sm = new SearcherManager(writer, new SearcherFactory());
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        d.Add(new StringField("id", "0", Field.Store.YES));
        writer.AddDocument(d);
        sm.MaybeRefreshBlocking();
        DoUpdate(new Term("id", "0"), writer, new NumericDocValuesField("soft_delete", 1), new NumericDocValuesField("other-field", 1));
        sm.MaybeRefreshBlocking();
        AssertEquals(1, writer.CloneSegmentInfos().Count);
        SegmentCommitInfo si = writer.CloneSegmentInfos().Info(0);
        AssertEquals(1, si.GetSoftDelCount());
        AssertEquals(1, si.info.MaxDoc());
        IOUtils.Dispose(sm, writer, dir);
    }

    public virtual void TestMixedSoftDeletesAndHardDeletes()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        string softDeletesField = "soft-deletes";
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetMaxBufferedDocs(2 + Random().NextInt(50)).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH).SetSoftDeletesField(softDeletesField).SetMergePolicy(new SoftDeletesRetentionMergePolicy(softDeletesField, MatchAllDocsQuery.New(), NewMergePolicy()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, config);
        int numDocs = 10 + Random().NextInt(100);
        HashSet<string> liveDocs = new HashSet();
        for (int i = 0; i < numDocs; i++)
        {
            string id = Convert.ToString(i);
            Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
            doc.Add(new StringField("id", id, Field.Store.YES));
            writer.AddDocument(doc);
            liveDocs.Add(id);
        }

        for (int i = 0; i < numDocs; i++)
        {
            if (Random().NextBoolean())
            {
                string id = Convert.ToString(i);
                if (Random().NextBoolean() && liveDocs.Contains(id))
                {
                    DoUpdate(new Term("id", id), writer, new NumericDocValuesField(softDeletesField, 1));
                }
                else
                {
                    Org.Apache.Lucene.Document.Document doc = new Org.Apache.Lucene.Document.Document();
                    doc.Add(new StringField("id", "v" + id, Field.Store.YES));
                    writer.SoftUpdateDocument(new Term("id", id), doc, new NumericDocValuesField(softDeletesField, 1));
                    liveDocs.Add("v" + id);
                }
            }

            if (Random().NextBoolean() && liveDocs.IsEmpty() == false)
            {
                string delId = RandomPicks.RandomFrom(Random(), liveDocs);
                if (Random().NextBoolean())
                {
                    DoDelete(new Term("id", delId), writer);
                }
                else
                {
                    writer.DeleteDocuments(new Term("id", delId));
                }

                liveDocs.Remove(delId);
            }
        }

        using (Org.Apache.Lucene.Index.DirectoryReader unwrapped = DirectoryReader.Open(writer))
        {
            Org.Apache.Lucene.Index.DirectoryReader reader = new IncludeSoftDeletesWrapper(unwrapped);
            AssertEquals(liveDocs.Count, reader.NumDocs());
        }

        writer.Commit();
        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestRewriteRetentionQuery()
    {
        Org.Apache.Lucene.Store.Directory dir = NewDirectory();
        Org.Apache.Lucene.Index.IndexWriterConfig config = NewIndexWriterConfig().SetSoftDeletesField("soft_deletes").SetMergePolicy(new SoftDeletesRetentionMergePolicy("soft_deletes", (() => new PrefixQuery(new Term("id", "foo"))), NewMergePolicy()));
        Org.Apache.Lucene.Index.IndexWriter writer = new Org.Apache.Lucene.Index.IndexWriter(dir, config);
        Org.Apache.Lucene.Document.Document d = new Org.Apache.Lucene.Document.Document();
        d.Add(new StringField("id", "foo-1", Field.Store.YES));
        writer.AddDocument(d);
        d = new Org.Apache.Lucene.Document.Document();
        d.Add(new StringField("id", "foo-2", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "foo-1"), d, new NumericDocValuesField("soft_deletes", 1));
        d = new Org.Apache.Lucene.Document.Document();
        d.Add(new StringField("id", "bar-1", Field.Store.YES));
        writer.AddDocument(d);
        d.Add(new StringField("id", "bar-2", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "bar-1"), d, new NumericDocValuesField("soft_deletes", 1));
        writer.ForceMerge(1);
        // foo-2, bar-2
        AssertEquals(2, writer.GetDocStats().numDocs);
        // foo-1, foo-2, bar-2
        AssertEquals(3, writer.GetDocStats().maxDoc);
        IOUtils.Dispose(writer, dir);
    }

    internal static void DoUpdate(Term doc, Org.Apache.Lucene.Index.IndexWriter writer, params Org.Apache.Lucene.Document.Field[] fields)
    {
        long seqId = -1;
        do
        {
            // retry if we just committing a merge
            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                TopDocs topDocs = new IndexSearcher(new IncludeSoftDeletesWrapper(reader)).Search(new TermQuery(doc), 10);
                AssertEquals(1, topDocs.totalHits.Value());
                int theDoc = topDocs.scoreDocs[0].doc;
                seqId = writer.TryUpdateDocValue(reader, theDoc, fields);
            }
        }
        while (seqId == -1);
    }

    internal static void DoDelete(Term doc, Org.Apache.Lucene.Index.IndexWriter writer)
    {
        long seqId;
        do
        {
            // retry if we just committing a merge
            using (Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer))
            {
                TopDocs topDocs = new IndexSearcher(new IncludeSoftDeletesWrapper(reader)).Search(new TermQuery(doc), 10);
                AssertEquals(1, topDocs.totalHits.Value());
                int theDoc = topDocs.scoreDocs[0].doc;
                seqId = writer.TryDeleteDocument(reader, theDoc);
            }
        }
        while (seqId == -1);
    }

    private sealed class IncludeSoftDeletesSubReaderWrapper : FilterDirectoryReader.SubReaderWrapper
    {
        public override LeafReader Wrap(LeafReader reader)
        {
            while (reader is FilterLeafReader)
            {
                reader = ((FilterLeafReader)(reader)).GetDelegate();
            }

            Bits hardLiveDocs = ((SegmentReader)(reader)).GetHardLiveDocs();
            int numDocs;
            if (hardLiveDocs == null)
            {
                numDocs = reader.MaxDoc();
            }
            else
            {
                int bits = 0;
                for (int i = 0; i < hardLiveDocs.Length(); i++)
                {
                    if (hardLiveDocs[i])
                    {
                        bits++;
                    }
                }

                numDocs = bits;
            }

            return new AnonymousFilterLeafReader1(reader, numDocs, hardLiveDocs);
        }

        private sealed class AnonymousFilterLeafReader1 : FilterLeafReader
        {
            public override int NumDocs()
            {
                return numDocs;
            }

            public override Bits GetLiveDocs()
            {
                return hardLiveDocs;
            }

            public override CacheHelper GetCoreCacheHelper()
            {
                return null;
            }

            public override CacheHelper GetReaderCacheHelper()
            {
                return null;
            }

            private readonly Org.Apache.Lucene.Index.LeafReader reader;
            private readonly int numDocs;
            private readonly Bits hardLiveDocs;
            public AnonymousFilterLeafReader1(Org.Apache.Lucene.Index.LeafReader reader, int numDocs, Bits hardLiveDocs) : base(reader)
            {
                this.reader = reader;
                this.numDocs = numDocs;
                this.hardLiveDocs = hardLiveDocs;
            }
        }
    }

    private sealed class IncludeSoftDeletesWrapper : FilterDirectoryReader
    {
        internal IncludeSoftDeletesWrapper(Org.Apache.Lucene.Index.DirectoryReader @in) : base(@in, new IncludeSoftDeletesSubReaderWrapper())
        {
        }

        protected override Org.Apache.Lucene.Index.DirectoryReader DoWrapDirectoryReader(Org.Apache.Lucene.Index.DirectoryReader @in)
        {
            return new IncludeSoftDeletesWrapper(@in);
        }

        public override CacheHelper GetReaderCacheHelper()
        {
            return null;
        }
    }
}