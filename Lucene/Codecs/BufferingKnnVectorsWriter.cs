using Lucene.Index;
using static Lucene.Index.SortingCodecReader;
using Lucene.Search;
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

namespace Lucene.Codecs;
public abstract class BufferingKnnVectorsWriter : KnnVectorsWriter
{
    private readonly IList<FieldWriter> fields = new List<FieldWriter>();
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected BufferingKnnVectorsWriter()
    {
    }

    public override KnnFieldVectorsWriter AddField(FieldInfo fieldInfo)
    {
        FieldWriter newField;
        switch (fieldInfo.GetVectorEncoding())
        {
            case VectorEncoding.FLOAT32:
                newField = new AnonymousFieldWriter(fieldInfo);
                break;
            case VectorEncoding.BYTE:
                newField = new AnonymousFieldWriter1(fieldInfo);
                break;
            case VectorEncoding.FLOAT16:
                newField = new AnonymousFieldWriter2(fieldInfo);
                break;
            default:
                throw new NotSupportedException();
                break;
        }

        fields.Add(newField);
        return newField;
    }

    private sealed class AnonymousFieldWriter : FieldWriter<float[]>
    {
        public AnonymousFieldWriter(FieldInfo fieldInfo) : base(fieldInfo)
        {
        }

        public override float[] CopyValue(float[] vectorValue)
        {
            return ArrayUtil.CopyOfSubArray(vectorValue, 0, fieldInfo.GetVectorDimension());
        }
    }

    private sealed class AnonymousFieldWriter1 : FieldWriter<byte[]>
    {
        public AnonymousFieldWriter1(FieldInfo fieldInfo) : base(fieldInfo)
        {
        }

        public override byte[] CopyValue(byte[] vectorValue)
        {
            return ArrayUtil.CopyOfSubArray(vectorValue, 0, fieldInfo.GetVectorDimension());
        }
    }

    private sealed class AnonymousFieldWriter2(FieldInfo fieldInfo) : FieldWriter<short[]>(fieldInfo)
    {
        public override short[] CopyValue(short[] vectorValue)
        {
            return ArrayUtil.CopyOfSubArray(vectorValue, 0, fieldInfo.GetVectorDimension());
        }
    }

    public override void Flush(int maxDoc, Lucene.Index.Sorter.DocMap sortMap)
    {
        foreach (FieldWriter fieldData in fields)
        {
            switch (fieldData.fieldInfo.GetVectorEncoding())
            {
                case VectorEncoding.FLOAT32:
                    BufferedFloatVectorValues bufferedFloatVectorValues = new BufferedFloatVectorValues((((FieldWriter<float[]>)fieldData).vectors), fieldData.fieldInfo.GetVectorDimension(), fieldData.docsWithField);
                    FloatVectorValues floatVectorValues = sortMap != null ? new SortingFloatVectorValues(bufferedFloatVectorValues, fieldData.docsWithField, sortMap) : bufferedFloatVectorValues;
                    WriteField(fieldData.fieldInfo, floatVectorValues, maxDoc);
                    break;
                case VectorEncoding.BYTE:
                    BufferedByteVectorValues bufferedByteVectorValues = new BufferedByteVectorValues((((FieldWriter<byte[]>)fieldData).vectors), fieldData.fieldInfo.GetVectorDimension(), fieldData.docsWithField);
                    ByteVectorValues byteVectorValues = sortMap != null ? new SortingByteVectorValues(bufferedByteVectorValues, fieldData.docsWithField, sortMap) : bufferedByteVectorValues;
                    WriteField(fieldData.fieldInfo, byteVectorValues, maxDoc);
                    break;
                case VectorEncoding.FLOAT16:
                    BufferedFloat16VectorValues bufferedFloat16VectorValues = new BufferedFloat16VectorValues((((FieldWriter<short[]>)fieldData).vectors), fieldData.fieldInfo.GetVectorDimension(), fieldData.docsWithField);
                    Float16VectorValues float16VectorValues = sortMap != null ? new SortingFloat16VectorValues(bufferedFloat16VectorValues, fieldData.docsWithField, sortMap) : bufferedFloat16VectorValues;
                    WriteField(fieldData.fieldInfo, float16VectorValues, maxDoc);
                    break;
            }
        }
    }

    /// <summary>
    /// Sorting FloatVectorValues that iterate over documents in the order of the provided sortMap
    /// </summary>
    private class SortingFloatVectorValues : FloatVectorValues
    {
        private readonly BufferedFloatVectorValues @delegate;
        private readonly Func<SortingValuesIterator> iteratorSupplier;
        internal SortingFloatVectorValues(BufferedFloatVectorValues @delegate, DocsWithFieldSet docsWithField, Lucene.Index.Sorter.DocMap sortMap)
        {
            this.@delegate = @delegate.Copy();
            iteratorSupplier = SortingCodecReader.IteratorSupplier(@delegate, sortMap).Get;
        }

