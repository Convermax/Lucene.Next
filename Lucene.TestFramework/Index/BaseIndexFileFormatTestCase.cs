using System.Collections.Concurrent;
using System.Text;
using Lucene.Analysis;
using Lucene.Codecs;
using Lucene.Codecs.SimpleText;
using Lucene.Documents;
using Lucene.Index;
using Lucene.Internal.Tests;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
using Lucene.Tests.Util;
using Lucene.Util;
using Xunit;

namespace Lucene.Tests.Index;

public abstract class BaseIndexFileFormatTestCase : LuceneTestCase
{
    private static readonly IIndexWriterAccess IndexWriterAccess = TestSecrets.IndexWriterAccess;
    // metadata or Directory-level objects
    private static readonly HashSet<Type> ExcludedClasses = Collections.NewSetFromMap(new IdentityHashMap<Type, Type>());
    static BaseIndexFileFormatTestCase()
    {
        // Directory objects, don't take into account, e.g. the NIO buffers
        ExcludedClasses.Add(typeof(Directory));
        ExcludedClasses.Add(typeof(IndexInput));
        // used for thread management, not by the index
        ExcludedClasses.Add(typeof(CloseableThreadLocal<>));
        ExcludedClasses.Add(typeof(ThreadLocal<>));
        // don't follow references to the top-level reader
        ExcludedClasses.Add(typeof(IndexReader));
        ExcludedClasses.Add(typeof(IndexReaderContext));
        // usually small but can bump memory usage for
        // memory-efficient things like stored fields
        ExcludedClasses.Add(typeof(FieldInfos));
        ExcludedClasses.Add(typeof(SegmentInfo));
        ExcludedClasses.Add(typeof(SegmentCommitInfo));
        ExcludedClasses.Add(typeof(FieldInfo));
        // constant overhead is typically due to strings
        // TODO: can we remove this and still pass the test consistently
        ExcludedClasses.Add(typeof(string));
    }

    internal class Accumulator : RamUsageTester.Accumulator
    {
        private readonly object root;
        internal Accumulator(object root)
        {
            this.root = root;
        }

        public override long AccumulateObject(object o, long shallowSize, IDictionary<System.Reflection.FieldInfo, object> fieldValues, ICollection<object> queue)
        {
            for (Type clazz = o.GetType(); clazz != null; clazz = clazz.GetSuperclass())
            {
                if (ExcludedClasses.Contains(clazz) && o != root)
                {
                    return 0;
                }
            }

            // we have no way to estimate the size of these things in codecs although
            // something like a Collections.newSetFromMap(new HashMap<>()) uses quite
            // some memory... So for now the test ignores the overhead of such
            // collections but can we do better?
            long v;
            if (o is ICollection<object>)
            {
                ICollection<object> coll = (ICollection<object>)o;
                queue.AddAll((ICollection<object>)o);
                v = (long)coll.Count * RamUsageEstimator.NumBytesObjectRef;
            }
            else if (o is Dictionary<object, object>)
            {
                Dictionary<object, object> map = (Dictionary<object, object>)o;
                queue.AddAll(map.KeySet());
                queue.AddAll(map.Values());
                v = 2L * map.Count * RamUsageEstimator.NumBytesObjectRef;
            }
            else
            {
                IList<object> references = new List<object>();
                v = base.AccumulateObject(o, shallowSize, fieldValues, references);
                foreach (object r in references)
                {
                    // AssertingCodec adds Thread references to make sure objects are consumed in the right
                    // thread
                    if (r is ThreadWrapper == false)
                    {
                        queue.Add(r);
                    }
                }
            }

            return v;
        }

        public override long AccumulateArray(object array, long shallowSize, IReadOnlyList<object> values, ICollection<object> queue)
        {
            long v = base.AccumulateArray(array, shallowSize, values, queue);
            // System.out.println(array.getClass() + "=" + v);
            return v;
        }
    }

