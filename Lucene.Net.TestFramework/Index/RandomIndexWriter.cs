using Org.Apache.Lucene.Analysis;
using Org.Apache.Lucene.Document;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Internal.Tests;
using Org.Apache.Lucene.Search;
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

namespace Org.Apache.Lucene.Tests.Index;
public class RandomIndexWriter : IDisposable
{
    private static readonly IndexWriterAccess INDEX_WRITER_ACCESS = TestSecrets.GetIndexWriterAccess();
    public readonly Org.Apache.Lucene.Index.IndexWriter w;
    private readonly Random r;
    internal int docCount;
    internal int flushAt;
    private double flushAtFactor = 1.0;
    private bool getReaderCalled;
    // only if WE created it (then we close it)
    private readonly Analyzer analyzer;
    private readonly double softDeletesRatio;
    private readonly LiveIndexWriterConfig config;
    /// <summary>
    /// Returns an indexwriter that randomly mixes up thread scheduling (by yielding at test points)
    /// </summary>
    public static Org.Apache.Lucene.Index.IndexWriter MockIndexWriter(Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.IndexWriterConfig conf, Random r)
    {
        // Randomly calls Thread.yield so we mixup thread scheduling
        Random random = new Random(r.NextLong());
        return MockIndexWriter(r, dir, conf, new AnonymousTestPoint());
    }

    private sealed class AnonymousTestPoint : TestPoint
    {
        public void Apply(string message)
        {
            if (random.NextInt(4) == 2)
                Thread.Yield();
        }
    }

    /// <summary>
    /// Returns an indexwriter that enables the specified test point
    /// </summary>
    public static Org.Apache.Lucene.Index.IndexWriter MockIndexWriter(Random r, Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.IndexWriterConfig conf, TestPoint testPoint)
    {
        conf.SetInfoStream(new TestPointInfoStream(conf.GetInfoStream(), testPoint));
        Org.Apache.Lucene.Index.DirectoryReader reader = null;
        if (r.NextBoolean() && DirectoryReader.IndexExists(dir) && conf.GetOpenMode() != IndexWriterConfig.OpenMode.CREATE)
        {
            if (LuceneTestCase.VERBOSE)
            {
                System.@out.Println("RIW: open writer from reader");
            }

            reader = DirectoryReader.Open(dir);
            conf.SetIndexCommit(reader.GetIndexCommit());
        }

        Org.Apache.Lucene.Index.IndexWriter iw;
        bool success = false;
        try
        {
            iw = new AnonymousOrgApacheLuceneIndexIndexWriter(dir, conf);
            success = true;
        }
        finally
        {
            if (reader != null)
            {
                if (success)
                {
                    IOUtils.Dispose(reader);
                }
                else
                {
                    IOUtils.CloseWhileHandlingException(reader);
                }
            }
        }

        return iw;
    }

    private sealed class AnonymousOrgApacheLuceneIndexIndexWriter : Org.Apache.Lucene.Index.IndexWriter
    {
        protected override bool IsEnableTestPoints()
        {
            return true;
        }
    }

    /// <summary>
    /// create a RandomIndexWriter with a random config: Uses MockAnalyzer
    /// </summary>
    public RandomIndexWriter(Random r, Org.Apache.Lucene.Store.Directory dir) : this(r, dir, LuceneTestCase.NewIndexWriterConfig(r, new MockAnalyzer(r)), true, r.NextBoolean())
    {
    }

    /// <summary>
    /// create a RandomIndexWriter with a random config
    /// </summary>
    public RandomIndexWriter(Random r, Org.Apache.Lucene.Store.Directory dir, Analyzer a) : this(r, dir, LuceneTestCase.NewIndexWriterConfig(r, a))
    {
    }

    /// <summary>
    /// create a RandomIndexWriter with the provided config
    /// </summary>
    public RandomIndexWriter(Random r, Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.IndexWriterConfig c) : this(r, dir, c, false, r.NextBoolean())
    {
    }

