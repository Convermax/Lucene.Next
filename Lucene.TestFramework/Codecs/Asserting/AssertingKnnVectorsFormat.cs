using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Hnsw;
using Lucene.Store;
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

namespace Lucene.Tests.Codecs.Asserting;
public class AssertingKnnVectorsFormat : KnnVectorsFormat
{
    private readonly KnnVectorsFormat @delegate;
    public AssertingKnnVectorsFormat() : this(TestUtil.GetDefaultKnnVectorsFormat())
    {
    }

    public AssertingKnnVectorsFormat(KnnVectorsFormat @delegate) : base("Asserting")
    {
        this.@delegate = @delegate;
    }

    public override KnnVectorsWriter FieldsWriter(SegmentWriteState state)
    {
        return new AssertingKnnVectorsWriter(@delegate.FieldsWriter(state));
    }

    public override KnnVectorsReader FieldsReader(SegmentReadState state)
    {
        return new AssertingKnnVectorsReader(@delegate.FieldsReader(state), state.fieldInfos);
    }

    public override int GetMaxDimensions(string fieldName)
    {
        return @delegate.GetMaxDimensions(fieldName);
    }

    public override string ToString()
    {
        return "AssertingKnnVectorsFormat{" + "delegate=" + @delegate + "}";
    }

    internal class AssertingKnnVectorsWriter : KnnVectorsWriter
    {
        internal readonly KnnVectorsWriter @delegate;
        internal AssertingKnnVectorsWriter(KnnVectorsWriter @delegate)
        {
            if (Asserts.Enabled && !(@delegate != null))
                throw new InvalidOperationException("@delegate!=null");
            this.@delegate = @delegate;
        }

        public override KnnFieldVectorsWriter AddField(FieldInfo fieldInfo)
        {
            return @delegate.AddField(fieldInfo);
        }

        public override void Flush(int maxDoc, Lucene.Index.Sorter.DocMap sortMap)
        {
            @delegate.Flush(maxDoc, sortMap);
        }

        public override IORunnable MergeOneField(FieldInfo fieldInfo, MergeState mergeState)
        {
            if (Asserts.Enabled && !(fieldInfo != null))
                throw new InvalidOperationException("fieldInfo!=null");
            if (Asserts.Enabled && !(mergeState != null))
                throw new InvalidOperationException("mergeState!=null");
            return @delegate.MergeOneField(fieldInfo, mergeState);
        }

        public override void Finish()
        {
            @delegate.Finish();
        }

        public override void Dispose()
        {
            @delegate.Dispose();
        }

        public override long RamBytesUsed()
        {
            return @delegate.RamBytesUsed();
        }
    }

    /// <summary>
    /// Wraps a AssertingKnnVectorsReader providing additional assertions.
    /// </summary>
    public class AssertingKnnVectorsReader : KnnVectorsReader, HnswGraphProvider
    {
        public readonly KnnVectorsReader @delegate;
        private readonly FieldInfos fis;
        private readonly AtomicInt32 mergeInstanceCount = new AtomicInt32();
        private readonly AtomicInt32 finishMergeCount = new AtomicInt32();
        internal AssertingKnnVectorsReader(KnnVectorsReader @delegate, FieldInfos fis)
        {
            if (Asserts.Enabled && !(@delegate != null))
                throw new InvalidOperationException("@delegate!=null");
            this.@delegate = @delegate;
            this.fis = fis;
        }

        public override void CheckIntegrity(MergePolicy.OneMerge merge)
        {
            @delegate.CheckIntegrity(merge);
        }

        public override FloatVectorValues GetFloatVectorValues(string field)
        {
            return CheckFloatVectorValues(field, () => @delegate.GetFloatVectorValues(field));
        }

        public override FloatVectorValues GetFloatVectorValues(string field, DataAccessHint access)
        {
            return CheckFloatVectorValues(field, () => @delegate.GetFloatVectorValues(field, access));
        }

