using Lucene.Index;
using Lucene.Search;
using Lucene.Util;
using static Lucene.Index.SortingCodecReader;

namespace Lucene.Codecs;

/// <summary>
/// Buffers up pending vector value(s) per doc, then flushes when segment flushes. Used for <c>SimpleTextKnnVectorsWriter</c> and for vectors writers before v 9.3 .
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class BufferingKnnVectorsWriter : KnnVectorsWriter
{
    private readonly IList<IFieldWriter> fields = new List<IFieldWriter>();
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected BufferingKnnVectorsWriter()
    {
    }

    public override IKnnFieldVectorsWriter AddField(FieldInfo fieldInfo)
    {
        IFieldWriter newField;
        switch (fieldInfo.VectorEncoding)
        {
            case VectorEncoding.Float32:
                newField = new AnonymousFieldWriter(fieldInfo);
                break;
            case VectorEncoding.Byte:
                newField = new AnonymousFieldWriter1(fieldInfo);
                break;
            case VectorEncoding.Float16:
                newField = new AnonymousFieldWriter2(fieldInfo);
                break;
            default:
                throw new NotSupportedException();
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
            return ArrayUtil.CopyOfSubArray(vectorValue, 0, FieldInfo.VectorDimension);
        }
    }

    private sealed class AnonymousFieldWriter1 : FieldWriter<byte[]>
    {
        public AnonymousFieldWriter1(FieldInfo fieldInfo) : base(fieldInfo)
        {
        }

        public override byte[] CopyValue(byte[] vectorValue)
        {
            return ArrayUtil.CopyOfSubArray(vectorValue, 0, FieldInfo.VectorDimension);
        }
    }

    private sealed class AnonymousFieldWriter2(FieldInfo fieldInfo) : FieldWriter<short[]>(fieldInfo)
    {
        public override short[] CopyValue(short[] vectorValue)
        {
            return ArrayUtil.CopyOfSubArray(vectorValue, 0, FieldInfo.VectorDimension);
        }
    }

    public override void Flush(int maxDoc, Lucene.Index.Sorter.DocMap sortMap)
    {
        foreach (IFieldWriter fieldData in fields)
        {
            switch (fieldData.FieldInfo.VectorEncoding)
            {
                case VectorEncoding.Float32:
                    BufferedFloatVectorValues bufferedFloatVectorValues = new BufferedFloatVectorValues(((FieldWriter<float[]>)fieldData).vectors, fieldData.FieldInfo.VectorDimension, fieldData.DocsWithField);
                    FloatVectorValues floatVectorValues = sortMap != null ? new SortingFloatVectorValues(bufferedFloatVectorValues, fieldData.DocsWithField, sortMap) : bufferedFloatVectorValues;
                    WriteField(fieldData.FieldInfo, floatVectorValues, maxDoc);
                    break;
                case VectorEncoding.Byte:
                    BufferedByteVectorValues bufferedByteVectorValues = new BufferedByteVectorValues(((FieldWriter<byte[]>)fieldData).vectors, fieldData.FieldInfo.VectorDimension, fieldData.DocsWithField);
                    ByteVectorValues byteVectorValues = sortMap != null ? new SortingByteVectorValues(bufferedByteVectorValues, fieldData.DocsWithField, sortMap) : bufferedByteVectorValues;
                    WriteField(fieldData.FieldInfo, byteVectorValues, maxDoc);
                    break;
                case VectorEncoding.Float16:
                    BufferedFloat16VectorValues bufferedFloat16VectorValues = new BufferedFloat16VectorValues(((FieldWriter<short[]>)fieldData).vectors, fieldData.FieldInfo.VectorDimension, fieldData.DocsWithField);
                    Float16VectorValues float16VectorValues = sortMap != null ? new SortingFloat16VectorValues(bufferedFloat16VectorValues, fieldData.DocsWithField, sortMap) : bufferedFloat16VectorValues;
                    WriteField(fieldData.FieldInfo, float16VectorValues, maxDoc);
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

        public override float[] GetVectorValue(int ord)
        {
            return @delegate.GetVectorValue(ord);
        }

        public override int Dimension => @delegate.Dimension;

        public override int Count => @delegate.Count;

        public override SortingFloatVectorValues Copy()
        {
            throw new NotSupportedException();
        }

        public override DocIndexIterator GetIterator()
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

        public override short[] GetVectorValue(int ord)
        {
            return @delegate.GetVectorValue(ord);
        }

        public override int Dimension => @delegate.Dimension;

        public override int Count => @delegate.Count;

        public override SortingFloat16VectorValues Copy()
        {
            throw new NotSupportedException();
        }

        public override DocIndexIterator GetIterator()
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

        public override byte[] GetVectorValue(int ord)
        {
            return @delegate.GetVectorValue(ord);
        }

        public override int Dimension => @delegate.Dimension;

        public override int Count => @delegate.Count;

        public override SortingByteVectorValues Copy()
        {
            throw new NotSupportedException();
        }

        public override DocIndexIterator GetIterator()
        {
            return iteratorSupplier.Get();
        }
    }

    public override long RamBytesUsed
    {
        get
        {
            long total = 0;
            foreach (IFieldWriter @field in fields)
            {
                total += @field.RamBytesUsed;
            }

            return total;
        }
    }

    public override IORunnable MergeOneField(FieldInfo fieldInfo, MergeState mergeState)
    {
        switch (fieldInfo.VectorEncoding)
        {
            case VectorEncoding.Float32:
                FloatVectorValues floatVectorValues = MergedVectorValues.MergeFloatVectorValues(fieldInfo, mergeState);
                WriteField(fieldInfo, floatVectorValues, mergeState.SegmentInfo.MaxDoc);
                break;
            case VectorEncoding.Byte:
                ByteVectorValues byteVectorValues = MergedVectorValues.MergeByteVectorValues(fieldInfo, mergeState);
                WriteField(fieldInfo, byteVectorValues, mergeState.SegmentInfo.MaxDoc);
                break;
            case VectorEncoding.Float16:
                Float16VectorValues float16VectorValues = MergedVectorValues.MergeFloat16VectorValues(fieldInfo, mergeState);
                WriteField(fieldInfo, float16VectorValues, mergeState.SegmentInfo.MaxDoc);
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
    private abstract class FieldWriter<T> : KnnFieldVectorsWriter<T>, IFieldWriter
    {
        public FieldInfo FieldInfo { get; private set; }
        private readonly int dim;
        public DocsWithFieldSet DocsWithField { get; private set; }
        internal readonly IList<T> vectors;
        private int lastDocID = -1;
        internal FieldWriter(FieldInfo fieldInfo)
        {
            this.FieldInfo = fieldInfo;
            this.dim = fieldInfo.VectorDimension;
            this.DocsWithField = new DocsWithFieldSet();
            vectors = new List<T>();
        }

        public override void AddValue(int docID, T value)
        {
            if (docID == lastDocID)
            {
                throw new ArgumentException("VectorValuesField \"" + FieldInfo.Name + "\" appears more than once in this document (only one value is allowed per field)");
            }

            if (Asserts.Enabled && !(docID > lastDocID))
                throw new InvalidOperationException("docID>lastDocID");
            DocsWithField.Add(docID);
            vectors.Add(CopyValue(value));
            lastDocID = docID;
        }

        public abstract override T CopyValue(T vectorValue);
        public override long RamBytesUsed
        {
            get
            {
                if (vectors.IsEmpty())
                {
                    return 0;
                }

                return DocsWithField.RamBytesUsed + vectors.Count * (long)(RamUsageEstimator.NumBytesObjectRef + RamUsageEstimator.NumBytesArrayHeader) + vectors.Count * (long)dim * FieldInfo.VectorEncoding.ByteSize();
            }
        }
    }

    private interface IFieldWriter : IKnnFieldVectorsWriter
    {
        FieldInfo FieldInfo { get; }
        DocsWithFieldSet DocsWithField { get; }
        long RamBytesUsed { get; }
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
            this.iterator = FromDISI(docsWithField.GetIterator());
        }

        public override int Dimension => dimension;

        public override int Count => vectors.Count;

        public override int OrdToDoc(int ord)
        {
            return ord;
        }

        public override float[] GetVectorValue(int targetOrd)
        {
            return vectors[targetOrd];
        }

        public override DocIndexIterator GetIterator()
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
            this.iterator = FromDISI(docsWithField.GetIterator());
        }

        public override int Dimension => dimension;

        public override int Count => vectors.Count;

        public override int OrdToDoc(int ord)
        {
            return ord;
        }

        public override short[] GetVectorValue(int targetOrd)
        {
            return vectors[targetOrd];
        }

        public override DocIndexIterator GetIterator()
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
            iterator = FromDISI(docsWithField.GetIterator());
        }

        public override int Dimension => dimension;

        public override int Count => vectors.Count;

        public override byte[] GetVectorValue(int targetOrd)
        {
            return vectors[targetOrd];
        }

        public override DocIndexIterator GetIterator()
        {
            return iterator;
        }

        public override BufferedByteVectorValues Copy()
        {
            return new BufferedByteVectorValues(vectors, dimension, docsWithField);
        }
    }
}