    /// <summary>
    /// Returns the codec to run tests against
    /// </summary>
    protected abstract Codec GetCodec();
    /// <summary>
    /// Returns the major version that this codec is compatible with.
    /// </summary>
    protected virtual int GetCreatedVersionMajor()
    {
        return Version.Latest.Major;
    }

    /// <summary>
    /// Set the created version of the given {@link Directory} and return it.
    /// </summary>
    protected D ApplyCreatedVersionMajor<D>(D d)
        where D : Directory
    {
        if (SegmentInfos.GetLastCommitGeneration(d) != -1)
        {
            throw new ArgumentException("Cannot set the created version on a Directory that already has segments");
        }

        if (GetCreatedVersionMajor() != Version.Latest.Major || Random().NextBoolean())
        {
            new SegmentInfos(GetCreatedVersionMajor()).Commit(d);
        }

        return d;
    }

    private Codec savedCodec;
    public BaseIndexFileFormatTestCase(ITestOutputHelper? helper = default) : base(helper)
    {
        // set the default codec, so adding test cases to this isn't fragile
        savedCodec = Codec.Default;
        Codec.Default = GetCodec();
    }

    public override void Dispose()
    {
        // restore
        Codec.Default = savedCodec;
        base.Dispose();
    }

    /// <summary>
    /// Add random fields to the provided document.
    /// </summary>
    protected abstract void AddRandomFields(Document doc);
    private Dictionary<string, long> BytesUsedByExtension(Directory d)
    {
        Dictionary<string, long> bytesUsedByExtension = new Dictionary<string, long>();
        foreach (string file in d.ListAll())
        {
            if (IndexFileNames.CodecFilePattern.Matcher(file).Matches())
            {
                string ext = IndexFileNames.GetExtension(file);
                long previousLength = bytesUsedByExtension.ContainsKey(ext) ? bytesUsedByExtension[ext] : 0;
                bytesUsedByExtension.Put(ext, previousLength + d.GetFileLength(file));
            }
        }

        bytesUsedByExtension.KeySet().RemoveAll(ExcludedExtensionsFromByteCounts());
        return bytesUsedByExtension;
    }

    /// <summary>
    /// Return the list of extensions that should be excluded from byte counts when comparing indices
    /// that store the same content.
    /// </summary>
    protected virtual ICollection<string> ExcludedExtensionsFromByteCounts()
    {
        return new HashSet<string>(Arrays.AsList("si", "lock"));
    }

    /// <summary>
    /// The purpose of this test is to make sure that bulk merge doesn't accumulate useless data over
    /// runs.
    /// </summary>
    public virtual void TestMergeStability()
    {
        AssumeTrue("merge is not stable", MergeIsStable());
        Directory dir = ApplyCreatedVersionMajor(NewDirectory());
        // do not use newMergePolicy that might return a MockMergePolicy that ignores the no-CFS ratio
        // do not use RIW which will change things up!
        MergePolicy mp = NewTieredMergePolicy();
        IndexWriterConfig cfg = new IndexWriterConfig(new MockAnalyzer(Random())) { UseCompoundFile = false, MergePolicy = mp };
        cfg.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        if (Verbose)
        {
            cfg.InfoStream = new PrintStreamInfoStream(JavaSystem.Out);
        }

        IndexWriter w = new IndexWriter(dir, cfg);
        int numDocs = AtLeast(500);
        for (int i = 0; i < numDocs; ++i)
        {
            Document d = new Document();
            AddRandomFields(d);
            w.AddDocument(d);
        }

        w.ForceMerge(1);
        w.Commit();
        w.Dispose();
        DirectoryReader reader = DirectoryReader.Open(dir);
        Directory dir2 = ApplyCreatedVersionMajor(NewDirectory());
        mp = NewTieredMergePolicy();
        cfg = new IndexWriterConfig(new MockAnalyzer(Random())) { UseCompoundFile = false, MergePolicy = mp };
        cfg.Codec.CompoundFormat.ShouldUseCompoundFile = false;
        w = new IndexWriter(dir2, cfg);
        TestUtil.AddIndexesSlowly(w, reader);
        w.Commit();
        w.Dispose();
        AssertEquals(BytesUsedByExtension(dir), BytesUsedByExtension(dir2));
        reader.Dispose();
        dir.Dispose();
        dir2.Dispose();
    }