    /// <summary>
    /// create a RandomIndexWriter with the provided config
    /// </summary>
    public RandomIndexWriter(Random r, Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.IndexWriterConfig c, bool useSoftDeletes) : this(r, dir, c, false, useSoftDeletes)
    {
    }

    private RandomIndexWriter(Random r, Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.IndexWriterConfig c, bool closeAnalyzer, bool useSoftDeletes)
    {
        // TODO: this should be solved in a different way; Random should not be shared (!).
        this.r = new Random(r.NextLong());
        if (useSoftDeletes)
        {
            c.SetSoftDeletesField("___soft_deletes");
            softDeletesRatio = 1.D / (double)(1) + r.NextInt(10);
        }
        else
        {
            softDeletesRatio = 0D;
        }

        w = MockIndexWriter(dir, c, r);
        config = w.GetConfig();
        flushAt = TestUtil.NextInt(r, 10, 1000);
        if (closeAnalyzer)
        {
            analyzer = w.GetAnalyzer();
        }
        else
        {
            analyzer = null;
        }

        if (LuceneTestCase.VERBOSE)
        {
            System.@out.Println("RIW dir=" + dir);
        }

        // Make sure we sometimes test indices that don't get
        // any forced merges:
        doRandomForceMerge = !(c.GetMergePolicy() is NoMergePolicy) && r.NextBoolean();
    }

    /// <summary>
    /// Adds a Document.
    /// </summary>
    /// <remarks>@seeIndexWriter#addDocument(Iterable)</remarks>
    public virtual long AddDocument<T>(IEnumerable<T> doc)
        where T : IndexableField
    {
        LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
        long seqNo;
        if (r.NextInt(5) == 3)
        {
            // TODO: maybe, we should simply buffer up added docs
            // (but we need to clone them), and only when
            // getReader, commit, etc. are called, we do an
            // addDocuments?  Would be better testing.
            seqNo = w.AddDocuments(new AnonymousIEnumerable());
        }
        else
        {
            seqNo = w.AddDocument(doc);
        }

        MaybeFlushOrCommit();
        return seqNo;
    }

    private sealed class AnonymousIEnumerator : IEnumerator<IEnumerable<T>>
    {
        internal bool done;
        public bool HasNext()
        {
            return !done;
        }

        public void Remove()
        {
            throw new NotSupportedException();
        }

        public IEnumerable<T> Next()
        {
            if (done)
            {
                throw new InvalidOperationException();
            }

            done = true;
            return doc;
        }

        System.Collections.Generic.IEnumerable<System.T> System.Collections.Generic.IEnumerator<System.Collections.Generic.IEnumerable<System.T>>.Current
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public bool MoveNext()
        {
            throw new NotImplementedException();
        }

        public void Reset()
        {
            throw new NotImplementedException();
        }

        object System.Collections.IEnumerator.Current
        {
            get
            {
                throw new NotImplementedException();
            }
        }

        public void Dispose()
        {
            throw new NotImplementedException();
        }
    }

