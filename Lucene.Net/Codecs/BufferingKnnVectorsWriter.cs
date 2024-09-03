using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs;
public abstract class BufferingKnnVectorsWriter : KnnVectorsWriter
{
    private readonly IList<FieldWriter<object>> fields = new List();
    /// <summary>
    /// Sole constructor
    /// </summary>
    protected BufferingKnnVectorsWriter()
    {
    }

    public override KnnFieldVectorsWriter<object> AddField(FieldInfo fieldInfo)
    {
        FieldWriter<object> newField;
        switch (fieldInfo.GetVectorEncoding())
        {
            case FLOAT32:
                newField = new AnonymousFieldWriter(fieldInfo);
                break;
            case BYTE:
                newField = new AnonymousFieldWriter1(fieldInfo);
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
        public override float[] CopyValue(float[] vectorValue)
        {
            return ArrayUtil.CopyOfSubArray(vectorValue, 0, fieldInfo.GetVectorDimension());
        }
    }

    private sealed class AnonymousFieldWriter1 : FieldWriter<byte[]>
    {
        public override byte[] CopyValue(byte[] vectorValue)
        {
            return ArrayUtil.CopyOfSubArray(vectorValue, 0, fieldInfo.GetVectorDimension());
        }
    }

    public override void Flush(int maxDoc, Org.Apache.Lucene.Index.Sorter.DocMap sortMap)
    {
        foreach (FieldWriter<object> fieldData in fields)
        {
            switch (fieldData.fieldInfo.GetVectorEncoding())
            {
                case FLOAT32:
                    BufferedFloatVectorValues bufferedFloatVectorValues = new BufferedFloatVectorValues(fieldData.docsWithField, (IList<float[]>)(fieldData.vectors), fieldData.fieldInfo.GetVectorDimension());
                    FloatVectorValues floatVectorValues = sortMap != null ? new SortingFloatVectorValues(bufferedFloatVectorValues, sortMap) : bufferedFloatVectorValues;
                    WriteField(fieldData.fieldInfo, floatVectorValues, maxDoc);
                    break;
                case BYTE:
                    BufferedByteVectorValues bufferedByteVectorValues = new BufferedByteVectorValues(fieldData.docsWithField, (IList<byte[]>)(fieldData.vectors), fieldData.fieldInfo.GetVectorDimension());
                    ByteVectorValues byteVectorValues = sortMap != null ? new SortingByteVectorValues(bufferedByteVectorValues, sortMap) : bufferedByteVectorValues;
                    WriteField(fieldData.fieldInfo, byteVectorValues, maxDoc);
                    break;
            }
        }
    }

    /// <summary>
    /// Sorting FloatVectorValues that iterate over documents in the order of the provided sortMap
    /// </summary>
    private class SortingFloatVectorValues : FloatVectorValues
    {
        private readonly BufferedFloatVectorValues randomAccess;
        private readonly int[] docIdOffsets;
        private int docId = -1;
        internal SortingFloatVectorValues(BufferedFloatVectorValues @delegate, Org.Apache.Lucene.Index.Sorter.DocMap sortMap)
        {
            this.randomAccess = @delegate.Copy();
            this.docIdOffsets = new int[sortMap.Count()];
            // 0 means no vector for this (field, document)
            int offset = 1;
            int docID;
            while ((docID = @delegate.NextDoc()) != NO_MORE_DOCS)
            {
                int newDocID = sortMap.OldToNew(docID);
                docIdOffsets[newDocID] = offset++;
            }
        }

        public override int DocID()
        {
            return docId;
        }

        public override int NextDoc()
        {
            while (docId < docIdOffsets.Length - 1)
            {
                ++docId;
                if (docIdOffsets[docId] != 0)
                {
                    return docId;
                }
            }

            docId = NO_MORE_DOCS;
            return docId;
        }

        public override float[] VectorValue()
        {
            return randomAccess.VectorValue(docIdOffsets[docId] - 1);
        }

        public override int Dimension()
        {
            return randomAccess.Dimension();
        }

        public override int Size()
        {
            return randomAccess.Count();
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override VectorScorer Scorer(float[] target)
        {
            throw new NotSupportedException();
        }
    }

    /// <summary>
    /// Sorting FloatVectorValues that iterate over documents in the order of the provided sortMap
    /// </summary>
    private class SortingByteVectorValues : ByteVectorValues
    {
        private readonly BufferedByteVectorValues randomAccess;
        private readonly int[] docIdOffsets;
        private int docId = -1;
        internal SortingByteVectorValues(BufferedByteVectorValues @delegate, Org.Apache.Lucene.Index.Sorter.DocMap sortMap)
        {
            this.randomAccess = @delegate.Copy();
            this.docIdOffsets = new int[sortMap.Count()];
            // 0 means no vector for this (field, document)
            int offset = 1;
            int docID;
            while ((docID = @delegate.NextDoc()) != NO_MORE_DOCS)
            {
                int newDocID = sortMap.OldToNew(docID);
                docIdOffsets[newDocID] = offset++;
            }
        }

        public override int DocID()
        {
            return docId;
        }

        public override int NextDoc()
        {
            while (docId < docIdOffsets.Length - 1)
            {
                ++docId;
                if (docIdOffsets[docId] != 0)
                {
                    return docId;
                }
            }

            docId = NO_MORE_DOCS;
            return docId;
        }

        public override byte[] VectorValue()
        {
            return randomAccess.VectorValue(docIdOffsets[docId] - 1);
        }

        public override int Dimension()
        {
            return randomAccess.Dimension();
        }

        public override int Size()
        {
            return randomAccess.Count();
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override VectorScorer Scorer(byte[] target)
        {
            throw new NotSupportedException();
        }
    }

    public override long RamBytesUsed()
    {
        long total = 0;
        foreach (FieldWriter<object> field in fields)
        {
            total += field.RamBytesUsed();
        }

        return total;
    }

    public override void MergeOneField(FieldInfo fieldInfo, MergeState mergeState)
    {
        switch (fieldInfo.GetVectorEncoding())
        {
            case FLOAT32:
                FloatVectorValues floatVectorValues = MergedVectorValues.MergeFloatVectorValues(fieldInfo, mergeState);
                WriteField(fieldInfo, floatVectorValues, mergeState.segmentInfo.MaxDoc());
                break;
            case BYTE:
                ByteVectorValues byteVectorValues = MergedVectorValues.MergeByteVectorValues(fieldInfo, mergeState);
                WriteField(fieldInfo, byteVectorValues, mergeState.segmentInfo.MaxDoc());
                break;
        }
    }

    /// <summary>
    /// Write the provided float vector field
    /// </summary>
    protected abstract void WriteField(FieldInfo fieldInfo, FloatVectorValues floatVectorValues, int maxDoc);
    /// <summary>
    /// Write the provided byte vector field
    /// </summary>
    protected abstract void WriteField(FieldInfo fieldInfo, ByteVectorValues byteVectorValues, int maxDoc);
    private abstract class FieldWriter<T> : KnnFieldVectorsWriter<T>
    {
        private readonly FieldInfo fieldInfo;
        private readonly int dim;
        private readonly DocsWithFieldSet docsWithField;
        private readonly IList<T> vectors;
        private int lastDocID = -1;
        internal FieldWriter(FieldInfo fieldInfo)
        {
            this.fieldInfo = fieldInfo;
            this.dim = fieldInfo.GetVectorDimension();
            this.docsWithField = new DocsWithFieldSet();
            vectors = new List();
        }

        public override void AddValue(int docID, T value)
        {
            if (docID == lastDocID)
            {
                throw new ArgumentException("VectorValuesField \"" + fieldInfo.name + "\" appears more than once in this document (only one value is allowed per field)");
            }

            docsWithField.Add(docID);
            vectors.Add(CopyValue(value));
            lastDocID = docID;
        }

        public abstract override T CopyValue(T vectorValue);
        public override long RamBytesUsed()
        {
            if (vectors.Count == 0)
                return 0;
            return docsWithField.RamBytesUsed() + vectors.Count * (long)((RamUsageEstimator.NUM_BYTES_OBJECT_REF + RamUsageEstimator.NUM_BYTES_ARRAY_HEADER)) + vectors.Count * (long)(dim) * sizeof(float);
        }
    }

    private class BufferedFloatVectorValues : FloatVectorValues
    {
        internal readonly DocsWithFieldSet docsWithField;
        // These are always the vectors of a VectorValuesWriter, which are copied when added to it
        internal readonly IList<float[]> vectors;
        internal readonly int dimension;
        internal DocIdSetIterator docsWithFieldIter;
        internal int ord = -1;
        internal BufferedFloatVectorValues(DocsWithFieldSet docsWithField, IList<float[]> vectors, int dimension)
        {
            this.docsWithField = docsWithField;
            this.vectors = vectors;
            this.dimension = dimension;
            docsWithFieldIter = docsWithField.GetEnumerator();
        }

        public virtual BufferedFloatVectorValues Copy()
        {
            return new BufferedFloatVectorValues(docsWithField, vectors, dimension);
        }

        public override int Dimension()
        {
            return dimension;
        }

        public override int Size()
        {
            return vectors.Count;
        }

        public override float[] VectorValue()
        {
            return vectors[ord];
        }

        internal virtual float[] VectorValue(int targetOrd)
        {
            return vectors[targetOrd];
        }

        public override int DocID()
        {
            return docsWithFieldIter.DocID();
        }

        public override int NextDoc()
        {
            int docID = docsWithFieldIter.NextDoc();
            if (docID != NO_MORE_DOCS)
            {
                ++ord;
            }

            return docID;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override VectorScorer Scorer(float[] target)
        {
            throw new NotSupportedException();
        }
    }

    private class BufferedByteVectorValues : ByteVectorValues
    {
        internal readonly DocsWithFieldSet docsWithField;
        // These are always the vectors of a VectorValuesWriter, which are copied when added to it
        internal readonly IList<byte[]> vectors;
        internal readonly int dimension;
        internal DocIdSetIterator docsWithFieldIter;
        internal int ord = -1;
        internal BufferedByteVectorValues(DocsWithFieldSet docsWithField, IList<byte[]> vectors, int dimension)
        {
            this.docsWithField = docsWithField;
            this.vectors = vectors;
            this.dimension = dimension;
            docsWithFieldIter = docsWithField.GetEnumerator();
        }

        public virtual BufferedByteVectorValues Copy()
        {
            return new BufferedByteVectorValues(docsWithField, vectors, dimension);
        }

        public override int Dimension()
        {
            return dimension;
        }

        public override int Size()
        {
            return vectors.Count;
        }

        public override byte[] VectorValue()
        {
            return vectors[ord];
        }

        internal virtual byte[] VectorValue(int targetOrd)
        {
            return vectors[targetOrd];
        }

        public override int DocID()
        {
            return docsWithFieldIter.DocID();
        }

        public override int NextDoc()
        {
            int docID = docsWithFieldIter.NextDoc();
            if (docID != NO_MORE_DOCS)
            {
                ++ord;
            }

            return docID;
        }

        public override int Advance(int target)
        {
            throw new NotSupportedException();
        }

        public override VectorScorer Scorer(byte[] target)
        {
            throw new NotSupportedException();
        }
    }
}