    protected virtual bool MergeIsStable()
    {
        return true;
    }

    /// <summary>
    /// Calls close multiple times on closeable codec apis
    /// </summary>
    public virtual void TestMultiClose()
    {
        // first make a one doc index
        Directory oneDocIndex = ApplyCreatedVersionMajor(NewDirectory());
        IndexWriter iw = new IndexWriter(oneDocIndex, new IndexWriterConfig(new MockAnalyzer(Random())));
        Document oneDoc = new Document();
        FieldType customType = new FieldType(TextField.TypeStored);
        customType.StoreTermVectors = true;
        Field customField = new Field("field", "contents", customType);
        oneDoc.Add(customField);
        oneDoc.Add(new NumericDocValuesField("field", 5));
        iw.AddDocument(oneDoc);
        LeafReader oneDocReader = GetOnlyLeafReader(DirectoryReader.Open(iw));
        iw.Dispose();
        // now feed to codec apis manually
        // we use FSDir, things like ramdir are not guaranteed to cause fails if you write to them after
        // close(), etc
        Directory dir = NewFSDirectory(CreateTempDir("justSoYouGetSomeChannelErrors"));
        Codec codec = GetCodec();
        SegmentInfo segmentInfo = new SegmentInfo(dir, Version.Latest, Version.Latest, "_0", 1, false, false, codec, Collections.EmptyMap<string, string>(), StringHelper.RandomId(), Collections.EmptyMap<string, string>(), null);
        FieldInfo proto = oneDocReader.FieldInfos.GetFieldInfo("field");
        FieldInfo field = new FieldInfo(proto.Name, proto.Number, proto.HasTermVectors, proto.OmitsNorms, proto.HasPayloads, proto.IndexOptions, proto.DocValuesType, proto.DocValuesSkipIndexType, proto.DocValuesGen, new Dictionary<string, string>(), proto.PointDimensionCount, proto.PointIndexDimensionCount, proto.PointNumBytes, proto.VectorDimension, proto.VectorEncoding, proto.VectorSimilarityFunction, proto.IsSoftDeletesField, proto.IsParentField);
        FieldInfos fieldInfos = new FieldInfos(new FieldInfo[] { field });
        SegmentWriteState writeState = new SegmentWriteState(null, dir, segmentInfo, fieldInfos, null, IOContext.Flush(new FlushInfo(1, 20)));
        SegmentReadState readState = new SegmentReadState(dir, segmentInfo, fieldInfos, IOContext.Default);
        // PostingsFormat
        NormsProducer fakeNorms = new AnonymousNormsProducer(oneDocReader);
        using (FieldsConsumer consumer = codec.PostingsFormat.GetFieldsConsumer(writeState))
        {
            Fields fields = new AnonymousFields(oneDocReader);
            consumer.Write(fields, fakeNorms);
            IOUtils.Dispose(consumer);
            IOUtils.Dispose(consumer);
        }

        using (FieldsProducer producer = codec.PostingsFormat.GetFieldsProducer(readState))
        {
            IOUtils.Dispose(producer);
            IOUtils.Dispose(producer);
        }

        // DocValuesFormat
        using (DocValuesConsumer consumer = codec.DocValuesFormat.GetFieldsConsumer(writeState))
        {
            consumer.AddNumericField(field, new AnonymousEmptyDocValuesProducer());
            IOUtils.Dispose(consumer);
            IOUtils.Dispose(consumer);
        }

        using (DocValuesProducer producer = codec.DocValuesFormat.GetFieldsProducer(readState))
        {
            IOUtils.Dispose(producer);
            IOUtils.Dispose(producer);
        }

        // NormsFormat
        using (NormsConsumer consumer = codec.NormsFormat.GetNormsConsumer(writeState))
        {
            consumer.AddNormsField(field, new AnonymousNormsProducer1());
            IOUtils.Dispose(consumer);
            IOUtils.Dispose(consumer);
        }

        using (NormsProducer producer = codec.NormsFormat.GetNormsProducer(readState))
        {
            IOUtils.Dispose(producer);
            IOUtils.Dispose(producer);
        }

        // TermVectorsFormat
        using (TermVectorsWriter consumer = codec.TermVectorsFormat.GetVectorsWriter(dir, segmentInfo, writeState.Context))
        {
            consumer.StartDocument(1);
            consumer.StartField(field, 1, false, false, false);
            consumer.StartTerm(new BytesRef("testing"), 2);
            consumer.FinishTerm();
            consumer.FinishField();
            consumer.FinishDocument();
            consumer.Finish(1);
            IOUtils.Dispose(consumer);
            IOUtils.Dispose(consumer);
        }

        using (TermVectorsReader producer = codec.TermVectorsFormat.GetVectorsReader(dir, segmentInfo, fieldInfos, readState.Context))
        {
            IOUtils.Dispose(producer);
            IOUtils.Dispose(producer);
        }

        // StoredFieldsFormat
        using (StoredFieldsWriter consumer = codec.StoredFieldsFormat.GetFieldsWriter(dir, segmentInfo, writeState.Context))
        {
            consumer.StartDocument();
            StoredValue value = customField.StoredValue;
            switch (value.Type)
            {
                case StoredValueType.Integer:
                    consumer.WriteField(field, value.IntValue);
                    break;
                case StoredValueType.Long:
                    consumer.WriteField(field, value.LongValue);
                    break;
                case StoredValueType.Float:
                    consumer.WriteField(field, value.FloatValue);
                    break;
                case StoredValueType.Double:
                    consumer.WriteField(field, value.DoubleValue);
                    break;
                case StoredValueType.Binary:
                    consumer.WriteField(field, value.BinaryValue);
                    break;
                case StoredValueType.DataInput:
                    consumer.WriteField(field, value.DataInputValue);
                    break;
                case StoredValueType.String:
                    consumer.WriteField(field, value.StringValue);
                    break;
                default:
                    throw new InvalidOperationException();
            }

            consumer.FinishDocument();
            consumer.Finish(1);
            IOUtils.Dispose(consumer);
            IOUtils.Dispose(consumer);
        }

        using (StoredFieldsReader producer = codec.StoredFieldsFormat.GetFieldsReader(dir, segmentInfo, fieldInfos, readState.Context))
        {
            IOUtils.Dispose(producer);
            IOUtils.Dispose(producer);
        }

        IOUtils.Dispose(oneDocReader, oneDocIndex, dir);
    }

