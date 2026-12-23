using Lucene.Codecs;
using Lucene.Document;
using Lucene.Search;
using Lucene.Store;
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
using Version = Lucene.Util.Version;

namespace Lucene.Index;
public class TestPendingSoftDeletes : TestPendingDeletes
{
    protected override PendingSoftDeletes NewPendingDeletes(SegmentCommitInfo commitInfo)
    {
        return new PendingSoftDeletes("_soft_deletes", commitInfo);
    }

    public virtual void TestHardDeleteSoftDeleted()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(NoMergePolicy.INSTANCE).SetSoftDeletesField("_soft_deletes").SetMaxBufferedDocs(10).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("_soft_deletes", 1));
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "2"), doc, new NumericDocValuesField("_soft_deletes", 1));
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "2"), doc, new NumericDocValuesField("_soft_deletes", 1));
        writer.Commit();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(1, reader.Leaves().Count);
        SegmentReader segmentReader = (SegmentReader)(reader.Leaves()[0].Reader());
        SegmentCommitInfo segmentInfo = segmentReader.GetSegmentInfo();
        PendingSoftDeletes pendingSoftDeletes = NewPendingDeletes(segmentInfo);
        pendingSoftDeletes.OnNewReader(segmentReader, segmentInfo);
        AssertEquals(0, pendingSoftDeletes.NumPendingDeletes());
        AssertEquals(1, pendingSoftDeletes.GetDelCount());
        AssertTrue(pendingSoftDeletes.GetLiveDocs()[0]);
        AssertFalse(pendingSoftDeletes.GetLiveDocs()[1]);
        AssertTrue(pendingSoftDeletes.GetLiveDocs()[2]);
        AssertNull(pendingSoftDeletes.GetHardLiveDocs());
        AssertTrue(pendingSoftDeletes.Delete(1));
        AssertEquals(0, pendingSoftDeletes.NumPendingDeletes());
        // transferred the delete
        AssertEquals(-1, pendingSoftDeletes.pendingDeleteCount);
        AssertEquals(1, pendingSoftDeletes.GetDelCount());
        IOUtils.Dispose(reader, writer, dir);
    }

    public virtual void TestDeleteSoft()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(NoMergePolicy.INSTANCE).SetSoftDeletesField("_soft_deletes").SetMaxBufferedDocs(10).SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("_soft_deletes", 1));
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "2"), doc, new NumericDocValuesField("_soft_deletes", 1));
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "2"), doc, new NumericDocValuesField("_soft_deletes", 1));
        writer.Commit();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(1, reader.Leaves().Count);
        SegmentReader segmentReader = (SegmentReader)(reader.Leaves()[0].Reader());
        SegmentCommitInfo segmentInfo = segmentReader.GetSegmentInfo();
        PendingSoftDeletes pendingSoftDeletes = NewPendingDeletes(segmentInfo);
        pendingSoftDeletes.OnNewReader(segmentReader, segmentInfo);
        AssertEquals(0, pendingSoftDeletes.NumPendingDeletes());
        AssertEquals(1, pendingSoftDeletes.GetDelCount());
        AssertTrue(pendingSoftDeletes.GetLiveDocs()[0]);
        AssertFalse(pendingSoftDeletes.GetLiveDocs()[1]);
        AssertTrue(pendingSoftDeletes.GetLiveDocs()[2]);
        AssertNull(pendingSoftDeletes.GetHardLiveDocs());
        // pass reader again
        Bits liveDocs = pendingSoftDeletes.GetLiveDocs();
        pendingSoftDeletes.OnNewReader(segmentReader, segmentInfo);
        AssertEquals(0, pendingSoftDeletes.NumPendingDeletes());
        AssertEquals(1, pendingSoftDeletes.GetDelCount());
        AssertSame(liveDocs, pendingSoftDeletes.GetLiveDocs());
        // now apply a hard delete
        writer.DeleteDocuments(new Term("id", "1"));
        writer.Commit();
        IOUtils.Dispose(reader);
        reader = DirectoryReader.Open(dir);
        AssertEquals(1, reader.Leaves().Count);
        segmentReader = (SegmentReader)(reader.Leaves()[0].Reader());
        segmentInfo = segmentReader.GetSegmentInfo();
        pendingSoftDeletes = NewPendingDeletes(segmentInfo);
        pendingSoftDeletes.OnNewReader(segmentReader, segmentInfo);
        AssertEquals(0, pendingSoftDeletes.NumPendingDeletes());
        AssertEquals(2, pendingSoftDeletes.GetDelCount());
        AssertFalse(pendingSoftDeletes.GetLiveDocs()[0]);
        AssertFalse(pendingSoftDeletes.GetLiveDocs()[1]);
        AssertTrue(pendingSoftDeletes.GetLiveDocs()[2]);
        AssertNotNull(pendingSoftDeletes.GetHardLiveDocs());
        AssertFalse(pendingSoftDeletes.GetHardLiveDocs()[0]);
        AssertTrue(pendingSoftDeletes.GetHardLiveDocs()[1]);
        AssertTrue(pendingSoftDeletes.GetHardLiveDocs()[2]);
        IOUtils.Dispose(reader, writer, dir);
    }

    public virtual void TestApplyUpdates()
    {
        Lucene.Store.Directory dir = new ByteBuffersDirectory();
        Lucene.Index.SegmentInfo si = new Lucene.Index.SegmentInfo(dir, Version.LATEST, Version.LATEST, "test", 10, false, false, Codec.GetDefault(), Collections.EmptyMap<string, string>(), StringHelper.RandomId(), new Dictionary<string, string>(), null);
        SegmentCommitInfo commitInfo = new SegmentCommitInfo(si, 0, 0, -1, -1, -1, StringHelper.RandomId());
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig());
        for (int i = 0; i < si.MaxDoc(); i++)
        {
            writer.AddDocument(new Lucene.Document.Document());
        }

        writer.ForceMerge(1);
        writer.Commit();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(writer);
        AssertEquals(1, reader.Leaves().Count);
        SegmentReader segmentReader = (SegmentReader)(reader.Leaves()[0].Reader());
        PendingSoftDeletes deletes = NewPendingDeletes(commitInfo);
        deletes.OnNewReader(segmentReader, commitInfo);
        reader.Dispose();
        writer.Dispose();
        FieldInfo fieldInfo = new FieldInfo("_soft_deletes", 1, false, false, false, IndexOptions.NONE, DocValuesType.NUMERIC, DocValuesSkipIndexType.NONE, 0, Collections.EmptyMap<string, string>(), 0, 0, 0, 0, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN, true, false);
        IList<int> docsDeleted = DummyArrays.AsList(1, 3, 7, 8, DocIdSetIterator.NO_MORE_DOCS);
        IList<DocValuesFieldUpdates> updates = DummyArrays.AsList(SingleUpdate(docsDeleted, 10, true));
        foreach (DocValuesFieldUpdates update in updates)
        {
            deletes.OnDocValuesUpdate(fieldInfo, update.GetEnumerator());
        }

        AssertEquals(0, deletes.NumPendingDeletes());
        AssertEquals(4, deletes.GetDelCount());
        AssertTrue(deletes.GetLiveDocs()[0]);
        AssertFalse(deletes.GetLiveDocs()[1]);
        AssertTrue(deletes.GetLiveDocs()[2]);
        AssertFalse(deletes.GetLiveDocs()[3]);
        AssertTrue(deletes.GetLiveDocs()[4]);
        AssertTrue(deletes.GetLiveDocs()[5]);
        AssertTrue(deletes.GetLiveDocs()[6]);
        AssertFalse(deletes.GetLiveDocs()[7]);
        AssertFalse(deletes.GetLiveDocs()[8]);
        AssertTrue(deletes.GetLiveDocs()[9]);
        docsDeleted = DummyArrays.AsList(1, 2, DocIdSetIterator.NO_MORE_DOCS);
        updates = DummyArrays.AsList(SingleUpdate(docsDeleted, 10, true));
        fieldInfo = new FieldInfo("_soft_deletes", 1, false, false, false, IndexOptions.NONE, DocValuesType.NUMERIC, DocValuesSkipIndexType.NONE, 1, Collections.EmptyMap<string, string>(), 0, 0, 0, 0, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN, true, false);
        foreach (DocValuesFieldUpdates update in updates)
        {
            deletes.OnDocValuesUpdate(fieldInfo, update.GetEnumerator());
        }

        AssertEquals(0, deletes.NumPendingDeletes());
        AssertEquals(5, deletes.GetDelCount());
        AssertTrue(deletes.GetLiveDocs()[0]);
        AssertFalse(deletes.GetLiveDocs()[1]);
        AssertFalse(deletes.GetLiveDocs()[2]);
        AssertFalse(deletes.GetLiveDocs()[3]);
        AssertTrue(deletes.GetLiveDocs()[4]);
        AssertTrue(deletes.GetLiveDocs()[5]);
        AssertTrue(deletes.GetLiveDocs()[6]);
        AssertFalse(deletes.GetLiveDocs()[7]);
        AssertFalse(deletes.GetLiveDocs()[8]);
        AssertTrue(deletes.GetLiveDocs()[9]);
    }

    public virtual void TestUpdateAppliedOnlyOnce()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(NoMergePolicy.INSTANCE) /* prevent deletes from triggering merges */ .SetSoftDeletesField("_soft_deletes").SetMaxBufferedDocs(3) /* make sure we write one segment */ .SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("_soft_deletes", 1));
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "2"), doc, new NumericDocValuesField("_soft_deletes", 1));
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "2"), doc, new NumericDocValuesField("_soft_deletes", 1));
        writer.Commit();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(1, reader.Leaves().Count);
        SegmentReader segmentReader = (SegmentReader)(reader.Leaves()[0].Reader());
        SegmentCommitInfo segmentInfo = segmentReader.GetSegmentInfo();
        PendingDeletes deletes = NewPendingDeletes(segmentInfo);
        deletes.OnNewReader(segmentReader, segmentInfo);
        FieldInfo fieldInfo = new FieldInfo("_soft_deletes", 1, false, false, false, IndexOptions.NONE, DocValuesType.NUMERIC, DocValuesSkipIndexType.NONE, segmentInfo.GetNextDocValuesGen(), Collections.EmptyMap<string, string>(), 0, 0, 0, 0, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN, true, false);
        IList<int> docsDeleted = DummyArrays.AsList(1, DocIdSetIterator.NO_MORE_DOCS);
        IList<DocValuesFieldUpdates> updates = DummyArrays.AsList(SingleUpdate(docsDeleted, 3, true));
        foreach (DocValuesFieldUpdates update in updates)
        {
            deletes.OnDocValuesUpdate(fieldInfo, update.GetEnumerator());
        }

        AssertEquals(0, deletes.NumPendingDeletes());
        AssertEquals(1, deletes.GetDelCount());
        AssertTrue(deletes.GetLiveDocs()[0]);
        AssertFalse(deletes.GetLiveDocs()[1]);
        AssertTrue(deletes.GetLiveDocs()[2]);
        Bits liveDocs = deletes.GetLiveDocs();
        deletes.OnNewReader(segmentReader, segmentInfo);
        // no changes we don't apply updates twice
        AssertSame(liveDocs, deletes.GetLiveDocs());
        AssertTrue(deletes.GetLiveDocs()[0]);
        AssertFalse(deletes.GetLiveDocs()[1]);
        AssertTrue(deletes.GetLiveDocs()[2]);
        AssertEquals(0, deletes.NumPendingDeletes());
        AssertEquals(1, deletes.GetDelCount());
        IOUtils.Dispose(reader, writer, dir);
    }

    public virtual void TestResetOnUpdate()
    {
        Lucene.Store.Directory dir = NewDirectory();
        Lucene.Index.IndexWriter writer = new Lucene.Index.IndexWriter(dir, NewIndexWriterConfig(NoMergePolicy.INSTANCE) /* prevent deletes from triggering merges */ .SetSoftDeletesField("_soft_deletes").SetMaxBufferedDocs(3) /* make sure we write one segment */ .SetRAMBufferSizeMB(IndexWriterConfig.DISABLE_AUTO_FLUSH));
        Lucene.Document.Document doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "1", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("_soft_deletes", 1));
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "2"), doc, new NumericDocValuesField("_soft_deletes", 1));
        doc = new Lucene.Document.Document();
        doc.Add(new StringField("id", "2", Field.Store.YES));
        writer.SoftUpdateDocument(new Term("id", "2"), doc, new NumericDocValuesField("_soft_deletes", 1));
        writer.Commit();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(1, reader.Leaves().Count);
        SegmentReader segmentReader = (SegmentReader)(reader.Leaves()[0].Reader());
        SegmentCommitInfo segmentInfo = segmentReader.GetSegmentInfo();
        PendingDeletes deletes = NewPendingDeletes(segmentInfo);
        deletes.OnNewReader(segmentReader, segmentInfo);
        FieldInfo fieldInfo = new FieldInfo("_soft_deletes", 1, false, false, false, IndexOptions.NONE, DocValuesType.NUMERIC, DocValuesSkipIndexType.NONE, segmentInfo.GetNextDocValuesGen(), Collections.EmptyMap<string, string>(), 0, 0, 0, 0, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN, true, false);
        IList<DocValuesFieldUpdates> updates = DummyArrays.AsList(SingleUpdate(DummyArrays.AsList(0, 1, DocIdSetIterator.NO_MORE_DOCS), 3, false));
        foreach (DocValuesFieldUpdates update in updates)
        {
            deletes.OnDocValuesUpdate(fieldInfo, update.GetEnumerator());
        }

        AssertEquals(0, deletes.NumPendingDeletes());
        AssertTrue(deletes.GetLiveDocs()[0]);
        AssertTrue(deletes.GetLiveDocs()[1]);
        AssertTrue(deletes.GetLiveDocs()[2]);
        Bits liveDocs = deletes.GetLiveDocs();
        deletes.OnNewReader(segmentReader, segmentInfo);
        // no changes we keep this update
        AssertSame(liveDocs, deletes.GetLiveDocs());
        AssertTrue(deletes.GetLiveDocs()[0]);
        AssertTrue(deletes.GetLiveDocs()[1]);
        AssertTrue(deletes.GetLiveDocs()[2]);
        AssertEquals(0, deletes.NumPendingDeletes());
        segmentInfo.AdvanceDocValuesGen();
        fieldInfo = new FieldInfo("_soft_deletes", 1, false, false, false, IndexOptions.NONE, DocValuesType.NUMERIC, DocValuesSkipIndexType.NONE, segmentInfo.GetNextDocValuesGen(), Collections.EmptyMap<string, string>(), 0, 0, 0, 0, VectorEncoding.FLOAT32, VectorSimilarityFunction.EUCLIDEAN, true, false);
        updates = DummyArrays.AsList(SingleUpdate(DummyArrays.AsList(1, DocIdSetIterator.NO_MORE_DOCS), 3, true));
        foreach (DocValuesFieldUpdates update in updates)
        {
            deletes.OnDocValuesUpdate(fieldInfo, update.GetEnumerator());
        }

        // no changes we keep this update
        AssertNotSame(liveDocs, deletes.GetLiveDocs());
        AssertTrue(deletes.GetLiveDocs()[0]);
        AssertFalse(deletes.GetLiveDocs()[1]);
        AssertTrue(deletes.GetLiveDocs()[2]);
        AssertEquals(0, deletes.NumPendingDeletes());
        AssertEquals(1, deletes.GetDelCount());
        IOUtils.Dispose(reader, writer, dir);
    }

    private DocValuesFieldUpdates SingleUpdate(IList<int> docsChanged, int maxDoc, bool hasValue)
    {
        return new AnonymousDocValuesFieldUpdates(maxDoc, 0, "_soft_deletes", DocValuesType.NUMERIC, hasValue, docsChanged);
    }

    private sealed class AnonymousIEnumerator : DocValuesFieldUpdates.Iterator
    {
        internal IEnumerator<int> iter;
        internal int doc = -1;
        private bool hasValue;
        private IList<int> docsChanged;

        public AnonymousIEnumerator(bool hasValue, IList<int> docsChanged)
        {
            this.hasValue = hasValue;
            this.docsChanged = docsChanged;
            iter = docsChanged.GetEnumerator();
        }

        public override int NextDoc()
        {
            return doc = iter.Next();
        }

        internal override long LongValue()
        {
            return 1;
        }

        internal override BytesRef BinaryValue()
        {
            throw new NotSupportedException();
        }

        public override int DocID()
        {
            return doc;
        }

        internal override long DelGen()
        {
            return 0;
        }

        internal override bool HasValue()
        {
            return hasValue;
        }
    }

    private sealed class AnonymousDocValuesFieldUpdates : DocValuesFieldUpdates
    {
        private readonly int maxDoc;
        private readonly long delGen;
        private readonly string field;
        private readonly DocValuesType type;
        private readonly bool hasValue;
        private readonly IList<int> docsChanged;

        public AnonymousDocValuesFieldUpdates(int maxDoc, long delGen, string field, DocValuesType type, bool hasValue, IList<int> docsChanged) : base(maxDoc, delGen, field, type)
        {
            this.maxDoc = maxDoc;
            this.delGen = delGen;
            this.field = field;
            this.type = type;
            this.hasValue = hasValue;
            this.docsChanged = docsChanged;
        }

        internal override void Add(int doc, long value)
        {
            throw new NotSupportedException();
        }

        internal override void Add(int doc, BytesRef value)
        {
            throw new NotSupportedException();
        }

        internal override void Add(int docId, Iterator iterator)
        {
            throw new NotSupportedException();
        }

        internal override Iterator GetEnumerator()
        {
            return new AnonymousIEnumerator(hasValue, docsChanged);
        }
    }
}