    private sealed class AnonymousIEnumerable : IEnumerable<IEnumerable<T>>
    {
        public IEnumerator<IEnumerable<T>> GetEnumerator()
        {
            return new AnonymousIEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    private void MaybeFlushOrCommit()
    {
        LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
        if (docCount++ == flushAt)
        {
            if (r.NextBoolean())
            {
                FlushAllBuffersSequentially();
            }
            else if (r.NextBoolean())
            {
                if (LuceneTestCase.VERBOSE)
                {
                    System.@out.Println("RIW.add/updateDocument: now doing a flush at docCount=" + docCount);
                }

                w.Flush();
            }
            else
            {
                if (LuceneTestCase.VERBOSE)
                {
                    System.@out.Println("RIW.add/updateDocument: now doing a commit at docCount=" + docCount);
                }

                w.Commit();
            }

            flushAt += TestUtil.NextInt(r, (int)((flushAtFactor * 10)), (int)((flushAtFactor * 1000)));
            if (flushAtFactor < 2E6)
            {
                // gradually but exponentially increase time b/w flushes
                flushAtFactor *= 1.05;
            }
        }
    }

    private void FlushAllBuffersSequentially()
    {
        if (LuceneTestCase.VERBOSE)
        {
            System.@out.Println("RIW.add/updateDocument: now flushing the largest writer at docCount=" + docCount);
        }

        int threadPoolSize = INDEX_WRITER_ACCESS.GetDocWriterThreadPoolSize(w);
        int numFlushes = Math.Min(1, r.NextInt(threadPoolSize + 1));
        for (int i = 0; i < numFlushes; i++)
        {
            if (w.FlushNextBuffer() == false)
            {
                // stop once we didn't flush anything
                break;
            }
        }
    }

    public virtual long AddDocuments(IEnumerable<IEnumerable<IndexableField>> docs)
    {
        LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
        long seqNo = w.AddDocuments(docs);
        MaybeFlushOrCommit();
        return seqNo;
    }

    public virtual long UpdateDocuments(Term delTerm, IEnumerable<IEnumerable<IndexableField>> docs)
    {
        LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
        long seqNo;
        if (UseSoftDeletes())
        {
            seqNo = w.SoftUpdateDocuments(delTerm, docs, new NumericDocValuesField(config.GetSoftDeletesField(), 1));
        }
        else
        {
            if (r.NextInt(10) < 3)
            {
                // 30% chance
                seqNo = w.UpdateDocuments(new TermQuery(delTerm), docs);
            }
            else
            {
                seqNo = w.UpdateDocuments(delTerm, docs);
            }
        }

        MaybeFlushOrCommit();
        return seqNo;
    }

    private bool UseSoftDeletes()
    {
        return r.NextDouble() < softDeletesRatio;
    }

    /// <summary>
    /// Updates a document.
    /// </summary>
    /// <remarks>@seeIndexWriter#updateDocument(Term, Iterable)</remarks>
    public virtual long UpdateDocument<T>(Term t, IEnumerable<T> doc)
        where T : IndexableField
    {
        LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
        long seqNo;
        if (UseSoftDeletes())
        {
            if (r.NextInt(5) == 3)
            {
                seqNo = w.SoftUpdateDocuments(t, DummyArrays.AsList(doc), new NumericDocValuesField(config.GetSoftDeletesField(), 1));
            }
            else
            {
                seqNo = w.SoftUpdateDocument(t, doc, new NumericDocValuesField(config.GetSoftDeletesField(), 1));
            }
        }
        else
        {
            if (r.NextInt(5) == 3)
            {
                seqNo = w.UpdateDocuments(t, DummyArrays.AsList(doc));
            }
            else
            {
                seqNo = w.UpdateDocument(t, doc);
            }
        }

        MaybeFlushOrCommit();
        return seqNo;
    }

    public virtual long AddIndexes(params Org.Apache.Lucene.Store.Directory[] dirs)
    {
        LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
        return w.AddIndexes(dirs);
    }

    public virtual long AddIndexes(params CodecReader[] readers)
    {
        LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
        return w.AddIndexes(readers);
    }

    public virtual long UpdateNumericDocValue(Term term, string field, long value)
    {
        LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
        return w.UpdateNumericDocValue(term, field, value);
    }

    public virtual long UpdateBinaryDocValue(Term term, string field, BytesRef value)
    {
        LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
        return w.UpdateBinaryDocValue(term, field, value);
    }

    public virtual long UpdateDocValues(Term term, params Org.Apache.Lucene.Document.Field[] updates)
    {
        LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
        return w.UpdateDocValues(term, updates);
    }

    public virtual long DeleteDocuments(Term term)
    {
        LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
        return w.DeleteDocuments(term);
    }

    public virtual long DeleteDocuments(Query q)
    {
        LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
        return w.DeleteDocuments(q);
    }

    public virtual long Commit()
    {
        return Commit(r.NextInt(10) == 0);
    }

    public virtual long Commit(bool flushConcurrently)
    {
        LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
        if (flushConcurrently)
        {
            IList<Exception> throwableList = new CopyOnWriteArrayList();
            ThreadWrapper thread = new ThreadWrapper((() =>
            {
                try
                {
                    FlushAllBuffersSequentially();
                }
                catch (Exception e)
                {
                    throwableList.Add(e);
                }
            }));
            thread.Start();
            try
            {
                return w.Commit();
            }
            catch (Exception t)
            {
                throwableList.Add(t);
            }
            finally
            {
                try
                {
                    // make sure we wait for the thread to join otherwise it might still be processing events
                    // and the IW won't be fully closed in the case of a fatal exception
                    thread.Join();
                }
                catch (InterruptedException e)
                {
                    throwableList.Add(e);
                }
            }

            if (throwableList.Count != 0)
            {
                Exception primary = throwableList[0];
                for (int i = 1; i < throwableList.Count; i++)
                {
                    primary.AddSuppressed(throwableList[i]);
                }

                if (primary is System.IO.IOException)
                {
                    throw (System.IO.IOException)(primary);
                }
                else if (primary is Exception)
                {
                    throw (Exception)(primary);
                }
                else
                {
                    throw new InvalidOperationException(primary);
                }
            }
        }

        return w.Commit();
    }

    public virtual IndexWriter.DocStats GetDocStats()
    {
        return w.GetDocStats();
    }

    public virtual long DeleteAll()
    {
        return w.DeleteAll();
    }

    public virtual Org.Apache.Lucene.Index.DirectoryReader GetReader()
    {
        LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
        return GetReader(true, false);
    }

    private bool doRandomForceMerge;
    private bool doRandomForceMergeAssert;
    public virtual void ForceMergeDeletes(bool doWait)
    {
        LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
        w.ForceMergeDeletes(doWait);
    }

    public virtual void ForceMergeDeletes()
    {
        LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
        w.ForceMergeDeletes();
    }

    public virtual void SetDoRandomForceMerge(bool v)
    {
        doRandomForceMerge = v;
    }

    public virtual void SetDoRandomForceMergeAssert(bool v)
    {
        doRandomForceMergeAssert = v;
    }

    private void DoRandomForceMerge()
    {
        if (doRandomForceMerge)
        {
            int segCount = INDEX_WRITER_ACCESS.GetSegmentCount(w);
            if (r.NextBoolean() || segCount == 0)
            {
                // full forceMerge
                if (LuceneTestCase.VERBOSE)
                {
                    System.@out.Println("RIW: doRandomForceMerge(1)");
                }

                w.ForceMerge(1);
            }
            else if (r.NextBoolean())
            {
                // partial forceMerge
                int limit = TestUtil.NextInt(r, 1, segCount);
                if (LuceneTestCase.VERBOSE)
                {
                    System.@out.Println("RIW: doRandomForceMerge(" + limit + ")");
                }

                w.ForceMerge(limit);
                if (limit == 1 || (config.GetMergePolicy() is TieredMergePolicy) == false)
                {
                    if (!(!doRandomForceMergeAssert || INDEX_WRITER_ACCESS.GetSegmentCount(w) <= limit))
                        Debug.Fail("limit=" + limit + " actual=" + INDEX_WRITER_ACCESS.GetSegmentCount(w));
                }
            }
            else
            {
                if (LuceneTestCase.VERBOSE)
                {
                    System.@out.Println("RIW: do random forceMergeDeletes()");
                }

                w.ForceMergeDeletes();
            }
        }
    }

    public virtual Org.Apache.Lucene.Index.DirectoryReader GetReader(bool applyDeletions, bool writeAllDeletes)
    {
        LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
        getReaderCalled = true;
        if (r.NextInt(20) == 2)
        {
            DoRandomForceMerge();
        }

        if (!applyDeletions || r.NextBoolean())
        {
            // if we have soft deletes we can't open from a directory
            if (LuceneTestCase.VERBOSE)
            {
                System.@out.Println("RIW.getReader: use NRT reader");
            }

            if (r.NextInt(5) == 1)
            {
                w.Commit();
            }

            return INDEX_WRITER_ACCESS.GetReader(w, applyDeletions, writeAllDeletes);
        }
        else
        {
            if (LuceneTestCase.VERBOSE)
            {
                System.@out.Println("RIW.getReader: open new reader");
            }

            w.Commit();
            if (r.NextBoolean())
            {
                Org.Apache.Lucene.Index.DirectoryReader reader = DirectoryReader.Open(w.GetDirectory());
                if (config.GetSoftDeletesField() != null)
                {
                    return new SoftDeletesDirectoryReaderWrapper(reader, config.GetSoftDeletesField());
                }
                else
                {
                    return reader;
                }
            }
            else
            {
                return INDEX_WRITER_ACCESS.GetReader(w, applyDeletions, writeAllDeletes);
            }
        }
    }

    /// <summary>
    /// Close this writer.
    /// </summary>
    /// <remarks>@seeIndexWriter#close()</remarks>
    public virtual void Dispose()
    {
        bool success = false;
        try
        {
            if (INDEX_WRITER_ACCESS.IsClosed(w) == false)
            {
                LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
            }

            // if someone isn't using getReader() API, we want to be sure to
            // forceMerge since presumably they might open a reader on the dir.
            if (getReaderCalled == false && r.NextInt(8) == 2 && INDEX_WRITER_ACCESS.IsClosed(w) == false)
            {
                DoRandomForceMerge();
                if (config.GetCommitOnClose() == false)
                {
                    // index may have changed, must commit the changes, or otherwise they are discarded by the
                    // call to close()
                    w.Commit();
                }
            }

            success = true;
        }
        finally
        {
            if (success)
            {
                IOUtils.Dispose(w, analyzer);
            }
            else
            {
                IOUtils.CloseWhileHandlingException(w, analyzer);
            }
        }
    }

    /// <summary>
    /// Forces a forceMerge.
    /// 
    /// <p>NOTE: this should be avoided in tests unless absolutely necessary, as it will result in less
    /// test coverage.
    /// </summary>
    /// <remarks>@seeIndexWriter#forceMerge(int)</remarks>
    public virtual void ForceMerge(int maxSegmentCount)
    {
        LuceneTestCase.MaybeChangeLiveIndexWriterConfig(r, config);
        w.ForceMerge(maxSegmentCount);
    }

    internal sealed class TestPointInfoStream : InfoStream
    {
        private readonly InfoStream @delegate;
        private readonly TestPoint testPoint;
        public TestPointInfoStream(InfoStream @delegate, TestPoint testPoint)
        {
            this.@delegate = @delegate == null ? new NullInfoStream() : @delegate;
            this.testPoint = testPoint;
        }

        public override void Dispose()
        {
            @delegate.Dispose();
        }

        public override void Message(string component, string message)
        {
            if ("TP".Equals(component))
            {
                testPoint.Apply(message);
            }

            if (@delegate.IsEnabled(component))
            {
                @delegate.Message(component, message);
            }
        }

        public override bool IsEnabled(string component)
        {
            return "TP".Equals(component) || @delegate.IsEnabled(component);
        }
    }

    /// <summary>
    /// Writes all in-memory segments to the {@link Directory}.
    /// </summary>
    public void Flush()
    {
        w.Flush();
    }

    /// <summary>
    /// Simple interface that is executed for each <code>TP</code> {@link InfoStream} component
    /// message. See also {@link RandomIndexWriter#mockIndexWriter(Random, Directory,
    /// IndexWriterConfig, TestPoint)}
    /// </summary>
    public interface TestPoint
    {
        void Apply(string message);
    }
}