    private sealed class AnonymousNormsProducer : NormsProducer
    {
        public override void Dispose()
        {
        }

        public override NumericDocValues GetNorms(FieldInfo field)
        {
            if (field.HasNorms == false)
            {
                return null;
            }

            return oneDocReader.GetNormValues(field.Name);
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
        }

        private readonly LeafReader oneDocReader;
        public AnonymousNormsProducer(LeafReader oneDocReader)
        {
            this.oneDocReader = oneDocReader;
        }
    }

    private sealed class AnonymousFields : Fields
    {
        internal readonly TreeSet<string> indexedFields;
        public override IEnumerator<string> GetEnumerator()
        {
            return indexedFields.GetEnumerator();
        }

        public override Terms GetTerms(string field)
        {
            return oneDocReader.GetTerms(field);
        }

        public override int Count => indexedFields.Count();

        private readonly LeafReader oneDocReader;
        public AnonymousFields(LeafReader oneDocReader)
        {
            this.oneDocReader = oneDocReader;
            indexedFields = new TreeSet<string>(FieldInfos.GetIndexedFields(oneDocReader));
        }
    }

    private sealed class AnonymousNumericDocValues : NumericDocValues
    {
        internal int docID = -1;
        public override int DocID => docID;

        public override int NextDoc()
        {
            docID++;
            if (docID == 1)
            {
                docID = NoMoreDocs;
            }

            return docID;
        }