        private FloatVectorValues CheckFloatVectorValues(string field, IOSupplier<FloatVectorValues> values)
        {
            FieldInfo fi = fis.FieldInfo(field);
            if (Asserts.Enabled && !(fi != null && fi.GetVectorDimension() > 0 && fi.GetVectorEncoding() == VectorEncoding.FLOAT32))
                throw new InvalidOperationException("fi!=null&&fi.GetVectorDimension()>0&&fi.GetVectorEncoding()==VectorEncoding.FLOAT32");
            FloatVectorValues floatValues = values();
            if (Asserts.Enabled && !(floatValues != null))
                throw new InvalidOperationException("floatValues!=null");
            if (Asserts.Enabled && !(floatValues.GetEnumerator().DocID() == -1))
                throw new InvalidOperationException("floatValues.GetEnumerator().DocID()==-1");
            if (Asserts.Enabled && !(floatValues.Size() >= 0))
                throw new InvalidOperationException("floatValues.Count>=0");
            if (Asserts.Enabled && !(floatValues.Dimension() > 0))
                throw new InvalidOperationException("floatValues.Dimension()>0");
            return floatValues;
        }

        public override ByteVectorValues GetByteVectorValues(string field)
        {
            FieldInfo fi = fis.FieldInfo(field);
            if (Asserts.Enabled && !(fi != null && fi.GetVectorDimension() > 0 && fi.GetVectorEncoding() == VectorEncoding.BYTE))
                throw new InvalidOperationException("fi!=null&&fi.GetVectorDimension()>0&&fi.GetVectorEncoding()==VectorEncoding.BYTE");
            ByteVectorValues values = @delegate.GetByteVectorValues(field);
            if (Asserts.Enabled && !(values != null))
                throw new InvalidOperationException("values!=null");
            if (Asserts.Enabled && !(values.GetEnumerator().DocID() == -1))
                throw new InvalidOperationException("values.GetEnumerator().DocID()==-1");
            if (Asserts.Enabled && !(values.Size() >= 0))
                throw new InvalidOperationException("values.Count>=0");
            if (Asserts.Enabled && !(values.Dimension() > 0))
                throw new InvalidOperationException("values.Dimension()>0");
            return values;
        }

        public override Float16VectorValues GetFloat16VectorValues(string field)
        {
            FieldInfo fi = fis.FieldInfo(field);
            if (Asserts.Enabled && !(fi != null && fi.GetVectorDimension() > 0 && fi.GetVectorEncoding() == VectorEncoding.FLOAT16))
                throw new InvalidOperationException("fi!=null&&fi.GetVectorDimension()>0&&fi.GetVectorEncoding()==VectorEncoding.FLOAT16");
            Float16VectorValues values = @delegate.GetFloat16VectorValues(field);
            if (Asserts.Enabled && !(values != null))
                throw new InvalidOperationException("values!=null");
            if (Asserts.Enabled && !(values.GetEnumerator().DocID() == -1))
                throw new InvalidOperationException("values.GetEnumerator().DocID()==-1");
            if (Asserts.Enabled && !(values.Size() >= 0))
                throw new InvalidOperationException("values.Size()>=0");
            if (Asserts.Enabled && !(values.Dimension() > 0))
                throw new InvalidOperationException("values.Dimension()>0");
            return values;
        }