        public override float[] VectorValue(int ord)
        {
            return @delegate.VectorValue(ord);
        }

        public override int Dimension()
        {
            return @delegate.Dimension();
        }

        public override int Size()
        {
            return @delegate.Size();
        }

        public override SortingFloatVectorValues Copy()
        {
            throw new NotSupportedException();
        }

        public override DocIndexIterator GetEnumerator()
        {
            return iteratorSupplier();
        }
    }

    /// <summary>
    /// Sorting Float16VectorValues that iterate over documents in the order of the provided sortMap
    /// </summary>
    private class SortingFloat16VectorValues : Float16VectorValues
    {
        private readonly BufferedFloat16VectorValues @delegate;
        private readonly Func<SortingValuesIterator> iteratorSupplier;

        internal SortingFloat16VectorValues(BufferedFloat16VectorValues @delegate, DocsWithFieldSet docsWithField, Lucene.Index.Sorter.DocMap sortMap)
        {
            this.@delegate = @delegate.Copy();
            iteratorSupplier = SortingCodecReader.IteratorSupplier(@delegate, sortMap).Get;
        }

        public override short[] VectorValue(int ord)
        {
            return @delegate.VectorValue(ord);
        }

        public override int Dimension()
        {
            return @delegate.Dimension();
        }

        public override int Size()
        {
            return @delegate.Size();
        }

        public override SortingFloat16VectorValues Copy()
        {
            throw new NotSupportedException();
        }

        public override DocIndexIterator GetEnumerator()
        {
            return iteratorSupplier.Get();
        }
    }

    /// <summary>
    /// Sorting ByteVectorValues that iterate over documents in the order of the provided sortMap
    /// </summary>
    private class SortingByteVectorValues : ByteVectorValues
    {
        private readonly BufferedByteVectorValues @delegate;
        private readonly Func<SortingValuesIterator> iteratorSupplier;
        internal SortingByteVectorValues(BufferedByteVectorValues @delegate, DocsWithFieldSet docsWithField, Lucene.Index.Sorter.DocMap sortMap)
        {
            this.@delegate = @delegate;
            iteratorSupplier = SortingCodecReader.IteratorSupplier(@delegate, sortMap).Get;
        }

        public override byte[] VectorValue(int ord)
        {
            return @delegate.VectorValue(ord);
        }

        public override int Dimension()
        {
            return @delegate.Dimension();
        }

        public override int Size()
        {
            return @delegate.Size();
        }

        public override SortingByteVectorValues Copy()
        {
            throw new NotSupportedException();
        }

        public override DocIndexIterator GetEnumerator()
        {
            return iteratorSupplier.Get();
        }
    }

    public override long RamBytesUsed()
    {
        long total = 0;
        foreach (FieldWriter field in fields)
        {
            total += field.RamBytesUsed();
        }

        return total;
    }

    public override IORunnable MergeOneField(FieldInfo fieldInfo, MergeState mergeState)
    {
        switch (fieldInfo.GetVectorEncoding())
        {
            case VectorEncoding.FLOAT32:
                FloatVectorValues floatVectorValues = MergedVectorValues.MergeFloatVectorValues(fieldInfo, mergeState);
                WriteField(fieldInfo, floatVectorValues, mergeState.segmentInfo.MaxDoc());
                break;
            case VectorEncoding.BYTE:
                ByteVectorValues byteVectorValues = MergedVectorValues.MergeByteVectorValues(fieldInfo, mergeState);
                WriteField(fieldInfo, byteVectorValues, mergeState.segmentInfo.MaxDoc());
                break;
            case VectorEncoding.FLOAT16:
                Float16VectorValues float16VectorValues = MergedVectorValues.MergeFloat16VectorValues(fieldInfo, mergeState);
                WriteField(fieldInfo, float16VectorValues, mergeState.segmentInfo.MaxDoc());
                break;
        }

        return null;
    }

    /// <summary>
    /// Write the provided float vector field
    /// </summary>
    protected abstract void WriteField(FieldInfo fieldInfo, FloatVectorValues floatVectorValues, int maxDoc);

    /// <summary>
    /// Write the provided float16 vector field
    /// </summary>
    protected abstract void WriteField(FieldInfo fieldInfo, Float16VectorValues float16VectorValues, int maxDoc);

    /// <summary>
    /// Write the provided byte vector field
    /// </summary>
    protected abstract void WriteField(FieldInfo fieldInfo, ByteVectorValues byteVectorValues, int maxDoc);
    private abstract class FieldWriter<T> :  KnnFieldVectorsWriter<T>, FieldWriter
    {
        public FieldInfo fieldInfo { get; private set; }
        private readonly int dim;
        public DocsWithFieldSet docsWithField { get; private set; }
        internal readonly IList<T> vectors;
        private int lastDocID = -1;
        internal FieldWriter(FieldInfo fieldInfo)
        {
            this.fieldInfo = fieldInfo;
            this.dim = fieldInfo.GetVectorDimension();
            this.docsWithField = new DocsWithFieldSet();
            vectors = new List<T>();
        }