        public override int Advance(int target)
        {
            if (docID <= 0 && target == 0)
            {
                docID = 0;
            }
            else
            {
                docID = NoMoreDocs;
            }

            return docID;
        }

        public override bool AdvanceExact(int target)
        {
            docID = target;
            return target == 0;
        }

        public override long Cost => 1;

        public override long LongValue => 5;
    }

    private sealed class AnonymousEmptyDocValuesProducer : EmptyDocValuesProducer
    {
        public override NumericDocValues GetNumeric(FieldInfo field)
        {
            return new AnonymousNumericDocValues();
        }
    }

    private sealed class AnonymousNumericDocValues1 : NumericDocValues
    {
        internal int docID = -1;
        public override int DocID => docID;

        public override int NextDoc()
        {
            docID++;
            if (docID == 1)
            {
                docID = NoMoreDocs;
            }

            return docID;
        }

        public override int Advance(int target)
        {
            if (docID <= 0 && target == 0)
            {
                docID = 0;
            }
            else
            {
                docID = NoMoreDocs;
            }

            return docID;
        }

        public override bool AdvanceExact(int target)
        {
            docID = target;
            return target == 0;
        }

        public override long Cost => 1;

        public override long LongValue => 5;
    }

    private sealed class AnonymousNormsProducer1 : NormsProducer
    {
        public override NumericDocValues GetNorms(FieldInfo field)
        {
            return new AnonymousNumericDocValues1();
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
        }

        public override void Dispose()
        {
        }
    }

