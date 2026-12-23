using Lucene.Analysis;
using Lucene.Codecs;
using Lucene.Codecs.Simpletext;
using Lucene.Document;
using Lucene.Index;
using Lucene.Internal.Tests;
using Lucene.Store;
using Lucene.Tests.Analysis;
using Lucene.Tests.Store;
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
using ConcurrentCollections;

namespace Lucene.Tests.Index;
public abstract class BaseIndexFileFormatTestCase : LuceneTestCase
{
    private static readonly IndexWriterAccess INDEX_WRITER_ACCESS = TestSecrets.GetIndexWriterAccess();
    // metadata or Directory-level objects
    private static readonly HashSet<Type> EXCLUDED_CLASSES = Collections.NewSetFromMap(new IdentityHashMap<Type, Type>());
    static BaseIndexFileFormatTestCase()
    {
        // Directory objects, don't take into account, e.g. the NIO buffers
        EXCLUDED_CLASSES.Add(typeof(Lucene.Store.Directory));
        EXCLUDED_CLASSES.Add(typeof(IndexInput));
        // used for thread management, not by the index
        EXCLUDED_CLASSES.Add(typeof(CloseableThreadLocal<>));
        EXCLUDED_CLASSES.Add(typeof(ThreadLocal<>));
        // don't follow references to the top-level reader
        EXCLUDED_CLASSES.Add(typeof(IndexReader));
        EXCLUDED_CLASSES.Add(typeof(IndexReaderContext));
        // usually small but can bump memory usage for
        // memory-efficient things like stored fields
        EXCLUDED_CLASSES.Add(typeof(FieldInfos));
        EXCLUDED_CLASSES.Add(typeof(Lucene.Index.SegmentInfo));
        EXCLUDED_CLASSES.Add(typeof(SegmentCommitInfo));
        EXCLUDED_CLASSES.Add(typeof(FieldInfo));
        // constant overhead is typically due to strings
        // TODO: can we remove this and still pass the test consistently
        EXCLUDED_CLASSES.Add(typeof(string));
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
                if (EXCLUDED_CLASSES.Contains(clazz) && o != root)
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
                ICollection<object> coll = (ICollection<object>)(o);
                queue.AddAll((ICollection<object>)(o));
                v = (long)(coll.Count) * RamUsageEstimator.NUM_BYTES_OBJECT_REF;
            }
            else if (o is Dictionary<object, object>)
            {
                Dictionary<object, object> map = (Dictionary<object, object>)(o);
                queue.AddAll(map.KeySet());
                queue.AddAll(map.Values());
                v = 2L * map.Count * RamUsageEstimator.NUM_BYTES_OBJECT_REF;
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
        return Lucene.Util.Version.LATEST.major;
    }

    /// <summary>
    /// Set the created version of the given {@link Directory} and return it.
    /// </summary>
    protected D ApplyCreatedVersionMajor<D>(D d)
        where D : Lucene.Store.Directory
    {
        if (SegmentInfos.GetLastCommitGeneration(d) != -1)
        {
            throw new ArgumentException("Cannot set the created version on a Directory that already has segments");
        }

        if (GetCreatedVersionMajor() != Lucene.Util.Version.LATEST.major || Random().NextBoolean())
        {
            new SegmentInfos(GetCreatedVersionMajor()).Commit(d);
        }

        return d;
    }

    private Codec savedCodec;
    public BaseIndexFileFormatTestCase(ITestOutputHelper? helper = default): base(helper)
    {
        // set the default codec, so adding test cases to this isn't fragile
        savedCodec = Codec.GetDefault();
        Codec.SetDefault(GetCodec());
    }

    public override void Dispose()
    {
        // restore
        Codec.SetDefault(savedCodec);
        base.Dispose();
    }

