using Lucene.Documents;
using Lucene.Search;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Index;

public class TestSoftDeletesRetentionMergePolicy : LuceneTestCase
{
    public virtual void TestForceMergeFullyDeleted()
    {
        Directory dir = NewDirectory();
        AtomicBoolean letItGo = new AtomicBoolean(false);
        MergePolicy policy = new SoftDeletesRetentionMergePolicy("soft_delete", () => letItGo.Get() ? MatchNoDocsQuery.Instance : MatchAllDocsQuery.Instance, new LogDocMergePolicy());
        IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        indexWriterConfig.MergePolicy = policy;
        indexWriterConfig.SoftDeletesField = "soft_delete";
        IndexWriter writer = new IndexWriter(dir, indexWriterConfig);
        Document doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        doc.Add(new NumericDocValuesField("soft_delete", 1));
        writer.AddDocument(doc);
        writer.Commit();
        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.Yes));
        doc.Add(new NumericDocValuesField("soft_delete", 1));
        writer.AddDocument(doc);
        DirectoryReader reader = DirectoryReader.Open(writer);
        {
            AssertEquals(2, reader.Leaves.Count);
            SegmentReader segmentReader = (SegmentReader)reader.Leaves[0].Reader;
            AssertTrue(policy.KeepFullyDeletedSegment(() => segmentReader));
            AssertEquals(0, policy.GetNumDeletesToMerge(segmentReader.SegmentInfo, 0, () => segmentReader));
        }

        {
            SegmentReader segmentReader = (SegmentReader)reader.Leaves[1].Reader;
            AssertTrue(policy.KeepFullyDeletedSegment(() => segmentReader));
            AssertEquals(0, policy.GetNumDeletesToMerge(segmentReader.SegmentInfo, 0, () => segmentReader));
            writer.ForceMerge(1);
            reader.Dispose();
        }

        reader = DirectoryReader.Open(writer);
        {
            AssertEquals(1, reader.Leaves.Count);
            SegmentReader segmentReader = (SegmentReader)reader.Leaves[0].Reader;
            AssertEquals(2, reader.MaxDoc);
            AssertTrue(policy.KeepFullyDeletedSegment(() => segmentReader));
            AssertEquals(0, policy.GetNumDeletesToMerge(segmentReader.SegmentInfo, 0, () => segmentReader));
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
        DirectoryReader directoryReader = DirectoryReader.OpenIfChanged(reader);
        AssertNotNull(directoryReader);
        AssertEquals(0, directoryReader.NumDeletedDocs);
        AssertEquals(0, directoryReader.MaxDoc);
        IOUtils.Dispose(directoryReader, reader, writer, dir);
    }

    public virtual void TestKeepFullyDeletedSegments()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig indexWriterConfig = NewIndexWriterConfig(NoMergePolicy.Instance);
        IndexWriter writer = new IndexWriter(dir, indexWriterConfig);
        Document doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        doc.Add(new NumericDocValuesField("soft_delete", 1));
        writer.AddDocument(doc);
        DirectoryReader reader = DirectoryReader.Open(writer);
        AssertEquals(1, reader.Leaves.Count);
        MergePolicy policy = new SoftDeletesRetentionMergePolicy("soft_delete", () => new FieldExistsQuery("keep_around"), NoMergePolicy.Instance);
        AssertFalse(policy.KeepFullyDeletedSegment(() => (SegmentReader)reader.Leaves[0].Reader));
        reader.Dispose();
        doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        doc.Add(new NumericDocValuesField("keep_around", 1));
        doc.Add(new NumericDocValuesField("soft_delete", 1));
        writer.AddDocument(doc);
        DirectoryReader reader1 = DirectoryReader.Open(writer);
        AssertEquals(2, reader1.Leaves.Count);
        AssertFalse(policy.KeepFullyDeletedSegment(() => (SegmentReader)reader1.Leaves[0].Reader));
        AssertTrue(policy.KeepFullyDeletedSegment(() => (SegmentReader)reader1.Leaves[1].Reader));
        IOUtils.Dispose(reader1, writer, dir);
    }

    public virtual void TestFieldBasedRetention()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        Instant now = Instant.Now();
        Instant time24HoursAgo = now.Minus(TimeSpan.FromDays(1));
        string softDeletesField = "soft_delete";
        Func<Query> docsOfLast24Hours = () => LongPoint.NewRangeQuery("creation_date", time24HoursAgo.ToEpochMilli(), now.ToEpochMilli());
        indexWriterConfig.MergePolicy = new SoftDeletesRetentionMergePolicy(softDeletesField, docsOfLast24Hours, new LogDocMergePolicy());
        indexWriterConfig.SoftDeletesField = softDeletesField;
        IndexWriter writer = new IndexWriter(dir, indexWriterConfig);
        long time28HoursAgo = now.Minus(TimeSpan.FromHours(28)).ToEpochMilli();
        Document doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        doc.Add(new StringField("version", "1", Field.Store.Yes));
        doc.Add(new LongPoint("creation_date", time28HoursAgo));
        writer.AddDocument(doc);
        writer.Flush();
        long time26HoursAgo = now.Minus(TimeSpan.FromHours(26)).ToEpochMilli();
        doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        doc.Add(new StringField("version", "2", Field.Store.Yes));
        doc.Add(new LongPoint("creation_date", time26HoursAgo));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        if (Random().NextBoolean())
        {
            writer.Flush();
        }

        long time23HoursAgo = now.Minus(TimeSpan.FromHours(23)).ToEpochMilli();
        doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        doc.Add(new StringField("version", "3", Field.Store.Yes));
        doc.Add(new LongPoint("creation_date", time23HoursAgo));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        if (Random().NextBoolean())
        {
            writer.Flush();
        }

        long time12HoursAgo = now.Minus(TimeSpan.FromHours(12)).ToEpochMilli();
        doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        doc.Add(new StringField("version", "4", Field.Store.Yes));
        doc.Add(new LongPoint("creation_date", time12HoursAgo));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        if (Random().NextBoolean())
        {
            writer.Flush();
        }

        doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        doc.Add(new StringField("version", "5", Field.Store.Yes));
        doc.Add(new LongPoint("creation_date", now.ToEpochMilli()));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        if (Random().NextBoolean())
        {
            writer.Flush();
        }

        writer.ForceMerge(1);
        DirectoryReader reader = DirectoryReader.Open(writer);
        AssertEquals(1, reader.NumDocs);
        AssertEquals(3, reader.MaxDoc);
        HashSet<string> versions = new HashSet<string>();
        versions.Add(reader.GetStoredFields().GetDocument(0, Collections.Singleton("version"))["version"]);
        versions.Add(reader.GetStoredFields().GetDocument(1, Collections.Singleton("version"))["version"]);
        versions.Add(reader.GetStoredFields().GetDocument(2, Collections.Singleton("version"))["version"]);
        AssertTrue(versions.Contains("5"));
        AssertTrue(versions.Contains("4"));
        AssertTrue(versions.Contains("3"));
        IOUtils.Dispose(reader, writer, dir);
    }

    public virtual void TestKeepAllDocsAcrossMerges()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        indexWriterConfig.MergePolicy = new SoftDeletesRetentionMergePolicy("soft_delete", () => MatchAllDocsQuery.Instance, new LogDocMergePolicy());
        indexWriterConfig.SoftDeletesField = "soft_delete";
        IndexWriter writer = new IndexWriter(dir, indexWriterConfig);
        Document doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        writer.Commit();
        doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        writer.Commit();
        doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        // already deleted
        doc.Add(new NumericDocValuesField("soft_delete", 1));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("soft_delete", 1));
        writer.Commit();
        DirectoryReader reader = DirectoryReader.Open(writer);
        AssertEquals(0, reader.NumDocs);
        AssertEquals(3, reader.MaxDoc);
        AssertEquals(0, writer.GetDocStats().NumDocs);
        AssertEquals(3, writer.GetDocStats().MaxDoc);
        AssertEquals(3, reader.Leaves.Count);
        reader.Dispose();
        writer.ForceMerge(1);
        reader = DirectoryReader.Open(writer);
        AssertEquals(0, reader.NumDocs);
        AssertEquals(3, reader.MaxDoc);
        AssertEquals(0, writer.GetDocStats().NumDocs);
        AssertEquals(3, writer.GetDocStats().MaxDoc);
        AssertEquals(1, reader.Leaves.Count);
        IOUtils.Dispose(reader, writer, dir);
    }

    /// <summary>
    /// tests soft deletes that carry over deleted documents on merge for history retention.
    /// </summary>
    public virtual void TestSoftDeleteWithRetention()
    {
        AtomicInt32 seqIds = new AtomicInt32(0);
        Directory dir = NewDirectory();
        IndexWriterConfig indexWriterConfig = NewIndexWriterConfig();
        indexWriterConfig.MergePolicy = new SoftDeletesRetentionMergePolicy("soft_delete", () => IntPoint.NewRangeQuery("seq_id", seqIds.IntValue - 50, int.MaxValue), indexWriterConfig.MergePolicy);
        indexWriterConfig.SoftDeletesField = "soft_delete";
        IndexWriter writer = new IndexWriter(dir, indexWriterConfig);
        ThreadWrapper[] threads = new ThreadWrapper[2 + Random().NextInt(3)];
        CountDownLatch startLatch = new CountDownLatch(1);
        CountDownLatch started = new CountDownLatch(threads.Length);
        bool updateSeveralDocs = Random().NextBoolean();
        ICollection<string> ids = Collections.SynchronizedSet(new HashSet<string>());
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i] = new ThreadWrapper(() =>
            {
                try
                {
                    started.CountDown();
                    startLatch.Await();
                    for (int d = 0; d < 100; d++)
                    {
                        string id = Convert.ToString(Random().NextInt(10));
                        int seqId = seqIds.IncrementAndGet();
                        if (updateSeveralDocs)
                        {
                            Document doc = new Document();
                            doc.Add(new StringField("id", id, Field.Store.Yes));
                            doc.Add(new IntPoint("seq_id", seqId));
                            writer.SoftUpdateDocuments(new Term("id", id), Arrays.AsList(doc, doc), new NumericDocValuesField("soft_delete", 1));
                        }
                        else
                        {
                            Document doc = new Document();
                            doc.Add(new StringField("id", id, Field.Store.Yes));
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
                catch (IOException e)
                {
                    throw new InvalidOperationException(nameof(IOException), e);
                }
                catch (System.Threading.ThreadInterruptedException e)
                {
                    throw new InvalidOperationException(nameof(System.Threading.ThreadInterruptedException), e);
                }
            });
            threads[i].Start();
        }

        started.Await();
        startLatch.CountDown();
        for (int i = 0; i < threads.Length; i++)
        {
            threads[i].Join();
        }

        DirectoryReader reader = DirectoryReader.Open(writer);
        IndexSearcher searcher = new IndexSearcher(reader);
        foreach (string id in ids)
        {
            TopDocs topDocs = searcher.Search(new TermQuery(new Term("id", id)), 10);
            if (updateSeveralDocs)
            {
                AssertEquals(2, topDocs.TotalHits.Value);
                AssertEquals(Math.Abs(topDocs.ScoreDocs[0].Doc - topDocs.ScoreDocs[1].Doc), 1);
            }
            else
            {
                AssertEquals(1, topDocs.TotalHits.Value);
            }
        }

        // add a dummy doc to trigger a segment here
        writer.AddDocument(new Document());
        writer.Flush();
        writer.ForceMerge(1);
        DirectoryReader oldReader = reader;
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

        AssertEquals(1, reader.Leaves.Count);
        LeafReaderContext leafReaderContext = reader.Leaves[0];
        LeafReader leafReader = leafReaderContext.Reader;
        searcher = new IndexSearcher(new AnonymousFilterLeafReader(leafReader));
        TopDocs seq_id = searcher.Search(IntPoint.NewRangeQuery("seq_id", seqIds.IntValue - 50, int.MaxValue), 10);
        AssertTrue(seq_id.TotalHits.Value + " hits", seq_id.TotalHits.Value >= 50);
        searcher = new IndexSearcher(reader);
        foreach (string id in ids)
        {
            if (updateSeveralDocs)
            {
                AssertEquals(2, searcher.Search(new TermQuery(new Term("id", id)), 10).TotalHits.Value);
            }
            else
            {
                AssertEquals(1, searcher.Search(new TermQuery(new Term("id", id)), 10).TotalHits.Value);
            }
        }

        IOUtils.Dispose(reader, writer, dir);
    }

    private sealed class AnonymousFilterLeafReader : FilterLeafReader
    {
        private readonly LeafReader leafReader;

        public AnonymousFilterLeafReader(LeafReader leafReader) : base(leafReader)
        {
            this.leafReader = leafReader;
        }

        public override ICacheHelper CoreCacheHelper => leafReader.CoreCacheHelper;

        public override ICacheHelper ReaderCacheHelper => leafReader.ReaderCacheHelper;

        public override IBits LiveDocs => null;

        public override int NumDocs => MaxDoc;
    }

    public virtual void TestForceMergeDeletes()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig config = NewIndexWriterConfig();
        config.SoftDeletesField = "soft_delete";
        config.MergePolicy = NewMergePolicy(Random(), false); // no mock MP it might not select segments for force merge
        if (Random().NextBoolean())
        {
            config.MergePolicy = new SoftDeletesRetentionMergePolicy("soft_delete", () => MatchNoDocsQuery.Instance, config.MergePolicy);
        }

        IndexWriter writer = new IndexWriter(dir, config);
        // The first segment includes d1 and d2
        for (int i = 0; i < 2; i++)
        {
            Document d = new Document();
            d.Add(new StringField("id", Convert.ToString(i), Field.Store.Yes));
            writer.AddDocument(d);
        }

        writer.Flush();
        // The second segment includes only the tombstone
        Document tombstone = new Document();
        tombstone.Add(new NumericDocValuesField("soft_delete", 1));
        writer.SoftUpdateDocument(new Term("id", "1"), tombstone, new NumericDocValuesField("soft_delete", 1));
        writer.Flush(false, true); // flush pending updates but don't trigger a merge, we run forceMergeDeletes below
        // Now we have have two segments - both having soft-deleted documents.
        // We expect any MP to merge these segments into one segment
        // when calling forceMergeDeletes.
        writer.ForceMergeDeletes(true);
        AssertEquals(1, writer.CloneSegmentInfos().Count());
        AssertEquals(1, writer.GetDocStats().NumDocs);
        AssertEquals(1, writer.GetDocStats().MaxDoc);
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestDropFullySoftDeletedSegment()
    {
        Directory dir = NewDirectory();
        string softDelete = Random().NextBoolean() ? null : "soft_delete";
        IndexWriterConfig config = NewIndexWriterConfig();
        config.SoftDeletesField = softDelete;
        config.MergePolicy = NewMergePolicy(Random(), true);
        if (softDelete != null && Random().NextBoolean())
        {
            config.MergePolicy = new SoftDeletesRetentionMergePolicy(softDelete, () => MatchNoDocsQuery.Instance, config.MergePolicy);
        }

        IndexWriter writer = new IndexWriter(dir, config);
        for (int i = 0; i < 2; i++)
        {
            Document d = new Document();
            d.Add(new StringField("id", Convert.ToString(i), Field.Store.Yes));
            writer.AddDocument(d);
        }

        writer.Flush();
        AssertEquals(1, writer.CloneSegmentInfos().Count());
        if (softDelete != null)
        {
            // the newly created segment should be dropped as it is fully deleted (i.e. only contains
            // deleted docs).
            if (Random().NextBoolean())
            {
                Document tombstone = new Document();
                tombstone.Add(new NumericDocValuesField(softDelete, 1));
                writer.SoftUpdateDocument(new Term("id", "1"), tombstone, new NumericDocValuesField(softDelete, 1));
            }
            else
            {
                Document doc = new Document();
                doc.Add(new StringField("id", Convert.ToString(1), Field.Store.Yes));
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
            Document d = new Document();
            d.Add(new StringField("id", "1", Field.Store.Yes));
            writer.AddDocument(d);
            writer.DeleteDocuments(new Term("id", "1"));
        }

        writer.Commit();
        IndexReader reader = DirectoryReader.Open(writer);
        AssertEquals(reader.NumDocs, 1);
        reader.Dispose();
        AssertEquals(1, writer.CloneSegmentInfos().Count());
        writer.Dispose();
        dir.Dispose();
    }

    public virtual void TestSoftDeleteWhileMergeSurvives()
    {
        Directory dir = NewDirectory();
        string softDelete = "soft_delete";
        IndexWriterConfig config = NewIndexWriterConfig();
        config.SoftDeletesField = softDelete;
        AtomicBoolean update = new AtomicBoolean(true);
        config.ReaderPooling = true;
        config.MergePolicy = new SoftDeletesRetentionMergePolicy("soft_delete", () => new FieldExistsQuery("keep"), new LogDocMergePolicy());
        IndexWriter writer = new IndexWriter(dir, config);
        writer.Config.MergedSegmentWarmer = (_) =>
        {
            if (update.CompareAndSet(true, false))
            {
                try
                {
                    writer.SoftUpdateDocument(new Term("id", "0"), new Document(), new NumericDocValuesField(softDelete, 1), new NumericDocValuesField("keep", 1));
                    writer.Commit();
                }
                catch (IOException e)
                {
                    throw new InvalidOperationException(nameof(IOException), e);
                }
            }
        };
        bool preExistingDeletes = Random().NextBoolean();
        for (int i = 0; i < 2; i++)
        {
            Document d = new Document();
            d.Add(new StringField("id", Convert.ToString(i), Field.Store.Yes));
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
        DirectoryReader open = DirectoryReader.Open(dir);
        AssertEquals(0, open.NumDeletedDocs);
        AssertEquals(3, open.MaxDoc);
        IOUtils.Dispose(open, writer, dir);
    }

    /*
     * This test is trying to hard-delete a particular document while the segment is merged which is already soft-deleted
     * This requires special logic inside IndexWriter#carryOverHardDeletes since docMaps are not created for this document.
     */
    public virtual void TestDeleteDocWhileMergeThatIsSoftDeleted()
    {
        Directory dir = NewDirectory();
        string softDelete = "soft_delete";
        IndexWriterConfig config = NewIndexWriterConfig();
        config.SoftDeletesField = softDelete;
        AtomicBoolean delete = new AtomicBoolean(true);
        config.ReaderPooling = true;
        config.MergePolicy = new LogDocMergePolicy();
        IndexWriter writer = new IndexWriter(dir, config);
        Document d = new Document();
        d.Add(new StringField("id", "0", Field.Store.Yes));
        writer.AddDocument(d);
        d = new Document();
        d.Add(new StringField("id", "1", Field.Store.Yes));
        writer.AddDocument(d);
        if (Random().NextBoolean())
        {
            // randomly run with a preexisting hard delete
            d = new Document();
            d.Add(new StringField("id", "2", Field.Store.Yes));
            writer.AddDocument(d);
            writer.DeleteDocuments(new Term("id", "2"));
        }

        writer.Flush();
        DirectoryReader reader = DirectoryReader.Open(writer);
        writer.SoftUpdateDocument(new Term("id", "0"), new Document(), new NumericDocValuesField(softDelete, 1));
        writer.Flush();
        writer.Config.MergedSegmentWarmer = (_) =>
        {
            if (delete.CompareAndSet(true, false))
            {
                try
                {
                    long seqNo = writer.TryDeleteDocument(reader, 0);
                    AssertTrue("seqId was -1", seqNo != -1);
                }
                catch (IOException e)
                {
                    throw new InvalidOperationException(nameof(IOException), e);
                }
            }
        };
        writer.ForceMerge(1);
        AssertEquals(2, writer.GetDocStats().NumDocs);
        AssertEquals(2, writer.GetDocStats().MaxDoc);
        AssertFalse(delete.Get());
        IOUtils.Dispose(reader, writer, dir);
    }

    public virtual void TestUndeleteDocument()
    {
        Directory dir = NewDirectory();
        string softDelete = "soft_delete";
        IndexWriterConfig config = NewIndexWriterConfig();
        config.SoftDeletesField = softDelete;
        config.MergePolicy = new SoftDeletesRetentionMergePolicy("soft_delete", () => MatchAllDocsQuery.Instance, new LogDocMergePolicy());
        config.ReaderPooling = true;
        config.MergePolicy = new LogDocMergePolicy();
        IndexWriter writer = new IndexWriter(dir, config);
        Document d = new Document();
        d.Add(new StringField("id", "0", Field.Store.Yes));
        d.Add(new StringField("seq_id", "0", Field.Store.Yes));
        writer.AddDocument(d);
        d = new Document();
        d.Add(new StringField("id", "1", Field.Store.Yes));
        writer.AddDocument(d);
        writer.UpdateDocValues(new Term("id", "0"), new NumericDocValuesField("soft_delete", 1));
        using (IndexReader reader = DirectoryReader.Open(writer))
        {
            AssertEquals(2, reader.MaxDoc);
            AssertEquals(1, reader.NumDocs);
        }

        DoUpdate(new Term("id", "0"), writer, new NumericDocValuesField("soft_delete", null));
        using (IndexReader reader = DirectoryReader.Open(writer))
        {
            AssertEquals(2, reader.MaxDoc);
            AssertEquals(2, reader.NumDocs);
        }

        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestMergeSoftDeleteAndHardDelete()
    {
        Directory dir = NewDirectory();
        string softDelete = "soft_delete";
        IndexWriterConfig config = NewIndexWriterConfig();
        config.SoftDeletesField = softDelete;
        config.MergePolicy = new SoftDeletesRetentionMergePolicy("soft_delete", () => MatchAllDocsQuery.Instance, new LogDocMergePolicy());
        config.ReaderPooling = true;
        IndexWriter writer = new IndexWriter(dir, config);
        Document d = new Document();
        d.Add(new StringField("id", "0", Field.Store.Yes));
        writer.AddDocument(d);
        d = new Document();
        d.Add(new StringField("id", "1", Field.Store.Yes));
        d.Add(new NumericDocValuesField("soft_delete", 1));
        writer.AddDocument(d);
        using (DirectoryReader reader = DirectoryReader.Open(writer))
        {
            AssertEquals(2, reader.MaxDoc);
            AssertEquals(1, reader.NumDocs);
        }

        while (true)
        {
            using (DirectoryReader reader = DirectoryReader.Open(writer))
            {
                TopDocs topDocs = new IndexSearcher(new IncludeSoftDeletesWrapper(reader)).Search(new TermQuery(new Term("id", "1")), 1);
                AssertEquals(1, topDocs.TotalHits.Value);
                if (writer.TryDeleteDocument(reader, topDocs.ScoreDocs[0].Doc) > 0)
                {
                    break;
                }
            }
        }

        writer.ForceMergeDeletes(true);
        AssertEquals(1, writer.CloneSegmentInfos().Count());
        SegmentCommitInfo si = writer.CloneSegmentInfos().GetInfo(0);
        // hard-delete should supersede the soft-delete
        AssertEquals(0, si.SoftDelCount);
        AssertEquals(0, si.DelCount);
        AssertEquals(1, si.Info.MaxDoc);
        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestSoftDeleteWithTryUpdateDocValue()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig config = NewIndexWriterConfig();
        config.SoftDeletesField = "soft_delete";
        config.MergePolicy = new SoftDeletesRetentionMergePolicy("soft_delete", () => MatchAllDocsQuery.Instance, NewLogMergePolicy());
        IndexWriter writer = new IndexWriter(dir, config);
        SearcherManager sm = new SearcherManager(writer, new SearcherFactory());
        Document d = new Document();
        d.Add(new StringField("id", "0", Field.Store.Yes));
        writer.AddDocument(d);
        sm.MaybeRefreshBlocking();
        DoUpdate(new Term("id", "0"), writer, new NumericDocValuesField("soft_delete", 1), new NumericDocValuesField("other-field", 1));
        sm.MaybeRefreshBlocking();
        AssertEquals(1, writer.CloneSegmentInfos().Count());
        SegmentCommitInfo si = writer.CloneSegmentInfos().GetInfo(0);
        AssertEquals(1, si.SoftDelCount);
        AssertEquals(1, si.Info.MaxDoc);
        IOUtils.Dispose(sm, writer, dir);
    }

    public virtual void TestMixedSoftDeletesAndHardDeletes()
    {
        Directory dir = NewDirectory();
        string softDeletesField = "soft-deletes";
        IndexWriterConfig config = NewIndexWriterConfig();
        config.MaxBufferedDocs = 2 + Random().NextInt(50);
        config.RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush;
        config.SoftDeletesField = softDeletesField;
        config.MergePolicy = new SoftDeletesRetentionMergePolicy(softDeletesField, () => MatchAllDocsQuery.Instance, NewMergePolicy());
        IndexWriter writer = new IndexWriter(dir, config);
        int numDocs = 10 + Random().NextInt(100);
        HashSet<string> liveDocs = new HashSet<string>();
        for (int i = 0; i < numDocs; i++)
        {
            string id = Convert.ToString(i);
            Document doc = new Document();
            doc.Add(new StringField("id", id, Field.Store.Yes));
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
                    Document doc = new Document();
                    doc.Add(new StringField("id", "v" + id, Field.Store.Yes));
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

        using (DirectoryReader unwrapped = DirectoryReader.Open(writer))
        {
            DirectoryReader reader = new IncludeSoftDeletesWrapper(unwrapped);
            AssertEquals(liveDocs.Count, reader.NumDocs);
        }

        writer.Commit();
        IOUtils.Dispose(writer, dir);
    }

    public virtual void TestRewriteRetentionQuery()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig config = NewIndexWriterConfig();
        config.SoftDeletesField = "soft_deletes";
        config.MergePolicy = new SoftDeletesRetentionMergePolicy("soft_deletes", () => new PrefixQuery(new Term("id", "foo")), NewMergePolicy());
        IndexWriter writer = new IndexWriter(dir, config);
        Document d = new Document();
        d.Add(new StringField("id", "foo-1", Field.Store.Yes));
        writer.AddDocument(d);
        d = new Document();
        d.Add(new StringField("id", "foo-2", Field.Store.Yes));
        writer.SoftUpdateDocument(new Term("id", "foo-1"), d, new NumericDocValuesField("soft_deletes", 1));
        d = new Document();
        d.Add(new StringField("id", "bar-1", Field.Store.Yes));
        writer.AddDocument(d);
        d.Add(new StringField("id", "bar-2", Field.Store.Yes));
        writer.SoftUpdateDocument(new Term("id", "bar-1"), d, new NumericDocValuesField("soft_deletes", 1));
        writer.ForceMerge(1);
        // foo-2, bar-2
        AssertEquals(2, writer.GetDocStats().NumDocs);
        // foo-1, foo-2, bar-2
        AssertEquals(3, writer.GetDocStats().MaxDoc);
        IOUtils.Dispose(writer, dir);
    }

    internal static void DoUpdate(Term doc, IndexWriter writer, params Field[] fields)
    {
        long seqId = -1;
        do
        {
            // retry if we just committing a merge
            using (DirectoryReader reader = DirectoryReader.Open(writer))
            {
                TopDocs topDocs = new IndexSearcher(new IncludeSoftDeletesWrapper(reader)).Search(new TermQuery(doc), 10);
                AssertEquals(1, topDocs.TotalHits.Value);
                int theDoc = topDocs.ScoreDocs[0].Doc;
                seqId = writer.TryUpdateDocValue(reader, theDoc, fields);
            }
        }
        while (seqId == -1);
    }

    internal static void DoDelete(Term doc, IndexWriter writer)
    {
        long seqId;
        do
        {
            // retry if we just committing a merge
            using (DirectoryReader reader = DirectoryReader.Open(writer))
            {
                TopDocs topDocs = new IndexSearcher(new IncludeSoftDeletesWrapper(reader)).Search(new TermQuery(doc), 10);
                AssertEquals(1, topDocs.TotalHits.Value);
                int theDoc = topDocs.ScoreDocs[0].Doc;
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
                reader = ((FilterLeafReader)reader).Delegate;
            }

            IBits hardLiveDocs = ((SegmentReader)reader).HardLiveDocs;
            int numDocs;
            if (hardLiveDocs == null)
            {
                numDocs = reader.MaxDoc;
            }
            else
            {
                int bits = 0;
                for (int i = 0; i < hardLiveDocs.Length; i++)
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
            public override int NumDocs => numDocs;

            public override IBits LiveDocs => hardLiveDocs;

            public override ICacheHelper CoreCacheHelper => null;

            public override ICacheHelper ReaderCacheHelper => null;

            private readonly int numDocs;
            private readonly IBits hardLiveDocs;
            public AnonymousFilterLeafReader1(LeafReader reader, int numDocs, IBits hardLiveDocs) : base(reader)
            {
                this.numDocs = numDocs;
                this.hardLiveDocs = hardLiveDocs;
            }
        }
    }

    private sealed class IncludeSoftDeletesWrapper : FilterDirectoryReader
    {
        internal IncludeSoftDeletesWrapper(DirectoryReader @in) : base(@in, new IncludeSoftDeletesSubReaderWrapper())
        {
        }

        protected override DirectoryReader DoWrapDirectoryReader(DirectoryReader @in)
        {
            return new IncludeSoftDeletesWrapper(@in);
        }

        public override ICacheHelper ReaderCacheHelper => null;
    }
}
