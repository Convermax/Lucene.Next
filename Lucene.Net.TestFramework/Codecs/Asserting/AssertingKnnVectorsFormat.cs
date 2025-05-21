using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Tests.Util;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Hnsw;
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

namespace Org.Apache.Lucene.Tests.Codecs.Asserting;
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

        public override void Flush(int maxDoc, Org.Apache.Lucene.Index.Sorter.DocMap sortMap)
        {
            @delegate.Flush(maxDoc, sortMap);
        }

        public override void MergeOneField(FieldInfo fieldInfo, MergeState mergeState)
        {
            if (!(fieldInfo != null))
                Debug.Fail("fieldInfo!=null");
            if (!(mergeState != null))
                Debug.Fail("mergeState!=null");
            @delegate.MergeOneField(fieldInfo, mergeState);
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

    internal class AssertingKnnVectorsReader : KnnVectorsReader, HnswGraphProvider
    {
        internal readonly KnnVectorsReader @delegate;
        internal readonly FieldInfos fis;
        internal AssertingKnnVectorsReader(KnnVectorsReader @delegate, FieldInfos fis)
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

        public override void Search(string field, float[] target, KnnCollector knnCollector, Bits acceptDocs)
        {
            FieldInfo fi = fis.FieldInfo(field);
            if (!(fi != null && fi.GetVectorDimension() > 0 && fi.GetVectorEncoding() == VectorEncoding.FLOAT32))
                Debug.Fail("fi!=null&&fi.GetVectorDimension()>0&&fi.GetVectorEncoding()==VectorEncoding.FLOAT32");
            @delegate.Search(field, target, knnCollector, acceptDocs);
        }

        public override void Search(string field, byte[] target, KnnCollector knnCollector, Bits acceptDocs)
        {
            FieldInfo fi = fis.FieldInfo(field);
            if (!(fi != null && fi.GetVectorDimension() > 0 && fi.GetVectorEncoding() == VectorEncoding.BYTE))
                Debug.Fail("fi!=null&&fi.GetVectorDimension()>0&&fi.GetVectorEncoding()==VectorEncoding.BYTE");
            @delegate.Search(field, target, knnCollector, acceptDocs);
        }

        public override void Dispose()
        {
            @delegate.Dispose();
            @delegate.Dispose();
        }

        public virtual HnswGraph GetGraph(string field)
        {
            return ((HnswGraphProvider)(@delegate)).GetGraph(field);
        }
    }
}