    /// <summary>
    /// Add random fields to the provided document.
    /// </summary>
    protected abstract void AddRandomFields(Lucene.Document.Document doc);
    private Dictionary<string, long> BytesUsedByExtension(Lucene.Store.Directory d)
    {
        Dictionary<string, long> bytesUsedByExtension = new Dictionary<string, long>();
        foreach (string file in d.ListAll())
        {
            if (IndexFileNames.CODEC_FILE_PATTERN.Matcher(file).Matches())
            {
                string ext = IndexFileNames.GetExtension(file);
                long previousLength = bytesUsedByExtension.ContainsKey(ext) ? bytesUsedByExtension[ext] : 0;
                bytesUsedByExtension.Put(ext, previousLength + d.FileLength(file));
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
        return new HashSet<string>(DummyArrays.AsList("si", "lock"));
    }

    /// <summary>
    /// The purpose of this test is to make sure that bulk merge doesn't accumulate useless data over
    /// runs.
    /// </summary>
    public virtual void TestMergeStability()
    {
        AssumeTrue("merge is not stable", MergeIsStable());
        Lucene.Store.Directory dir = ApplyCreatedVersionMajor(NewDirectory());
        // do not use newMergePolicy that might return a MockMergePolicy that ignores the no-CFS ratio
        // do not use RIW which will change things up!
        MergePolicy mp = NewTieredMergePolicy();
        Lucene.Index.IndexWriterConfig cfg = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetUseCompoundFile(false).SetMergePolicy(mp);
        cfg.GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
        if (VERBOSE)
        {
            cfg.SetInfoStream(DummySystem.@out);
        }

        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, cfg);
        int numDocs = AtLeast(500);
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document d = new Lucene.Document.Document();
            AddRandomFields(d);
            w.AddDocument(d);
        }

        w.ForceMerge(1);
        w.Commit();
        w.Dispose();
        Lucene.Index.DirectoryReader reader = DirectoryReader.Open(dir);
        Lucene.Store.Directory dir2 = ApplyCreatedVersionMajor(NewDirectory());
        mp = NewTieredMergePolicy();
        cfg = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())).SetUseCompoundFile(false).SetMergePolicy(mp);
        cfg.GetCodec().CompoundFormat().SetShouldUseCompoundFile(false);
        w = new Lucene.Index.IndexWriter(dir2, cfg);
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
        Lucene.Store.Directory oneDocIndex = ApplyCreatedVersionMajor(NewDirectory());
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(oneDocIndex, new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random())));
        Lucene.Document.Document oneDoc = new Lucene.Document.Document();
        FieldType customType = new FieldType(TextField.TYPE_STORED);
        customType.SetStoreTermVectors(true);
        Lucene.Document.Field customField = new Lucene.Document.Field("field", "contents", customType);
        oneDoc.Add(customField);
        oneDoc.Add(new NumericDocValuesField("field", 5));
        iw.AddDocument(oneDoc);
        LeafReader oneDocReader = GetOnlyLeafReader(DirectoryReader.Open(iw));
        iw.Dispose();
        // now feed to codec apis manually
        // we use FSDir, things like ramdir are not guaranteed to cause fails if you write to them after
        // close(), etc
        Lucene.Store.Directory dir = NewFSDirectory(CreateTempDir("justSoYouGetSomeChannelErrors"));
        Codec codec = GetCodec();
        Lucene.Index.SegmentInfo segmentInfo = new Lucene.Index.SegmentInfo(dir, Lucene.Util.Version.LATEST, Lucene.Util.Version.LATEST, "_0", 1, false, false, codec, Collections.EmptyMap<string, string>(), StringHelper.RandomId(), Collections.EmptyMap<string, string>(), null);
        FieldInfo proto = oneDocReader.GetFieldInfos().FieldInfo("field");
        FieldInfo field = new FieldInfo(proto.name, proto.number, proto.HasTermVectors(), proto.OmitsNorms(), proto.HasPayloads(), proto.GetIndexOptions(), proto.GetDocValuesType(), proto.DocValuesSkipIndexType(), proto.GetDocValuesGen(), new Dictionary<string, string>(), proto.GetPointDimensionCount(), proto.GetPointIndexDimensionCount(), proto.GetPointNumBytes(), proto.GetVectorDimension(), proto.GetVectorEncoding(), proto.GetVectorSimilarityFunction(), proto.IsSoftDeletesField(), proto.IsParentField());
        FieldInfos fieldInfos = new FieldInfos(new FieldInfo[] { field });
        SegmentWriteState writeState = new SegmentWriteState(null, dir, segmentInfo, fieldInfos, null, IOContext.Flush(new FlushInfo(1, 20)));
        SegmentReadState readState = new SegmentReadState(dir, segmentInfo, fieldInfos, IOContext.DEFAULT);
        // PostingsFormat
        NormsProducer fakeNorms = new AnonymousNormsProducer(oneDocReader);
        using (FieldsConsumer consumer = codec.PostingsFormat().FieldsConsumer(writeState))
        {
            Fields fields = new AnonymousFields(oneDocReader);
            consumer.Write(fields, fakeNorms);
            IOUtils.Dispose(consumer);
            IOUtils.Dispose(consumer);
        }

        using (FieldsProducer producer = codec.PostingsFormat().FieldsProducer(readState))
        {
            IOUtils.Dispose(producer);
            IOUtils.Dispose(producer);
        }

        // DocValuesFormat
        using (DocValuesConsumer consumer = codec.DocValuesFormat().FieldsConsumer(writeState))
        {
            consumer.AddNumericField(field, new AnonymousEmptyDocValuesProducer());
            IOUtils.Dispose(consumer);
            IOUtils.Dispose(consumer);
        }

        using (DocValuesProducer producer = codec.DocValuesFormat().FieldsProducer(readState))
        {
            IOUtils.Dispose(producer);
            IOUtils.Dispose(producer);
        }

        // NormsFormat
        using (NormsConsumer consumer = codec.NormsFormat().NormsConsumer(writeState))
        {
            consumer.AddNormsField(field, new AnonymousNormsProducer1());
            IOUtils.Dispose(consumer);
            IOUtils.Dispose(consumer);
        }

        using (NormsProducer producer = codec.NormsFormat().NormsProducer(readState))
        {
            IOUtils.Dispose(producer);
            IOUtils.Dispose(producer);
        }

        // TermVectorsFormat
        using (TermVectorsWriter consumer = codec.TermVectorsFormat().VectorsWriter(dir, segmentInfo, writeState.context))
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

        using (TermVectorsReader producer = codec.TermVectorsFormat().VectorsReader(dir, segmentInfo, fieldInfos, readState.context))
        {
            IOUtils.Dispose(producer);
            IOUtils.Dispose(producer);
        }

        // StoredFieldsFormat
        using (StoredFieldsWriter consumer = codec.StoredFieldsFormat().FieldsWriter(dir, segmentInfo, writeState.context))
        {
            consumer.StartDocument();
            StoredValue value = customField.StoredValue();
            switch (value.GetType())
            {
                case StoredValue.Type.INTEGER:
                    consumer.WriteField(field, value.GetIntValue());
                    break;
                case StoredValue.Type.LONG:
                    consumer.WriteField(field, value.GetLongValue());
                    break;
                case StoredValue.Type.FLOAT:
                    consumer.WriteField(field, value.GetFloatValue());
                    break;
                case StoredValue.Type.DOUBLE:
                    consumer.WriteField(field, value.GetDoubleValue());
                    break;
                case StoredValue.Type.BINARY:
                    consumer.WriteField(field, value.GetBinaryValue());
                    break;
                case StoredValue.Type.DATA_INPUT:
                    consumer.WriteField(field, value.GetDataInputValue());
                    break;
                case StoredValue.Type.STRING:
                    consumer.WriteField(field, value.GetStringValue());
                    break;
                default:
                    throw new InvalidOperationException();
                    break;
            }

            consumer.FinishDocument();
            consumer.Finish(1);
            IOUtils.Dispose(consumer);
            IOUtils.Dispose(consumer);
        }

        using (StoredFieldsReader producer = codec.StoredFieldsFormat().FieldsReader(dir, segmentInfo, fieldInfos, readState.context))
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
            if (field.HasNorms() == false)
            {
                return null;
            }

            return oneDocReader.GetNormValues(field.name);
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

        public override Terms Terms(string field)
        {
            return oneDocReader.Terms(field);
        }

        public override int Size()
        {
            return indexedFields.Count();
        }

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
        public override int DocID()
        {
            return docID;
        }

        public override int NextDoc()
        {
            docID++;
            if (docID == 1)
            {
                docID = NO_MORE_DOCS;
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
                docID = NO_MORE_DOCS;
            }

            return docID;
        }

        public override bool AdvanceExact(int target)
        {
            docID = target;
            return target == 0;
        }

        public override long Cost()
        {
            return 1;
        }

        public override long LongValue()
        {
            return 5;
        }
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
        public override int DocID()
        {
            return docID;
        }

        public override int NextDoc()
        {
            docID++;
            if (docID == 1)
            {
                docID = NO_MORE_DOCS;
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
                docID = NO_MORE_DOCS;
            }

            return docID;
        }

        public override bool AdvanceExact(int target)
        {
            docID = target;
            return target == 0;
        }

        public override long Cost()
        {
            return 1;
        }

        public override long LongValue()
        {
            return 5;
        }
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
        dir.SetThrottling(MockDirectoryWrapper.Throttling.NEVER);
        dir.SetUseSlowOpenClosers(false);
        // more rare
        dir.SetRandomIOExceptionRate(0.001);
        // log all exceptions we hit, in case we fail (for debugging)
        System.IO.MemoryStream exceptionLog = new System.IO.MemoryStream();
        System.IO.StreamWriter exceptionStream = new System.IO.StreamWriter(exceptionLog, Encoding.UTF8);
        exceptionStream.AutoFlush = true;
        Analyzer analyzer = new MockAnalyzer(Random());
        Lucene.Index.IndexWriterConfig conf = NewIndexWriterConfig(analyzer);
        // just for now, try to keep this test reproducible
        conf.SetMergeScheduler(new SerialMergeScheduler());
        conf.SetCodec(GetCodec());
        int numDocs = AtLeast(100);
        Lucene.Index.IndexWriter iw = new Lucene.Index.IndexWriter(dir, conf);
        try
        {
            bool allowAlreadyClosed = false;
            for (int i = 0; i < numDocs; i++)
            {
                // turn on exceptions for openInput/createOutput
                dir.SetRandomIOExceptionRateOnOpen(0.02);
                Lucene.Document.Document doc = new Lucene.Document.Document();
                doc.Add(NewStringField("id", Convert.ToString(i), Field.Store.NO));
                AddRandomFields(doc);
                // single doc
                try
                {
                    iw.AddDocument(doc);
                    // we made it, sometimes delete our doc
                    iw.DeleteDocuments(new Term("id", Convert.ToString(i)));
                }
                catch (ObjectDisposedException _)
                {
                    // OK: writer was closed by abort; we just reopen now:
                    dir.SetRandomIOExceptionRateOnOpen(0.0); // disable exceptions on openInput until next iteration
                    AssertTrue(INDEX_WRITER_ACCESS.IsDeleterClosed(iw));
                    AssertTrue(allowAlreadyClosed);
                    allowAlreadyClosed = false;
                    conf = NewIndexWriterConfig(analyzer);
                    // just for now, try to keep this test reproducible
                    conf.SetMergeScheduler(new SerialMergeScheduler());
                    conf.SetCodec(GetCodec());
                    iw = new Lucene.Index.IndexWriter(dir, conf);
                }
                catch (System.IO.IOException e)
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
                            Lucene.Index.DirectoryReader ir = null;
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
                    catch (ObjectDisposedException _)
                    {
                        // OK: writer was closed by abort; we just reopen now:
                        dir.SetRandomIOExceptionRateOnOpen(0.0); // disable exceptions on openInput until next iteration
                        AssertTrue(INDEX_WRITER_ACCESS.IsDeleterClosed(iw));
                        AssertTrue(allowAlreadyClosed);
                        allowAlreadyClosed = false;
                        conf = NewIndexWriterConfig(analyzer);
                        // just for now, try to keep this test reproducible
                        conf.SetMergeScheduler(new SerialMergeScheduler());
                        conf.SetCodec(GetCodec());
                        iw = new Lucene.Index.IndexWriter(dir, conf);
                    }
                    catch (System.IO.IOException e)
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
            catch (System.IO.IOException e)
            {
                HandleFakeIOException(e, exceptionStream);
                try
                {
                    iw.Rollback();
                }
                catch (Exception _)
                {
                }
            }

            dir.Dispose();
        }
        catch (Exception t)
        {
            DummySystem.@out.Println("Unexpected exception: dumping fake-exception-log:...");
            exceptionStream.Flush();
            DummySystem.@out.Println(exceptionLog.ToString(Encoding.UTF8));
            DummySystem.@out.Flush();
            Rethrow.DoRethrow(t);
        }

        if (VERBOSE)
        {
            DummySystem.@out.Println("TEST PASSED: dumping fake-exception-log:...");
            DummySystem.@out.Println(exceptionLog.ToString(Encoding.UTF8));
        }
    }

    private void HandleFakeIOException(System.IO.IOException e, System.IO.StreamWriter exceptionStream)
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

    protected Lucene.Index.DirectoryReader MaybeWrapWithMergingReader(Lucene.Index.DirectoryReader r)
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
        internal FileTrackingDirectoryWrapper(Lucene.Store.Directory @in) : base(@in)
        {
        }

        /// <summary>
        /// Get the set of created files.
        /// </summary>
        public virtual ISet<string> GetFiles()
        {
            return Set.CopyOf(files);
        }

        public override Lucene.Store.IndexOutput CreateOutput(string name, Lucene.Store.IOContext context)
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
            return new ReadBytesIndexInputWrapper(slice, ((o) => readByte.Accept(checked((int)(offset + o)))));
        }

        public override byte ReadByte()
        {
            readByte.Accept(checked((int)GetFilePointer()));
            return @in.ReadByte();
        }

        public override void ReadBytes(byte[] b, int offset, int len)
        {
            int fp = checked((int)GetFilePointer());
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
        public ReadBytesDirectoryWrapper(Lucene.Store.Directory @in) : base(@in)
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

        public override IndexInput OpenInput(string name, Lucene.Store.IOContext context)
        {
            IndexInput @in = base.OpenInput(name, context);
            FixedBitSet set = readBytes.ComputeIfAbsent(name, ((_) => new FixedBitSet(MathUtils.ToIntExact(@in.Length()))));
            if (set.Length() != @in.Length())
            {
                throw new InvalidOperationException();
            }

            return new ReadBytesIndexInputWrapper(@in, set.Set);
        }

        public override Lucene.Store.ChecksumIndexInput OpenChecksumInput(string name)
        {
            Lucene.Store.ChecksumIndexInput @in = base.OpenChecksumInput(name);
            FixedBitSet set = readBytes.ComputeIfAbsent(name, ((_) => new FixedBitSet(MathUtils.ToIntExact(@in.Length()))));
            if (set.Length() != @in.Length())
            {
                throw new InvalidOperationException();
            }

            return new AnonymousLuceneStoreChecksumIndexInput(@in.ToString(), this, set, @in);
        }

        private sealed class AnonymousLuceneStoreChecksumIndexInput : Lucene.Store.ChecksumIndexInput
        {
            public override void ReadBytes(byte[] b, int offset, int len)
            {
                int fp = checked((int)GetFilePointer());
                set.Set(fp, checked(fp + len));
                @in.ReadBytes(b, offset, len);
            }

            public override byte ReadByte()
            {
                set.Set(checked((int)GetFilePointer()));
                return @in.ReadByte();
            }

            public override IndexInput Slice(string sliceDescription, long offset, long length)
            {
                throw new NotSupportedException();
            }

            public override long Length()
            {
                return @in.Length();
            }

            public override long GetFilePointer()
            {
                return @in.GetFilePointer();
            }

            public override void Dispose()
            {
                @in.Dispose();
            }

            public override long GetChecksum()
            {
                return @in.GetChecksum();
            }

            private readonly string resourceDescription;
            private readonly ReadBytesDirectoryWrapper pclass;
            private readonly FixedBitSet set;
            private readonly ChecksumIndexInput @in;

            public AnonymousLuceneStoreChecksumIndexInput(string resourceDescription, ReadBytesDirectoryWrapper pclass, FixedBitSet set, ChecksumIndexInput @in) : base(resourceDescription)
            {
                this.pclass = pclass;
                this.set = set;
                this.@in = @in;
            }
        }

        public override Lucene.Store.IndexOutput CreateOutput(string name, Lucene.Store.IOContext context)
        {
            throw new NotSupportedException();
        }

        public override Lucene.Store.IndexOutput CreateTempOutput(string prefix, string suffix, Lucene.Store.IOContext context)
        {
            throw new NotSupportedException();
        }

        private readonly BaseIndexFileFormatTestCase pclass;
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
        Lucene.Index.IndexWriterConfig cfg = new Lucene.Index.IndexWriterConfig(new MockAnalyzer(Random()));
        Lucene.Index.IndexWriter w = new Lucene.Index.IndexWriter(dir, cfg);
        int numDocs = AtLeast(100);
        for (int i = 0; i < numDocs; ++i)
        {
            Lucene.Document.Document d = new Lucene.Document.Document();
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
        DummySystem.@out.Println(DummyArrays.ToString(dir.ListAll()));
        unreadFiles.RemoveAll(readBytesMap.KeySet());
        unreadFiles.Remove(IndexWriter.WRITE_LOCK_NAME);
        AssertTrue("Some files have not been open: " + unreadFiles, unreadFiles.IsEmpty());
        IList<string> messages = new List<string>();
        foreach (KeyValuePair<string, FixedBitSet> entry in readBytesMap.EntrySet())
        {
            string name = entry.GetKey();
            FixedBitSet unreadBytes = entry.GetValue().Clone();
            unreadBytes.Flip(0, unreadBytes.Length());
            int unread = unreadBytes.NextSetBit(0);
            if (unread != int.MaxValue)
            {
                messages.Add("Offset " + unread + " of file " + name + " (" + unreadBytes.Length() + " bytes) was not read.");
            }
        }

        AssertTrue(String.Join("\n", messages), messages.IsEmpty());
        reader.Dispose();
        dir.Dispose();
    }
}
