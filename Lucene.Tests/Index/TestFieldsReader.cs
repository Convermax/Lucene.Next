using Lucene.Documents;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Index;
using Lucene.Tests.Util;

namespace Lucene.Index;

public class TestFieldsReader : LuceneTestCase
{
    private static Directory dir;
    private static Document testDoc;
    private static FieldInfos.Builder fieldInfos = null;
    public TestFieldsReader()
    {
        testDoc = new Document();
        fieldInfos = new FieldInfos.Builder(new FieldInfos.FieldNumbers(null, null));
        DocHelper.SetupDoc(testDoc);
        foreach (IIndexableField field in testDoc.Fields)
        {
            IIndexableFieldType ift = field.FieldType;
            fieldInfos.Add(new FieldInfo(field.Name, -1, false, ift.OmitNorms, false, ift.IndexOptions, ift.DocValuesType, ift.DocValuesSkipIndexType, -1, new Dictionary<string, string>(), 0, 0, 0, 0, VectorEncoding.Float32, VectorSimilarityFunction.Euclidean, false, false));
        }

        dir = NewDirectory();
        IndexWriterConfig conf = NewIndexWriterConfig(new MockAnalyzer(Random()));
        conf.MergePolicy = NewLogMergePolicy();
        IndexWriter writer = new IndexWriter(dir, conf);
        writer.Config.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        writer.AddDocument(testDoc);
        writer.Dispose();
    }

    public override void Dispose()
    {
        base.Dispose();
        dir.Dispose();
        dir = null;
        fieldInfos = null;
        testDoc = null;
    }

    public virtual void Test()
    {
        AssertTrue(dir != null);
        AssertTrue(fieldInfos != null);
        IndexReader reader = DirectoryReader.Open(dir);
        Document doc = reader.GetStoredFields().GetDocument(0);
        AssertTrue(doc != null);
        AssertTrue(doc.GetField(DocHelper.TextField1Key) != null);
        Field field = (Field)doc.GetField(DocHelper.TextField2Key);
        AssertTrue(field != null);
        AssertTrue(field.FieldType.StoreTermVectors);
        AssertFalse(field.FieldType.OmitNorms);
        AssertTrue(field.FieldType.IndexOptions == IndexOptions.DocsAndFreqsAndPositions);
        field = (Field)doc.GetField(DocHelper.TextField3Key);
        AssertTrue(field != null);
        AssertFalse(field.FieldType.StoreTermVectors);
        AssertTrue(field.FieldType.OmitNorms);
        AssertTrue(field.FieldType.IndexOptions == IndexOptions.DocsAndFreqsAndPositions);
        field = (Field)doc.GetField(DocHelper.NoTfKey);
        AssertTrue(field != null);
        AssertFalse(field.FieldType.StoreTermVectors);
        AssertFalse(field.FieldType.OmitNorms);
        AssertTrue(field.FieldType.IndexOptions == IndexOptions.Docs);
        DocumentStoredFieldVisitor visitor = new DocumentStoredFieldVisitor(DocHelper.TextField3Key);
        reader.GetStoredFields().VisitDocument(0, visitor);
        IList<IIndexableField> fields = visitor.Document.Fields;
        AssertEquals(1, fields.Count);
        AssertEquals(DocHelper.TextField3Key, fields[0].Name);
        reader.Dispose();
    }

    public class FaultyFSDirectory : FilterDirectory
    {
        internal AtomicBoolean doFail = new AtomicBoolean();
        public FaultyFSDirectory(Directory fsDir) : base(fsDir)
        {
        }

        public override IndexInput OpenInput(string name, IOContext context)
        {
            return new FaultyIndexInput(doFail, @in.OpenInput(name, context));
        }

        public virtual void StartFailing()
        {
            doFail.Set(true);
        }
    }

    private class FaultyIndexInput : BufferedIndexInput
    {
        private readonly AtomicBoolean doFail;
        internal IndexInput @delegate;
        internal int count;
        public FaultyIndexInput(AtomicBoolean doFail, IndexInput @delegate) : base("FaultyIndexInput(" + @delegate + ")", BufferedIndexInput.DefaultBufferSize)
        {
            this.@delegate = @delegate;
            this.doFail = doFail;
        }

        private void SimOutage()
        {
            if (doFail.Get() && count++ % 2 == 1)
            {
                throw new IOException("Simulated network outage");
            }
        }

        protected override void ReadInternal(ByteBuffer b)
        {
            SimOutage();
            @delegate.Seek(FilePointer);
            @delegate.ReadBytes(b.Array, b.Position, b.Remaining);
            b.Position = b.Limit;
        }

        protected override void SeekInternal(long pos)
        {
        }

        public override long Length => @delegate.Length;

        public override void Dispose()
        {
            @delegate.Dispose();
        }

        public override FaultyIndexInput Clone()
        {
            FaultyIndexInput i = new FaultyIndexInput(doFail, @delegate.Clone());
            // seek the clone to our current position
            try
            {
                i.Seek(FilePointer);
            }
            catch (IOException e)
            {
                throw new Exception(nameof(IOException), e);
            }

            return i;
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            IndexInput slice = @delegate.Slice(sliceDescription, offset, length);
            return new FaultyIndexInput(doFail, slice);
        }
    }

    // LUCENE-1262
    public virtual void TestExceptions()
    {
        FileSystemInfo indexDir = CreateTempDir("testfieldswriterexceptions");
        Directory fsDir = NewFSDirectory(indexDir);
        FaultyFSDirectory dir = new FaultyFSDirectory(fsDir);
        IndexWriterConfig iwc = NewIndexWriterConfig(new MockAnalyzer(Random()));
        iwc.OpenMode = OpenMode.Create;
        IndexWriter writer = new IndexWriter(dir, iwc);
        for (int i = 0; i < 2; i++)
            writer.AddDocument(testDoc);
        writer.ForceMerge(1);
        writer.Dispose();
        IndexReader reader = DirectoryReader.Open(dir);
        dir.StartFailing();
        bool exc = false;
        StoredFields storedFields = reader.GetStoredFields();
        for (int i = 0; i < 2; i++)
        {
            try
            {
                storedFields.GetDocument(i);
            }
            catch (IOException)
            {
                // expected
                exc = true;
            }

            try
            {
                storedFields.GetDocument(i);
            }
            catch (IOException)
            {
                // expected
                exc = true;
            }
        }

        AssertTrue(exc);
        reader.Dispose();
        dir.Dispose();
    }
}