    /// <summary>
    /// Tests exception handling on write and openInput/createOutput
    /// </summary>
     // TODO: this is really not ideal. each BaseXXXTestCase should have unit tests doing this.
    // but we use this shotgun approach to prevent bugs in the meantime: it just ensures the
    // codec does not corrupt the index or leak file handles.
    public virtual void TestRandomExceptions()
    {
        // disable slow things: we don't rely upon sleeps here.
        MockDirectoryWrapper dir = ApplyCreatedVersionMajor(NewMockDirectory());
        dir.SetThrottling(MockDirectoryWrapper.Throttling.Never);
        dir.SetUseSlowOpenClosers(false);
        // more rare
        dir.SetRandomIOExceptionRate(0.001);
        // log all exceptions we hit, in case we fail (for debugging)
        MemoryStream exceptionLog = new MemoryStream();
        StreamWriter exceptionStream = new StreamWriter(exceptionLog, Encoding.UTF8);
        exceptionStream.AutoFlush = true;
        Analyzer analyzer = new MockAnalyzer(Random());
        IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        // just for now, try to keep this test reproducible
        conf.MergeScheduler = new SerialMergeScheduler();
        conf.Codec = GetCodec();
        int numDocs = AtLeast(100);
        IndexWriter iw = new IndexWriter(dir, conf);
        try
        {
            bool allowAlreadyClosed = false;
            for (int i = 0; i < numDocs; i++)
            {
                // turn on exceptions for openInput/createOutput
                dir.SetRandomIOExceptionRateOnOpen(0.02);
                Document doc = new Document();
                doc.Add(NewStringField("id", Convert.ToString(i), Field.Store.No));
                AddRandomFields(doc);
                // single doc
                try
                {
                    iw.AddDocument(doc);
                    // we made it, sometimes delete our doc
                    iw.DeleteDocuments(new Term("id", Convert.ToString(i)));
                }
                catch (ObjectDisposedException)
                {
                    // OK: writer was closed by abort; we just reopen now:
                    dir.SetRandomIOExceptionRateOnOpen(0.0); // disable exceptions on openInput until next iteration
                    AssertTrue(IndexWriterAccess.IsDeleterClosed(iw));
                    AssertTrue(allowAlreadyClosed);
                    allowAlreadyClosed = false;
                    conf = NewIndexWriterConfig(analyzer);
                    // just for now, try to keep this test reproducible
                    conf.MergeScheduler = new SerialMergeScheduler();
                    conf.Codec = GetCodec();
                    iw = new IndexWriter(dir, conf);
                }
                catch (IOException e)
                {
                    HandleFakeIOException(e, exceptionStream);
                    allowAlreadyClosed = true;
                }

                if (Random().NextInt(23) == 0)
                {
                    // trigger flush:
                    try
                    {
                        if (Random().NextBoolean())
                        {
                            DirectoryReader ir = null;
                            try
                            {
                                ir = DirectoryReader.Open(iw, Random().NextBoolean(), false);
                                dir.SetRandomIOExceptionRateOnOpen(0.0); // disable exceptions on openInput until next iteration
                                TestUtil.CheckReader(ir);
                            }
                            finally
                            {
                                IOUtils.CloseWhileHandlingException(ir);
                            }
                        }
                        else
                        {
                            dir.SetRandomIOExceptionRateOnOpen(0.0); // disable exceptions on openInput until next iteration:
                            // or we make slowExists angry and trip a scarier assert!
                            iw.Commit();
                        }

                        if (DirectoryReader.IndexExists(dir))
                        {
                            TestUtil.CheckIndex(dir);
                        }
                    }
                    catch (ObjectDisposedException)
                    {
                        // OK: writer was closed by abort; we just reopen now:
                        dir.SetRandomIOExceptionRateOnOpen(0.0); // disable exceptions on openInput until next iteration
                        AssertTrue(IndexWriterAccess.IsDeleterClosed(iw));
                        AssertTrue(allowAlreadyClosed);
                        allowAlreadyClosed = false;
                        conf = NewIndexWriterConfig(analyzer);
                        // just for now, try to keep this test reproducible
                        conf.MergeScheduler = new SerialMergeScheduler();
                        conf.Codec = GetCodec();
                        iw = new IndexWriter(dir, conf);
                    }
                    catch (IOException e)
                    {
                        HandleFakeIOException(e, exceptionStream);
                        allowAlreadyClosed = true;
                    }
                }
            }

            try
            {
                dir.SetRandomIOExceptionRateOnOpen(0.0); // disable exceptions on openInput until next iteration:
                // or we make slowExists angry and trip a scarier assert!
                iw.Dispose();
            }
            catch (IOException e)
            {
                HandleFakeIOException(e, exceptionStream);
                try
                {
                    iw.Rollback();
                }
                catch (Exception)
                {
                }
            }

            dir.Dispose();
        }
        catch (Exception t)
        {
            JavaSystem.Out.Println("Unexpected exception: dumping fake-exception-log:...");
            exceptionStream.Flush();
            JavaSystem.Out.Println(exceptionLog.ToString(Encoding.UTF8));
            JavaSystem.Out.Flush();
            Rethrow.DoRethrow(t);
        }

        if (Verbose)
        {
            JavaSystem.Out.Println("TEST PASSED: dumping fake-exception-log:...");
            JavaSystem.Out.Println(exceptionLog.ToString(Encoding.UTF8));
        }
    }

    private void HandleFakeIOException(IOException e, StreamWriter exceptionStream)
    {
        Exception ex = e;
        while (ex != null)
        {
            if (ex.GetMessage() != null && ex.GetMessage().StartsWith("a random IOException", StringComparison.Ordinal))
            {
                exceptionStream.Println("\nTEST: got expected fake exc:" + ex.GetMessage());
                ex.PrintStackTrace(exceptionStream);
                return;
            }

            ex = ex.GetCause();
        }

        Rethrow.DoRethrow(e);
    }