        public override void AddValue(int docID, T value)
        {
            if (docID == lastDocID)
            {
                throw new ArgumentException("VectorValuesField \"" + fieldInfo.name + "\" appears more than once in this document (only one value is allowed per field)");
            }

            if (Asserts.Enabled && !(docID > lastDocID))
                throw new InvalidOperationException("docID>lastDocID");
            docsWithField.Add(docID);
            vectors.Add(CopyValue(value));
            lastDocID = docID;
        }

        public abstract override T CopyValue(T vectorValue);
        public override long RamBytesUsed()
        {
            if (vectors.IsEmpty())
            {
                return 0;
            }

            return docsWithField.RamBytesUsed() + vectors.Count * (long)((RamUsageEstimator.NUM_BYTES_OBJECT_REF + RamUsageEstimator.NUM_BYTES_ARRAY_HEADER)) + vectors.Count * (long)(dim) * fieldInfo.GetVectorEncoding().ByteSize();
        }
    }

    private interface FieldWriter: KnnFieldVectorsWriter
    {
        FieldInfo fieldInfo { get; }
        DocsWithFieldSet docsWithField { get; }
        long RamBytesUsed();
    }


    private class BufferedFloatVectorValues : FloatVectorValues
    {
        // These are always the vectors of a VectorValuesWriter, which are copied when added to it
        internal readonly IList<float[]> vectors;
        internal readonly int dimension;
        private readonly DocIdSet docsWithField;
        private readonly DocIndexIterator iterator;
        internal BufferedFloatVectorValues(IList<float[]> vectors, int dimension, DocIdSet docsWithField)
        {
            this.vectors = vectors;
            this.dimension = dimension;
            this.docsWithField = docsWithField;
            this.iterator = FromDISI(docsWithField.GetEnumerator());
        }

        public override int Dimension()
        {
            return dimension;
        }

        public override int Size()
        {
            return vectors.Count;
        }

        public override int OrdToDoc(int ord)
        {
            return ord;
        }

        public override float[] VectorValue(int targetOrd)
        {
            return vectors[targetOrd];
        }

        public override DocIndexIterator GetEnumerator()
        {
            return iterator;
        }

        public override BufferedFloatVectorValues Copy()
        {
            return new BufferedFloatVectorValues(vectors, dimension, docsWithField);
        }
    }

    private class BufferedFloat16VectorValues : Float16VectorValues
    {
        // These are always the vectors of a VectorValuesWriter, which are copied when added to it
        internal readonly IList<short[]> vectors;
        internal readonly int dimension;
        private readonly DocIdSet docsWithField;
        private readonly DocIndexIterator iterator;

        internal BufferedFloat16VectorValues(IList<short[]> vectors, int dimension, DocIdSet docsWithField)
        {
            this.vectors = vectors;
            this.dimension = dimension;
            this.docsWithField = docsWithField;
            this.iterator = FromDISI(docsWithField.GetEnumerator());
        }

        public override int Dimension()
        {
            return dimension;
        }

        public override int Size()
        {
            return vectors.Count;
        }

        public override int OrdToDoc(int ord)
        {
            return ord;
        }

        public override short[] VectorValue(int targetOrd)
        {
            return vectors[targetOrd];
        }

        public override DocIndexIterator GetEnumerator()
        {
            return iterator;
        }

        public override BufferedFloat16VectorValues Copy()
        {
            return new BufferedFloat16VectorValues(vectors, dimension, docsWithField);
        }
    }

    private class BufferedByteVectorValues : ByteVectorValues
    {
        // These are always the vectors of a VectorValuesWriter, which are copied when added to it
        internal readonly IList<byte[]> vectors;
        internal readonly int dimension;
        private readonly DocIdSet docsWithField;
        private readonly DocIndexIterator iterator;
        internal BufferedByteVectorValues(IList<byte[]> vectors, int dimension, DocIdSet docsWithField)
        {
            this.vectors = vectors;
            this.dimension = dimension;
            this.docsWithField = docsWithField;
            iterator = FromDISI(docsWithField.GetEnumerator());
        }

        public override int Dimension()
        {
            return dimension;
        }

        public override int Size()
        {
            return vectors.Count;
        }

        public override byte[] VectorValue(int targetOrd)
        {
            return vectors[targetOrd];
        }

        public override DocIndexIterator GetEnumerator()
        {
            return iterator;
        }

        public override BufferedByteVectorValues Copy()
        {
            return new BufferedByteVectorValues(vectors, dimension, docsWithField);
        }
    }
}
