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

namespace Lucene.Index;
public class TestReaderPool : LuceneTestCase
{
    public virtual void TestDrop()
    {
        Lucene.Store.Directory directory = NewDirectory();
        FieldInfos.FieldNumbers fieldNumbers = BuildIndex(directory);
        StandardDirectoryReader reader = (StandardDirectoryReader)(DirectoryReader.Open(directory));
        SegmentInfos segmentInfos = reader.segmentInfos.Clone();
        ReaderPool pool = new ReaderPool(directory, directory, segmentInfos, fieldNumbers, (() => 0L), null, null, null, new Lucene.Index.IndexWriterConfig());
        SegmentCommitInfo commitInfo = RandomPicks.RandomFrom(Random(), segmentInfos.AsList());
        ReadersAndUpdates readersAndUpdates = pool.Get(commitInfo, true);
        AssertSame(readersAndUpdates, pool.Get(commitInfo, false));
        AssertTrue(pool.Drop(commitInfo));
        if (Random().NextBoolean())
        {
            AssertFalse(pool.Drop(commitInfo));
        }

        AssertNull(pool.Get(commitInfo, false));
        pool.Release(readersAndUpdates, Random().NextBoolean());
        IOUtils.Dispose(pool, reader, directory);
    }

    public virtual void TestPoolReaders()
    {
        Lucene.Store.Directory directory = NewDirectory();
        FieldInfos.FieldNumbers fieldNumbers = BuildIndex(directory);
        StandardDirectoryReader reader = (StandardDirectoryReader)(DirectoryReader.Open(directory));
        SegmentInfos segmentInfos = reader.segmentInfos.Clone();
        ReaderPool pool = new ReaderPool(directory, directory, segmentInfos, fieldNumbers, (() => 0L), null, null, null, new Lucene.Index.IndexWriterConfig());
        SegmentCommitInfo commitInfo = RandomPicks.RandomFrom(Random(), segmentInfos.AsList());
        AssertFalse(pool.IsReaderPoolingEnabled());
        pool.Release(pool.Get(commitInfo, true), Random().NextBoolean());
        AssertNull(pool.Get(commitInfo, false));
        // now start pooling
        pool.EnableReaderPooling();
        AssertTrue(pool.IsReaderPoolingEnabled());
        pool.Release(pool.Get(commitInfo, true), Random().NextBoolean());
        AssertNotNull(pool.Get(commitInfo, false));
        AssertSame(pool.Get(commitInfo, false), pool.Get(commitInfo, false));
        pool.Drop(commitInfo);
        long ramBytesUsed = 0;
        AssertEquals(0, pool.RamBytesUsed());
        foreach (SegmentCommitInfo info in segmentInfos)
        {
            pool.Release(pool.Get(info, true), Random().NextBoolean());
            AssertEquals(" used: " + ramBytesUsed + " actual: " + pool.RamBytesUsed(), 0, pool.RamBytesUsed());
            ramBytesUsed = pool.RamBytesUsed();
            AssertSame(pool.Get(info, false), pool.Get(info, false));
        }

        AssertNotSame(0, pool.RamBytesUsed());
        pool.DropAll();
        foreach (SegmentCommitInfo info in segmentInfos)
        {
            AssertNull(pool.Get(info, false));
        }

        AssertEquals(0, pool.RamBytesUsed());
        IOUtils.Dispose(pool, reader, directory);
    }