    /// <summary>
    /// Returns {@code false} if only the regular fields reader should be tested, and {@code true} if
    /// only the merge instance should be tested.
    /// </summary>
    protected virtual bool ShouldTestMergeInstance()
    {
        return false;
    }

    protected DirectoryReader MaybeWrapWithMergingReader(DirectoryReader r)
    {
        if (ShouldTestMergeInstance())
        {
            r = new MergingDirectoryReaderWrapper(r);
        }

        return r;
    }

    /// <summary>
    /// A directory that tracks created files that haven't been deleted.
    /// </summary>
    protected class FileTrackingDirectoryWrapper : FilterDirectory
    {
        private readonly ConcurrentHashSet<string> files = new ConcurrentHashSet<string>();
        /// <summary>
        /// Sole constructor.
        /// </summary>
        internal FileTrackingDirectoryWrapper(Directory @in) : base(@in)
        {
        }

        /// <summary>
        /// Get the set of created files.
        /// </summary>
        public virtual ISet<string> GetFiles()
        {
            return Set.CopyOf(files);
        }

        public override IndexOutput CreateOutput(string name, IOContext context)
        {
            files.Add(name);
            return base.CreateOutput(name, context);
        }

        public override void Rename(string source, string dest)
        {
            files.TryRemove(source);
            files.Add(dest);
            base.Rename(source, dest);
        }

        public override void DeleteFile(string name)
        {
            files.TryRemove(name);
            base.DeleteFile(name);
        }
    }

    private class ReadBytesIndexInputWrapper : FilterIndexInput
    {
        private readonly Action<int> readByte;
        internal ReadBytesIndexInputWrapper(IndexInput @in, Action<int> readByte) : base(@in.ToString(), @in)
        {
            this.readByte = readByte;
        }

        public override IndexInput Clone()
        {
            return new ReadBytesIndexInputWrapper(@in.Clone(), readByte);
        }

        public override IndexInput Slice(string sliceDescription, long offset, long length)
        {
            IndexInput slice = @in.Slice(sliceDescription, offset, length);
            return new ReadBytesIndexInputWrapper(slice, (o) => readByte.Accept(checked((int)(offset + o))));
        }

        public override byte ReadByte()
        {
            readByte.Accept(checked((int)FilePointer));
            return @in.ReadByte();
        }

        public override void ReadBytes(byte[] b, int offset, int len)
        {
            int fp = checked((int)FilePointer);
            for (int i = 0; i < len; ++i)
            {
                readByte.Accept(checked(fp + i));
            }

            @in.ReadBytes(b, offset, len);
        }
    }

    /// <summary>
    /// A directory that tracks read bytes.
    /// </summary>
    protected class ReadBytesDirectoryWrapper : FilterDirectory
    {
        /// <summary>
        /// Sole constructor.
        /// </summary>
        public ReadBytesDirectoryWrapper(Directory @in) : base(@in)
        {
        }

        private readonly ConcurrentDictionary<string, FixedBitSet> readBytes = new ConcurrentDictionary<string, FixedBitSet>();
        /// <summary>
        /// Get information about which bytes have been read.
        /// </summary>
        public virtual IDictionary<string, FixedBitSet> GetReadBytes()
        {
            return Map.CopyOf(readBytes);
        }

        public override IndexInput OpenInput(string name, IOContext context)
        {
            IndexInput @in = base.OpenInput(name, context);
            FixedBitSet set = readBytes.ComputeIfAbsent(name, (_) => new FixedBitSet(MathUtils.ToIntExact(@in.Length)));
            if (set.Length != @in.Length)
            {
                throw new InvalidOperationException();
            }

            return new ReadBytesIndexInputWrapper(@in, set.Set);
        }

        public override ChecksumIndexInput OpenChecksumInput(string name)
        {
            ChecksumIndexInput @in = base.OpenChecksumInput(name);
            FixedBitSet set = readBytes.ComputeIfAbsent(name, (_) => new FixedBitSet(MathUtils.ToIntExact(@in.Length)));
            if (set.Length != @in.Length)
            {
                throw new InvalidOperationException();
            }

            return new AnonymousChecksumIndexInput(@in.ToString(), set, @in);
        }