        public override void Search(string field, float[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            FieldInfo fi = fis.FieldInfo(field);
            if (Asserts.Enabled && !(fi != null && fi.GetVectorDimension() > 0 && fi.GetVectorEncoding() == VectorEncoding.FLOAT32))
                throw new InvalidOperationException("fi!=null&&fi.GetVectorDimension()>0&&fi.GetVectorEncoding()==VectorEncoding.FLOAT32");
            acceptDocs = AssertingAcceptDocs.Wrap(acceptDocs);
            @delegate.Search(field, target, knnCollector, acceptDocs);
        }

        public override void Search(string field, byte[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            FieldInfo fi = fis.FieldInfo(field);
            if (Asserts.Enabled && !(fi != null && fi.GetVectorDimension() > 0 && fi.GetVectorEncoding() == VectorEncoding.BYTE))
                throw new InvalidOperationException("fi!=null&&fi.GetVectorDimension()>0&&fi.GetVectorEncoding()==VectorEncoding.BYTE");
            acceptDocs = AssertingAcceptDocs.Wrap(acceptDocs);
            @delegate.Search(field, target, knnCollector, acceptDocs);
        }

        public override void Search(string field, short[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            FieldInfo fi = fis.FieldInfo(field);
            if (Asserts.Enabled && !(fi != null && fi.GetVectorDimension() > 0 && fi.GetVectorEncoding() == VectorEncoding.FLOAT16))
                throw new InvalidOperationException("fi!=null&&fi.GetVectorDimension()>0&&fi.GetVectorEncoding()==VectorEncoding.FLOAT16");
            acceptDocs = AssertingAcceptDocs.Wrap(acceptDocs);
            @delegate.Search(field, target, knnCollector, acceptDocs);
        }

        public override KnnVectorsReader GetMergeInstance()
        {
            var mergeVectorsReader = @delegate.GetMergeInstance();
            if (Asserts.Enabled && !(mergeVectorsReader != null))
                throw new InvalidOperationException("mergeVectorsReader!=null");
            mergeInstanceCount.IncrementAndGet();
            AtomicInt32 parentMergeFinishCount = this.finishMergeCount;
            return new AnonymousAssertingKnnVectorsReader(mergeVectorsReader, this.fis, parentMergeFinishCount);
        }

        private sealed class AnonymousAssertingKnnVectorsReader : AssertingKnnVectorsReader
        {
            private bool finished;
            public override void Search(string field, float[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
            {
                if (Asserts.Enabled && !(false))
                    throw new InvalidOperationException("This instance should only be used for merging");
            }

            public override void Search(string field, byte[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
            {
                if (Asserts.Enabled && !(false))
                    throw new InvalidOperationException("This instance should only be used for merging");
            }

            public override KnnVectorsReader GetMergeInstance()
            {
                // merging from a merge instance it not allowed
                if (Asserts.Enabled && !(false))
                    throw new InvalidOperationException("false");
                return null;
            }

            public override void FinishMerge()
            {
                if (Asserts.Enabled && !(!finished))
                    throw new InvalidOperationException("Merging already finished");
                finished = true;
                @delegate.FinishMerge();
                parentMergeFinishCount.IncrementAndGet();
            }

            public override void Dispose()
            {
                // closing the merge instance it not allowed
                if (Asserts.Enabled && !(false))
                    throw new InvalidOperationException("false");
            }

            private readonly Lucene.Codecs.KnnVectorsReader mergeVectorsReader;
            private readonly Lucene.Index.FieldInfos fis;
            private readonly AtomicInt32 parentMergeFinishCount;
            public AnonymousAssertingKnnVectorsReader(Lucene.Codecs.KnnVectorsReader mergeVectorsReader, Lucene.Index.FieldInfos fis, AtomicInt32 parentMergeFinishCount) : base(mergeVectorsReader, fis)
            {
                this.mergeVectorsReader = mergeVectorsReader;
                this.parentMergeFinishCount = parentMergeFinishCount;
            }
        }

        public override void FinishMerge()
        {
            // can only finish merge on the merge instance
            if (Asserts.Enabled && !(false))
                throw new InvalidOperationException("false");
        }

        public override Dictionary<string, long> GetOffHeapByteSize(FieldInfo fieldInfo)
        {
            return @delegate.GetOffHeapByteSize(fieldInfo);
        }

        public override int GetVectorCount(FieldInfo fieldInfo)
        {
            return @delegate.GetVectorCount(fieldInfo);
        }

        public override void Dispose()
        {
            @delegate.Dispose();
            // impls should be able to handle multiple closes
            @delegate.Dispose();
            if (Asserts.Enabled && !(mergeInstanceCount.Get() == finishMergeCount.Get()))
                throw new InvalidOperationException("mergeInstanceCount.Get()==finishMergeCount.Get()");
        }

        public virtual HnswGraph GetGraph(string field)
        {
            if (@delegate is HnswGraphProvider)
            {
                return ((HnswGraphProvider)(@delegate)).GetGraph(field);
            }
            else
            {
                return null;
            }
        }
    }
}