    public virtual void TestUpdate()
    {
        Lucene.Store.Directory directory = NewDirectory();
        FieldInfos.FieldNumbers fieldNumbers = BuildIndex(directory);
        StandardDirectoryReader reader = (StandardDirectoryReader)(DirectoryReader.Open(directory));
        SegmentInfos segmentInfos = reader.segmentInfos.Clone();
        ReaderPool pool = new ReaderPool(directory, directory, segmentInfos, fieldNumbers, (() => 0L), new NullInfoStream(), null, null, new Lucene.Index.IndexWriterConfig());
        int id = Random().NextInt(10);
        if (Random().NextBoolean())
        {
            pool.EnableReaderPooling();
        }

        foreach (SegmentCommitInfo commitInfo in segmentInfos)
        {
            ReadersAndUpdates readersAndUpdates = pool.Get(commitInfo, true);
            SegmentReader readOnlyClone = readersAndUpdates.GetReadOnlyClone(IOContext.DEFAULT);
            PostingsEnum postings = readOnlyClone.Postings(new Term("id", "" + id));
            bool expectUpdate = false;
            int doc = -1;
            if (postings != null && postings.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
            {
                NumericDocValuesFieldUpdates number = new NumericDocValuesFieldUpdates(0, "number", commitInfo.info.MaxDoc());
                number.Add(doc = postings.DocID(), 1000L);
                number.Finish();
                readersAndUpdates.AddDVUpdate(number);
                expectUpdate = true;
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
                AssertTrue(pool.AnyDocValuesChanges());
            }
            else
            {
                AssertFalse(pool.AnyDocValuesChanges());
            }

            readOnlyClone.Dispose();
            bool writtenToDisk;
            if (pool.IsReaderPoolingEnabled())
            {
                if (Random().NextBoolean())
                {
                    writtenToDisk = pool.WriteAllDocValuesUpdates();
                    AssertFalse(readersAndUpdates.IsMerging());
                }
                else if (Random().NextBoolean())
                {
                    writtenToDisk = pool.Commit(segmentInfos);
                    AssertFalse(readersAndUpdates.IsMerging());
                }
                else
                {
                    writtenToDisk = pool.WriteDocValuesUpdatesForMerge(Collections.SingletonList(commitInfo));
                    AssertTrue(readersAndUpdates.IsMerging());
                }

                AssertFalse(pool.Release(readersAndUpdates, Random().NextBoolean()));
            }
            else
            {
                if (Random().NextBoolean())
                {
                    writtenToDisk = pool.Release(readersAndUpdates, Random().NextBoolean());
                    AssertFalse(readersAndUpdates.IsMerging());
                }
                else
                {
                    writtenToDisk = pool.WriteDocValuesUpdatesForMerge(Collections.SingletonList(commitInfo));
                    AssertTrue(readersAndUpdates.IsMerging());
                    AssertFalse(pool.Release(readersAndUpdates, Random().NextBoolean()));
                }
            }

            AssertFalse(pool.AnyDocValuesChanges());
            AssertEquals(expectUpdate, writtenToDisk);
            if (expectUpdate)
            {
                readersAndUpdates = pool.Get(commitInfo, true);
                SegmentReader updatedReader = readersAndUpdates.GetReadOnlyClone(IOContext.DEFAULT);
                AssertNotSame(-1, doc);
                NumericDocValues number = updatedReader.GetNumericDocValues("number");
                AssertEquals(doc, number.Advance(doc));
                AssertEquals(1000L, number.LongValue());
                readersAndUpdates.Release(updatedReader);
                AssertFalse(pool.Release(readersAndUpdates, Random().NextBoolean()));
            }
        }

        IOUtils.Dispose(pool, reader, directory);
    }

    public virtual void TestDeletes()
    {
        Lucene.Store.Directory directory = NewDirectory();
        FieldInfos.FieldNumbers fieldNumbers = BuildIndex(directory);
        StandardDirectoryReader reader = (StandardDirectoryReader)(DirectoryReader.Open(directory));
        SegmentInfos segmentInfos = reader.segmentInfos.Clone();
        ReaderPool pool = new ReaderPool(directory, directory, segmentInfos, fieldNumbers, (() => 0L), new NullInfoStream(), null, null, new Lucene.Index.IndexWriterConfig());
        int id = Random().NextInt(10);
        if (Random().NextBoolean())
        {
            pool.EnableReaderPooling();
        }

        foreach (SegmentCommitInfo commitInfo in segmentInfos)
        {
            ReadersAndUpdates readersAndUpdates = pool.Get(commitInfo, true);
            SegmentReader readOnlyClone = readersAndUpdates.GetReadOnlyClone(IOContext.DEFAULT);
            PostingsEnum postings = readOnlyClone.Postings(new Term("id", "" + id));
            bool expectUpdate = false;
            int doc = -1;
            if (postings != null && postings.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
            {
                AssertTrue(readersAndUpdates.Delete(doc = postings.DocID()));
                expectUpdate = true;
                AssertEquals(DocIdSetIterator.NO_MORE_DOCS, postings.NextDoc());
            }

            // deletes are not accounted here
            AssertFalse(pool.AnyDocValuesChanges());
            readOnlyClone.Dispose();
            bool writtenToDisk;
            if (pool.IsReaderPoolingEnabled())
            {
                writtenToDisk = pool.Commit(segmentInfos);
                AssertFalse(pool.Release(readersAndUpdates, Random().NextBoolean()));
            }
            else
            {
                writtenToDisk = pool.Release(readersAndUpdates, Random().NextBoolean());
            }

            AssertFalse(pool.AnyDocValuesChanges());
            AssertEquals(expectUpdate, writtenToDisk);
            if (expectUpdate)
            {
                readersAndUpdates = pool.Get(commitInfo, true);
                SegmentReader updatedReader = readersAndUpdates.GetReadOnlyClone(IOContext.DEFAULT);
                AssertNotSame(-1, doc);
                AssertFalse(updatedReader.GetLiveDocs()[doc]);
                readersAndUpdates.Release(updatedReader);
                AssertFalse(pool.Release(readersAndUpdates, Random().NextBoolean()));
            }
        }

        IOUtils.Dispose(pool, reader, directory);
    }

    public virtual void TestPassReaderToMergePolicyConcurrently()
    {
        Lucene.Store.Directory directory = NewDirectory();
        FieldInfos.FieldNumbers fieldNumbers = BuildIndex(directory);
        StandardDirectoryReader reader = (StandardDirectoryReader)(DirectoryReader.Open(directory));
        SegmentInfos segmentInfos = reader.segmentInfos.Clone();
        ReaderPool pool = new ReaderPool(directory, directory, segmentInfos, fieldNumbers, (() => 0L), new NullInfoStream(), null, null, new Lucene.Index.IndexWriterConfig());
        if (Random().NextBoolean())
        {
            pool.EnableReaderPooling();
        }

        AtomicBoolean isDone = new AtomicBoolean();
        CountDownLatch latch = new CountDownLatch(1);
        ThreadWrapper refresher = new ThreadWrapper((() =>
        {
            try
            {
                latch.CountDown();
                while (isDone.Get() == false)
                {
                    foreach (SegmentCommitInfo commitInfo in segmentInfos)
                    {
                        ReadersAndUpdates readersAndUpdates = pool.Get(commitInfo, true);
                        SegmentReader segmentReader = readersAndUpdates.GetReader(IOContext.DEFAULT);
                        readersAndUpdates.Release(segmentReader);
                        pool.Release(readersAndUpdates, Random().NextBoolean());
                    }
                }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(nameof(Exception), ex);
            }
        }));
        refresher.Start();
        MergePolicy mergePolicy = new AnonymousFilterMergePolicy(NewMergePolicy());
        latch.Await();
        for (int i = 0; i < reader.MaxDoc(); i++)
        {
            foreach (SegmentCommitInfo commitInfo in segmentInfos)
            {
                ReadersAndUpdates readersAndUpdates = pool.Get(commitInfo, true);
                SegmentReader sr = readersAndUpdates.GetReadOnlyClone(IOContext.DEFAULT);
                PostingsEnum postings = sr.Postings(new Term("id", "" + i));
                sr.DecRef();
                if (postings != null)
                {
                    for (int docId = postings.NextDoc(); docId != DocIdSetIterator.NO_MORE_DOCS; docId = postings.NextDoc())
                    {
                        readersAndUpdates.Delete(docId);
                        AssertTrue(readersAndUpdates.KeepFullyDeletedSegment(mergePolicy));
                    }
                }

                AssertTrue(readersAndUpdates.KeepFullyDeletedSegment(mergePolicy));
                pool.Release(readersAndUpdates, Random().NextBoolean());
            }
        }

        isDone.Set(true);
        refresher.Join();
        IOUtils.Dispose(pool, reader, directory);
    }

    private sealed class AnonymousFilterMergePolicy : FilterMergePolicy
    {
        public AnonymousFilterMergePolicy(MergePolicy @in) : base(@in)
        {
        }

        public override bool KeepFullyDeletedSegment(IOSupplier<CodecReader> readerIOSupplier)
        {
            CodecReader reader = readerIOSupplier();
            // just try to access the reader
            if (!(reader.MaxDoc() > 0))
                throw new InvalidOperationException("reader.MaxDoc()>0");
            return true;
        }
    }

    private FieldInfos.FieldNumbers BuildIndex(Lucene.Store.Directory directory)
    {
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(directory, NewIndexWriterConfig());
        for (int i = 0; i < 10; i++)
        {
            Lucene.Document.Document document = new Lucene.Document.Document();
            document.Add(new StringField("id", "" + i, Field.Store.YES));
            document.Add(new NumericDocValuesField("number", i));
            writer.AddDocument(document);
            if (Random().NextBoolean())
            {
                writer.Flush();
            }
        }

        writer.Commit();
        writer.Dispose();
        return writer.globalFieldNumberMap;
    }

    public virtual void TestGetReaderByRam()
    {
        Lucene.Store.Directory directory = NewDirectory();
        FieldInfos.FieldNumbers fieldNumbers = BuildIndex(directory);
        StandardDirectoryReader reader = (StandardDirectoryReader)(DirectoryReader.Open(directory));
        SegmentInfos segmentInfos = reader.segmentInfos.Clone();
        ReaderPool pool = new ReaderPool(directory, directory, segmentInfos, fieldNumbers, (() => 0L), new NullInfoStream(), null, null, new Lucene.Index.IndexWriterConfig());
        AssertEquals(0, pool.GetReadersByRam().Count);
        int ord = 0;
        foreach (SegmentCommitInfo commitInfo in segmentInfos)
        {
            ReadersAndUpdates readersAndUpdates = pool.Get(commitInfo, true);
            BinaryDocValuesFieldUpdates test = new BinaryDocValuesFieldUpdates(0, "test", commitInfo.info.MaxDoc());
            test.Add(0, new BytesRef(new byte[ord++]));
            test.Finish();
            readersAndUpdates.AddDVUpdate(test);
        }

        IList<ReadersAndUpdates> readersByRam = pool.GetReadersByRam();
        AssertEquals(segmentInfos.Count(), readersByRam.Count);
        long previousRam = long.MaxValue;
        foreach (ReadersAndUpdates rld in readersByRam)
        {
            AssertTrue("previous: " + previousRam + " now: " + rld.ramBytesUsed.Get(), previousRam >= rld.ramBytesUsed.Get());
            previousRam = rld.ramBytesUsed.Get();
            rld.DropChanges();
            pool.Drop(rld.info);
        }

        IOUtils.Dispose(pool, reader, directory);
    }
}