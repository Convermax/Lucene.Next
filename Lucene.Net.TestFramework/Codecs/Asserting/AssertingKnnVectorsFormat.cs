using Lucene.Codecs;
using Lucene.Codecs.Hnsw;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Search;
using Lucene.Tests.Util;
using Lucene.Util;
using Lucene.Util.Hnsw;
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
    private readonly KnnVectorsFormat @delegate = TestUtil.GetDefaultKnnVectorsFormat();
    public AssertingKnnVectorsFormat() : base("Asserting")
    {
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
        return KnnVectorsFormat.DEFAULT_MAX_DIMENSIONS;
    }

    public virtual string ToString()
    {
        return "AssertingKnnVectorsFormat{" + "delegate=" + @delegate + '}';
    }

    internal class AssertingKnnVectorsWriter : KnnVectorsWriter
    {
        internal readonly KnnVectorsWriter @delegate;
        internal AssertingKnnVectorsWriter(KnnVectorsWriter @delegate)
        {
            if (!(@delegate != null))
                Debug.Fail("@delegate!=null");
            this.@delegate = @delegate;
        }

        public override KnnFieldVectorsWriter<object> AddField(FieldInfo fieldInfo)
        {
            return @delegate.AddField(fieldInfo);
        }

        public override void Flush(int maxDoc, Lucene.Index.Sorter.DocMap sortMap)
        {
            @delegate.Flush(maxDoc, sortMap);
        }

        public override IORunnable MergeOneField(FieldInfo fieldInfo, MergeState mergeState)
        {
            if (!(fieldInfo != null))
                Debug.Fail("fieldInfo!=null");
            if (!(mergeState != null))
                Debug.Fail("mergeState!=null");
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
        private AssertingKnnVectorsReader(KnnVectorsReader @delegate, FieldInfos fis)
        {
            if (!(@delegate != null))
                Debug.Fail("@delegate!=null");
            this.@delegate = @delegate;
            this.fis = fis;
        }

        public override void CheckIntegrity()
        {
            @delegate.CheckIntegrity();
        }

        public override FloatVectorValues GetFloatVectorValues(string field)
        {
            FieldInfo fi = fis.FieldInfo(field);
            if (!(fi != null && fi.GetVectorDimension() > 0 && fi.GetVectorEncoding() == VectorEncoding.FLOAT32))
                Debug.Fail("fi!=null&&fi.GetVectorDimension()>0&&fi.GetVectorEncoding()==VectorEncoding.FLOAT32");
            FloatVectorValues floatValues = @delegate.GetFloatVectorValues(field);
            if (!(floatValues != null))
                Debug.Fail("floatValues!=null");
            if (!(floatValues.GetEnumerator().DocID() == -1))
                Debug.Fail("floatValues.GetEnumerator().DocID()==-1");
            if (!(floatValues.Count() >= 0))
                Debug.Fail("floatValues.Count>=0");
            if (!(floatValues.Dimension() > 0))
                Debug.Fail("floatValues.Dimension()>0");
            return floatValues;
        }

        public override ByteVectorValues GetByteVectorValues(string field)
        {
            FieldInfo fi = fis.FieldInfo(field);
            if (!(fi != null && fi.GetVectorDimension() > 0 && fi.GetVectorEncoding() == VectorEncoding.BYTE))
                Debug.Fail("fi!=null&&fi.GetVectorDimension()>0&&fi.GetVectorEncoding()==VectorEncoding.BYTE");
            ByteVectorValues values = @delegate.GetByteVectorValues(field);
            if (!(values != null))
                Debug.Fail("values!=null");
            if (!(values.GetEnumerator().DocID() == -1))
                Debug.Fail("values.GetEnumerator().DocID()==-1");
            if (!(values.Count() >= 0))
                Debug.Fail("values.Count>=0");
            if (!(values.Dimension() > 0))
                Debug.Fail("values.Dimension()>0");
            return values;
        }

        public override void Search(string field, float[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            FieldInfo fi = fis.FieldInfo(field);
            if (!(fi != null && fi.GetVectorDimension() > 0 && fi.GetVectorEncoding() == VectorEncoding.FLOAT32))
                Debug.Fail("fi!=null&&fi.GetVectorDimension()>0&&fi.GetVectorEncoding()==VectorEncoding.FLOAT32");
            acceptDocs = AssertingAcceptDocs.Wrap(acceptDocs);
            @delegate.Search(field, target, knnCollector, acceptDocs);
        }

        public override void Search(string field, byte[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
        {
            FieldInfo fi = fis.FieldInfo(field);
            if (!(fi != null && fi.GetVectorDimension() > 0 && fi.GetVectorEncoding() == VectorEncoding.BYTE))
                Debug.Fail("fi!=null&&fi.GetVectorDimension()>0&&fi.GetVectorEncoding()==VectorEncoding.BYTE");
            acceptDocs = AssertingAcceptDocs.Wrap(acceptDocs);
            @delegate.Search(field, target, knnCollector, acceptDocs);
        }

        public override KnnVectorsReader GetMergeInstance()
        {
            var mergeVectorsReader = @delegate.GetMergeInstance();
            if (!(mergeVectorsReader != null))
                Debug.Fail("mergeVectorsReader!=null");
            mergeInstanceCount.IncrementAndGet();
            AtomicInt32 parentMergeFinishCount = this.finishMergeCount;
            return new AnonymousAssertingKnnVectorsReader(mergeVectorsReader, this.fis, parentMergeFinishCount);
        }

        private sealed class AnonymousAssertingKnnVectorsReader : AssertingKnnVectorsReader
        {
            private bool finished;
            public override void Search(string field, float[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
            {
                if (!(false))
                    Debug.Fail("This instance should only be used for merging");
            }

            public override void Search(string field, byte[] target, KnnCollector knnCollector, AcceptDocs acceptDocs)
            {
                if (!(false))
                    Debug.Fail("This instance should only be used for merging");
            }

            public override KnnVectorsReader GetMergeInstance()
            {
                // merging from a merge instance it not allowed
                if (!(false))
                    Debug.Fail("false");
                return null;
            }

            public override void FinishMerge()
            {
                if (!(!finished))
                    Debug.Fail("Merging already finished");
                finished = true;
                @delegate.FinishMerge();
                parentMergeFinishCount.IncrementAndGet();
            }

            public override void Dispose()
            {
                // closing the merge instance it not allowed
                if (!(false))
                    Debug.Fail("false");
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
            if (!(false))
                Debug.Fail("false");
        }

        public override Dictionary<string, long> GetOffHeapByteSize(FieldInfo fieldInfo)
        {
            return @delegate.GetOffHeapByteSize(fieldInfo);
        }

        public override void Dispose()
        {
            @delegate.Dispose();
            // impls should be able to handle multiple closes
            @delegate.Dispose();
            if (!(mergeInstanceCount.Get() == finishMergeCount.Get()))
                Debug.Fail("mergeInstanceCount.Get()==finishMergeCount.Get()");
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