        private sealed class AnonymousChecksumIndexInput : ChecksumIndexInput
        {
            public override void ReadBytes(byte[] b, int offset, int len)
            {
                int fp = checked((int)FilePointer);
                set.Set(fp, checked(fp + len));
                @in.ReadBytes(b, offset, len);
            }

            public override byte ReadByte()
            {
                set.Set(checked((int)FilePointer));
                return @in.ReadByte();
            }

            public override IndexInput Slice(string sliceDescription, long offset, long length)
            {
                throw new NotSupportedException();
            }

            public override long Length => @in.Length;

            public override long FilePointer => @in.FilePointer;

            public override void Dispose()
            {
                @in.Dispose();
            }

            public override long Checksum => @in.Checksum;

            private readonly FixedBitSet set;
            private readonly ChecksumIndexInput @in;

            public AnonymousChecksumIndexInput(string resourceDescription, FixedBitSet set, ChecksumIndexInput @in) : base(resourceDescription)
            {
                this.set = set;
                this.@in = @in;
            }
        }

        public override IndexOutput CreateOutput(string name, IOContext context)
        {
            throw new NotSupportedException();
        }

        public override IndexOutput CreateTempOutput(string prefix, string suffix, IOContext context)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>
    /// This test is the best effort at verifying that checkIntegrity doesn't miss any files. It tests
    /// that the combination of opening a reader and calling checkIntegrity on it reads all bytes of
    /// all files.
    /// </summary>
    public virtual void TestCheckIntegrityReadsAllBytes()
    {
        AssumeFalse("SimpleText doesn't store checksums of its files", GetCodec() is SimpleTextCodec);
        FileTrackingDirectoryWrapper dir = new FileTrackingDirectoryWrapper(NewDirectory());
        ApplyCreatedVersionMajor(dir);
        IndexWriterConfig cfg = new IndexWriterConfig(new MockAnalyzer(Random()));
        IndexWriter w = new IndexWriter(dir, cfg);
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; ++i)
        {
            Document d = new Document();
            AddRandomFields(d);
            w.AddDocument(d);
        }

        w.ForceMerge(1);
        w.Commit();
        w.Dispose();
        ReadBytesDirectoryWrapper readBytesWrapperDir = new ReadBytesDirectoryWrapper(dir);
        IndexReader reader = DirectoryReader.Open(readBytesWrapperDir);
        LeafReader leafReader = GetOnlyLeafReader(reader);
        leafReader.CheckIntegrity();
        IDictionary<string, FixedBitSet> readBytesMap = readBytesWrapperDir.GetReadBytes();
        HashSet<string> unreadFiles = new HashSet<string>(dir.GetFiles());
        JavaSystem.Out.Println(Arrays.ToString(dir.ListAll()));
        unreadFiles.RemoveAll(readBytesMap.KeySet());
        unreadFiles.Remove(IndexWriter.WriteLockName);
        AssertTrue("Some files have not been open: " + JavaText.Format(unreadFiles), unreadFiles.IsEmpty());
        IList<string> messages = new List<string>();
        foreach (KeyValuePair<string, FixedBitSet> entry in readBytesMap.GetEntrySet())
        {
            string name = entry.GetKey();
            FixedBitSet unreadBytes = entry.GetValue().Clone();
            unreadBytes.Flip(0, unreadBytes.Length);
            int unread = unreadBytes.NextSetBit(0);
            if (unread != int.MaxValue)
            {
                messages.Add("Offset " + unread + " of file " + name + " (" + unreadBytes.Length + " bytes) was not read.");
            }
        }

        AssertTrue(String.Join("\n", messages), messages.IsEmpty());
        reader.Dispose();
        dir.Dispose();
    }
}
