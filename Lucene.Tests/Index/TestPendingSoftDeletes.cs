using Lucene.Codecs;
using Lucene.Documents;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Index;

public class TestPendingSoftDeletes : TestPendingDeletes
{
    protected override PendingSoftDeletes NewPendingDeletes(SegmentCommitInfo commitInfo)
    {
        return new PendingSoftDeletes("_soft_deletes", commitInfo);
    }

    public virtual void TestHardDeleteSoftDeleted()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(NoMergePolicy.Instance);
        iwc.SoftDeletesField = "_soft_deletes";
        iwc.MaxBufferedDocs = 10;
        iwc.RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush;
        IndexWriter writer = new IndexWriter(dir, iwc);
        Document doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("_soft_deletes", 1));
        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.Yes));
        writer.SoftUpdateDocument(new Term("id", "2"), doc, new NumericDocValuesField("_soft_deletes", 1));
        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.Yes));
        writer.SoftUpdateDocument(new Term("id", "2"), doc, new NumericDocValuesField("_soft_deletes", 1));
        writer.Commit();
        DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(1, reader.Leaves.Count);
        SegmentReader segmentReader = (SegmentReader)reader.Leaves[0].Reader;
        SegmentCommitInfo segmentInfo = segmentReader.SegmentInfo;
        PendingSoftDeletes pendingSoftDeletes = NewPendingDeletes(segmentInfo);
        pendingSoftDeletes.OnNewReader(segmentReader, segmentInfo);
        AssertEquals(0, pendingSoftDeletes.NumPendingDeletes());
        AssertEquals(1, pendingSoftDeletes.DelCount);
        AssertTrue(pendingSoftDeletes.GetLiveDocs()[0]);
        AssertFalse(pendingSoftDeletes.GetLiveDocs()[1]);
        AssertTrue(pendingSoftDeletes.GetLiveDocs()[2]);
        AssertNull(pendingSoftDeletes.HardLiveDocs);
        AssertTrue(pendingSoftDeletes.Delete(1));
        AssertEquals(0, pendingSoftDeletes.NumPendingDeletes());
        // transferred the delete
        AssertEquals(-1, pendingSoftDeletes.pendingDeleteCount);
        AssertEquals(1, pendingSoftDeletes.DelCount);
        IOUtils.Dispose(reader, writer, dir);
    }

    public virtual void TestDeleteSoft()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(NoMergePolicy.Instance);
        iwc.SoftDeletesField = "_soft_deletes";
        iwc.MaxBufferedDocs = 10;
        iwc.RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush;
        IndexWriter writer = new IndexWriter(dir, iwc);
        Document doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("_soft_deletes", 1));
        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.Yes));
        writer.SoftUpdateDocument(new Term("id", "2"), doc, new NumericDocValuesField("_soft_deletes", 1));
        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.Yes));
        writer.SoftUpdateDocument(new Term("id", "2"), doc, new NumericDocValuesField("_soft_deletes", 1));
        writer.Commit();
        DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(1, reader.Leaves.Count);
        SegmentReader segmentReader = (SegmentReader)reader.Leaves[0].Reader;
        SegmentCommitInfo segmentInfo = segmentReader.SegmentInfo;
        PendingSoftDeletes pendingSoftDeletes = NewPendingDeletes(segmentInfo);
        pendingSoftDeletes.OnNewReader(segmentReader, segmentInfo);
        AssertEquals(0, pendingSoftDeletes.NumPendingDeletes());
        AssertEquals(1, pendingSoftDeletes.DelCount);
        AssertTrue(pendingSoftDeletes.GetLiveDocs()[0]);
        AssertFalse(pendingSoftDeletes.GetLiveDocs()[1]);
        AssertTrue(pendingSoftDeletes.GetLiveDocs()[2]);
        AssertNull(pendingSoftDeletes.HardLiveDocs);
        // pass reader again
        IBits liveDocs = pendingSoftDeletes.GetLiveDocs();
        pendingSoftDeletes.OnNewReader(segmentReader, segmentInfo);
        AssertEquals(0, pendingSoftDeletes.NumPendingDeletes());
        AssertEquals(1, pendingSoftDeletes.DelCount);
        AssertSame(liveDocs, pendingSoftDeletes.GetLiveDocs());
        // now apply a hard delete
        writer.DeleteDocuments(new Term("id", "1"));
        writer.Commit();
        IOUtils.Dispose(reader);
        reader = DirectoryReader.Open(dir);
        AssertEquals(1, reader.Leaves.Count);
        segmentReader = (SegmentReader)reader.Leaves[0].Reader;
        segmentInfo = segmentReader.SegmentInfo;
        pendingSoftDeletes = NewPendingDeletes(segmentInfo);
        pendingSoftDeletes.OnNewReader(segmentReader, segmentInfo);
        AssertEquals(0, pendingSoftDeletes.NumPendingDeletes());
        AssertEquals(2, pendingSoftDeletes.DelCount);
        AssertFalse(pendingSoftDeletes.GetLiveDocs()[0]);
        AssertFalse(pendingSoftDeletes.GetLiveDocs()[1]);
        AssertTrue(pendingSoftDeletes.GetLiveDocs()[2]);
        AssertNotNull(pendingSoftDeletes.HardLiveDocs);
        AssertFalse(pendingSoftDeletes.HardLiveDocs[0]);
        AssertTrue(pendingSoftDeletes.HardLiveDocs[1]);
        AssertTrue(pendingSoftDeletes.HardLiveDocs[2]);
        IOUtils.Dispose(reader, writer, dir);
    }

    public virtual void TestApplyUpdates()
    {
        Directory dir = new ByteBuffersDirectory();
        SegmentInfo si = new SegmentInfo(dir, Version.Latest, Version.Latest, "test", 10, false, false, Codec.Default, Collections.EmptyMap<string, string>(), StringHelper.RandomId(), new Dictionary<string, string>(), null);
        SegmentCommitInfo commitInfo = new SegmentCommitInfo(si, 0, 0, -1, -1, -1, StringHelper.RandomId());
        IndexWriter writer = new IndexWriter(dir, NewIndexWriterConfig());
        for (int i = 0; i < si.MaxDoc; i++)
        {
            writer.AddDocument(new Document());
        }

        writer.ForceMerge(1);
        writer.Commit();
        DirectoryReader reader = DirectoryReader.Open(writer);
        AssertEquals(1, reader.Leaves.Count);
        SegmentReader segmentReader = (SegmentReader)reader.Leaves[0].Reader;
        PendingSoftDeletes deletes = NewPendingDeletes(commitInfo);
        deletes.OnNewReader(segmentReader, commitInfo);
        reader.Dispose();
        writer.Dispose();
        FieldInfo fieldInfo = new FieldInfo("_soft_deletes", 1, false, false, false, IndexOptions.None, DocValuesType.Numeric, DocValuesSkipIndexType.None, 0, Collections.EmptyMap<string, string>(), 0, 0, 0, 0, VectorEncoding.Float32, VectorSimilarityFunction.Euclidean, true, false);
        IList<int> docsDeleted = Arrays.AsList(1, 3, 7, 8, DocIdSetIterator.NoMoreDocs);
        IList<DocValuesFieldUpdates> updates = Arrays.AsList(SingleUpdate(docsDeleted, 10, true));
        foreach (DocValuesFieldUpdates update in updates)
        {
            deletes.OnDocValuesUpdate(fieldInfo, update.GetIterator());
        }

        AssertEquals(0, deletes.NumPendingDeletes());
        AssertEquals(4, deletes.DelCount);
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
        docsDeleted = Arrays.AsList(1, 2, DocIdSetIterator.NoMoreDocs);
        updates = Arrays.AsList(SingleUpdate(docsDeleted, 10, true));
        fieldInfo = new FieldInfo("_soft_deletes", 1, false, false, false, IndexOptions.None, DocValuesType.Numeric, DocValuesSkipIndexType.None, 1, Collections.EmptyMap<string, string>(), 0, 0, 0, 0, VectorEncoding.Float32, VectorSimilarityFunction.Euclidean, true, false);
        foreach (DocValuesFieldUpdates update in updates)
        {
            deletes.OnDocValuesUpdate(fieldInfo, update.GetIterator());
        }

        AssertEquals(0, deletes.NumPendingDeletes());
        AssertEquals(5, deletes.DelCount);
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
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(NoMergePolicy.Instance); // prevent deletes from triggering merges
        iwc.SoftDeletesField = "_soft_deletes";
        iwc.MaxBufferedDocs = 3; // make sure we write one segment
        iwc.RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush;
        IndexWriter writer = new IndexWriter(dir, iwc);
        Document doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("_soft_deletes", 1));
        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.Yes));
        writer.SoftUpdateDocument(new Term("id", "2"), doc, new NumericDocValuesField("_soft_deletes", 1));
        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.Yes));
        writer.SoftUpdateDocument(new Term("id", "2"), doc, new NumericDocValuesField("_soft_deletes", 1));
        writer.Commit();
        DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(1, reader.Leaves.Count);
        SegmentReader segmentReader = (SegmentReader)reader.Leaves[0].Reader;
        SegmentCommitInfo segmentInfo = segmentReader.SegmentInfo;
        PendingDeletes deletes = NewPendingDeletes(segmentInfo);
        deletes.OnNewReader(segmentReader, segmentInfo);
        FieldInfo fieldInfo = new FieldInfo("_soft_deletes", 1, false, false, false, IndexOptions.None, DocValuesType.Numeric, DocValuesSkipIndexType.None, segmentInfo.NextDocValuesGen, Collections.EmptyMap<string, string>(), 0, 0, 0, 0, VectorEncoding.Float32, VectorSimilarityFunction.Euclidean, true, false);
        IList<int> docsDeleted = Arrays.AsList(1, DocIdSetIterator.NoMoreDocs);
        IList<DocValuesFieldUpdates> updates = Arrays.AsList(SingleUpdate(docsDeleted, 3, true));
        foreach (DocValuesFieldUpdates update in updates)
        {
            deletes.OnDocValuesUpdate(fieldInfo, update.GetIterator());
        }

        AssertEquals(0, deletes.NumPendingDeletes());
        AssertEquals(1, deletes.DelCount);
        AssertTrue(deletes.GetLiveDocs()[0]);
        AssertFalse(deletes.GetLiveDocs()[1]);
        AssertTrue(deletes.GetLiveDocs()[2]);
        IBits liveDocs = deletes.GetLiveDocs();
        deletes.OnNewReader(segmentReader, segmentInfo);
        // no changes we don't apply updates twice
        AssertSame(liveDocs, deletes.GetLiveDocs());
        AssertTrue(deletes.GetLiveDocs()[0]);
        AssertFalse(deletes.GetLiveDocs()[1]);
        AssertTrue(deletes.GetLiveDocs()[2]);
        AssertEquals(0, deletes.NumPendingDeletes());
        AssertEquals(1, deletes.DelCount);
        IOUtils.Dispose(reader, writer, dir);
    }

    public virtual void TestResetOnUpdate()
    {
        Directory dir = NewDirectory();
        IndexWriterConfig iwc = NewIndexWriterConfig(NoMergePolicy.Instance); // prevent deletes from triggering merges
        iwc.SoftDeletesField = "_soft_deletes";
        iwc.MaxBufferedDocs = 3; // make sure we write one segment
        iwc.RAMBufferSizeMB = IndexWriterConfig.DisableAutoFlush;
        IndexWriter writer = new IndexWriter(dir, iwc);
        Document doc = new Document();
        doc.Add(new StringField("id", "1", Field.Store.Yes));
        writer.SoftUpdateDocument(new Term("id", "1"), doc, new NumericDocValuesField("_soft_deletes", 1));
        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.Yes));
        writer.SoftUpdateDocument(new Term("id", "2"), doc, new NumericDocValuesField("_soft_deletes", 1));
        doc = new Document();
        doc.Add(new StringField("id", "2", Field.Store.Yes));
        writer.SoftUpdateDocument(new Term("id", "2"), doc, new NumericDocValuesField("_soft_deletes", 1));
        writer.Commit();
        DirectoryReader reader = DirectoryReader.Open(dir);
        AssertEquals(1, reader.Leaves.Count);
        SegmentReader segmentReader = (SegmentReader)reader.Leaves[0].Reader;
        SegmentCommitInfo segmentInfo = segmentReader.SegmentInfo;
        PendingDeletes deletes = NewPendingDeletes(segmentInfo);
        deletes.OnNewReader(segmentReader, segmentInfo);
        FieldInfo fieldInfo = new FieldInfo("_soft_deletes", 1, false, false, false, IndexOptions.None, DocValuesType.Numeric, DocValuesSkipIndexType.None, segmentInfo.NextDocValuesGen, Collections.EmptyMap<string, string>(), 0, 0, 0, 0, VectorEncoding.Float32, VectorSimilarityFunction.Euclidean, true, false);
        IList<DocValuesFieldUpdates> updates = Arrays.AsList(SingleUpdate(Arrays.AsList(0, 1, DocIdSetIterator.NoMoreDocs), 3, false));
        foreach (DocValuesFieldUpdates update in updates)
        {
            deletes.OnDocValuesUpdate(fieldInfo, update.GetIterator());
        }

        AssertEquals(0, deletes.NumPendingDeletes());
        AssertTrue(deletes.GetLiveDocs()[0]);
        AssertTrue(deletes.GetLiveDocs()[1]);
        AssertTrue(deletes.GetLiveDocs()[2]);
        IBits liveDocs = deletes.GetLiveDocs();
        deletes.OnNewReader(segmentReader, segmentInfo);
        // no changes we keep this update
        AssertSame(liveDocs, deletes.GetLiveDocs());
        AssertTrue(deletes.GetLiveDocs()[0]);
        AssertTrue(deletes.GetLiveDocs()[1]);
        AssertTrue(deletes.GetLiveDocs()[2]);
        AssertEquals(0, deletes.NumPendingDeletes());
        segmentInfo.AdvanceDocValuesGen();
        fieldInfo = new FieldInfo("_soft_deletes", 1, false, false, false, IndexOptions.None, DocValuesType.Numeric, DocValuesSkipIndexType.None, segmentInfo.NextDocValuesGen, Collections.EmptyMap<string, string>(), 0, 0, 0, 0, VectorEncoding.Float32, VectorSimilarityFunction.Euclidean, true, false);
        updates = Arrays.AsList(SingleUpdate(Arrays.AsList(1, DocIdSetIterator.NoMoreDocs), 3, true));
        foreach (DocValuesFieldUpdates update in updates)
        {
            deletes.OnDocValuesUpdate(fieldInfo, update.GetIterator());
        }

        // no changes we keep this update
        AssertNotSame(liveDocs, deletes.GetLiveDocs());
        AssertTrue(deletes.GetLiveDocs()[0]);
        AssertFalse(deletes.GetLiveDocs()[1]);
        AssertTrue(deletes.GetLiveDocs()[2]);
        AssertEquals(0, deletes.NumPendingDeletes());
        AssertEquals(1, deletes.DelCount);
        IOUtils.Dispose(reader, writer, dir);
    }

    private DocValuesFieldUpdates SingleUpdate(IList<int> docsChanged, int maxDoc, bool hasValue)
    {
        return new AnonymousDocValuesFieldUpdates(maxDoc, 0, "_soft_deletes", DocValuesType.Numeric, hasValue, docsChanged);
    }

    private sealed class AnonymousIEnumerator : DocValuesFieldUpdates.Iterator
    {
        internal IEnumerator<int> iter;
        internal int doc = -1;
        private bool hasValue;

        public AnonymousIEnumerator(bool hasValue, IList<int> docsChanged)
        {
            this.hasValue = hasValue;
            iter = docsChanged.GetEnumerator();
        }

        public override int NextDoc()
        {
            return doc = iter.Next();
        }

        internal override long LongValue => 1;

        internal override BytesRef BinaryValue
        {
            get
            {
                throw new NotSupportedException();
            }
        }

        public override int DocID => doc;

        internal override long DelGen()
        {
            return 0;
        }

        internal override bool HasValue => hasValue;
    }

    private sealed class AnonymousDocValuesFieldUpdates : DocValuesFieldUpdates
    {
        private readonly bool hasValue;
        private readonly IList<int> docsChanged;

        public AnonymousDocValuesFieldUpdates(int maxDoc, long delGen, string field, DocValuesType type, bool hasValue, IList<int> docsChanged) : base(maxDoc, delGen, field, type)
        {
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

        internal override Iterator GetIterator()
        {
            return new AnonymousIEnumerator(hasValue, docsChanged);
        }
    }
}
