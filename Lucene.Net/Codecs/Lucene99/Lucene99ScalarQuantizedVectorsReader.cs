using static Org.Apache.Lucene.Codecs.Lucene99.Lucene99HnswVectorsReader;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Codecs.Lucene95;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Search;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
using Org.Apache.Lucene.Util.Hnsw;
using Org.Apache.Lucene.Util.Quantization;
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

namespace Org.Apache.Lucene.Codecs.Lucene99;
public sealed class Lucene99ScalarQuantizedVectorsReader : FlatVectorsReader, QuantizedVectorsReader
{
    private static readonly long SHALLOW_SIZE = RamUsageEstimator.ShallowSizeOfInstance(typeof(Lucene99ScalarQuantizedVectorsReader));
    private readonly Dictionary<string, FieldEntry> fields = new Dictionary();
    private readonly IndexInput quantizedVectorData;
    private readonly FlatVectorsReader rawVectorsReader;
    public Lucene99ScalarQuantizedVectorsReader(SegmentReadState state, FlatVectorsReader rawVectorsReader, FlatVectorsScorer scorer) : base(scorer)
    {
        this.rawVectorsReader = rawVectorsReader;
        int versionMeta = -1;
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99ScalarQuantizedVectorsFormat.META_EXTENSION);
        bool success = false;
        try
        {
            using (Org.Apache.Lucene.Store.ChecksumIndexInput meta = state.directory.OpenChecksumInput(metaFileName))
            {
                Exception priorE = null;
                try
                {
                    versionMeta = CodecUtil.CheckIndexHeader(meta, Lucene99ScalarQuantizedVectorsFormat.META_CODEC_NAME, Lucene99ScalarQuantizedVectorsFormat.VERSION_START, Lucene99ScalarQuantizedVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
                    ReadFields(meta, versionMeta, state.fieldInfos);
                }
                catch (Exception exception)
                {
                    priorE = exception;
                }
                finally
                {
                    CodecUtil.CheckFooter(meta, priorE);
                }

                quantizedVectorData = OpenDataInput(state, versionMeta, Lucene99ScalarQuantizedVectorsFormat.VECTOR_DATA_EXTENSION, Lucene99ScalarQuantizedVectorsFormat.VECTOR_DATA_CODEC_NAME, state.context.WithReadAdvice(ReadAdvice.RANDOM));
                success = true;
            }
        }
        finally
        {
            if (success == false)
            {
                IOUtils.CloseWhileHandlingException(this);
            }
        }
    }

    private void ReadFields(Org.Apache.Lucene.Store.ChecksumIndexInput meta, int versionMeta, FieldInfos infos)
    {
        for (int fieldNumber = meta.ReadInt(); fieldNumber != -1; fieldNumber = meta.ReadInt())
        {
            FieldInfo info = infos.FieldInfo(fieldNumber);
            if (info == null)
            {
                throw new Org.Apache.Lucene.Index.CorruptIndexException("Invalid field number: " + fieldNumber, meta);
            }

            FieldEntry fieldEntry = ReadField(meta, versionMeta, info);
            ValidateFieldEntry(info, fieldEntry);
            fields.Put(info.name, fieldEntry);
        }
    }

    internal static void ValidateFieldEntry(FieldInfo info, FieldEntry fieldEntry)
    {
        int dimension = info.GetVectorDimension();
        if (dimension != fieldEntry.dimension)
        {
            throw new InvalidOperationException("Inconsistent vector dimension for field=\"" + info.name + "\"; " + dimension + " != " + fieldEntry.dimension);
        }

        long quantizedVectorBytes;
        if (fieldEntry.compress)
        {
            // two dimensions -> one byte
            quantizedVectorBytes = ((dimension + 1) >> 1) + sizeof(float);
        }
        else
        {
            // one dimension -> one byte
            quantizedVectorBytes = dimension + sizeof(float);
        }

        long numQuantizedVectorBytes = Math.MultiplyExact(quantizedVectorBytes, fieldEntry.size);
        if (numQuantizedVectorBytes != fieldEntry.vectorDataLength)
        {
            throw new InvalidOperationException("Quantized vector data length " + fieldEntry.vectorDataLength + " not matching size=" + fieldEntry.size + " * (dim=" + dimension + " + 4)" + " = " + numQuantizedVectorBytes);
        }
    }

    public override void CheckIntegrity()
    {
        rawVectorsReader.CheckIntegrity();
        CodecUtil.ChecksumEntireFile(quantizedVectorData);
    }

    public override FloatVectorValues GetFloatVectorValues(string field)
    {
        FieldEntry fieldEntry = fields[field];
        if (fieldEntry == null)
        {
            throw new ArgumentException("field=\"" + field + "\" not found");
        }

        if (fieldEntry.vectorEncoding != VectorEncoding.FLOAT32)
        {
            throw new ArgumentException("field=\"" + field + "\" is encoded as: " + fieldEntry.vectorEncoding + " expected: " + VectorEncoding.FLOAT32);
        }

        FloatVectorValues rawVectorValues = rawVectorsReader.GetFloatVectorValues(field);
        OffHeapQuantizedByteVectorValues quantizedByteVectorValues = OffHeapQuantizedByteVectorValues.Load(fieldEntry.ordToDoc, fieldEntry.dimension, fieldEntry.size, fieldEntry.scalarQuantizer, fieldEntry.similarityFunction, vectorScorer, fieldEntry.compress, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, quantizedVectorData);
        return new QuantizedVectorValues(rawVectorValues, quantizedByteVectorValues);
    }

    public override ByteVectorValues GetByteVectorValues(string field)
    {
        return rawVectorsReader.GetByteVectorValues(field);
    }

    private static IndexInput OpenDataInput(SegmentReadState state, int versionMeta, string fileExtension, string codecName, Org.Apache.Lucene.Store.IOContext context)
    {
        string fileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, fileExtension);
        IndexInput @in = state.directory.OpenInput(fileName, context);
        bool success = false;
        try
        {
            int versionVectorData = CodecUtil.CheckIndexHeader(@in, codecName, Lucene99ScalarQuantizedVectorsFormat.VERSION_START, Lucene99ScalarQuantizedVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
            if (versionMeta != versionVectorData)
            {
                throw new Org.Apache.Lucene.Index.CorruptIndexException("Format versions mismatch: meta=" + versionMeta + ", " + codecName + "=" + versionVectorData, @in);
            }

            CodecUtil.RetrieveChecksum(@in);
            success = true;
            return @in;
        }
        finally
        {
            if (success == false)
            {
                IOUtils.CloseWhileHandlingException(@in);
            }
        }
    }

    public override RandomVectorScorer GetRandomVectorScorer(string field, float[] target)
    {
        FieldEntry fieldEntry = fields[field];
        if (fieldEntry == null || fieldEntry.vectorEncoding != VectorEncoding.FLOAT32)
        {
            return null;
        }

        if (fieldEntry.scalarQuantizer == null)
        {
            return rawVectorsReader.GetRandomVectorScorer(field, target);
        }

        OffHeapQuantizedByteVectorValues vectorValues = OffHeapQuantizedByteVectorValues.Load(fieldEntry.ordToDoc, fieldEntry.dimension, fieldEntry.size, fieldEntry.scalarQuantizer, fieldEntry.similarityFunction, vectorScorer, fieldEntry.compress, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, quantizedVectorData);
        return vectorScorer.GetRandomVectorScorer(fieldEntry.similarityFunction, vectorValues, target);
    }

    public override RandomVectorScorer GetRandomVectorScorer(string field, byte[] target)
    {
        return rawVectorsReader.GetRandomVectorScorer(field, target);
    }

    public override void Dispose()
    {
        IOUtils.Dispose(quantizedVectorData, rawVectorsReader);
    }

    public override long RamBytesUsed()
    {
        long size = SHALLOW_SIZE;
        size += RamUsageEstimator.SizeOfMap(fields, RamUsageEstimator.ShallowSizeOfInstance(typeof(FieldEntry)));
        size += rawVectorsReader.RamBytesUsed();
        return size;
    }

    private FieldEntry ReadField(IndexInput input, int versionMeta, FieldInfo info)
    {
        VectorEncoding vectorEncoding = ReadVectorEncoding(input);
        VectorSimilarityFunction similarityFunction = ReadSimilarityFunction(input);
        if (similarityFunction != info.GetVectorSimilarityFunction())
        {
            throw new InvalidOperationException("Inconsistent vector similarity function for field=\"" + info.name + "\"; " + similarityFunction + " != " + info.GetVectorSimilarityFunction());
        }

        return FieldEntry.Create(input, versionMeta, vectorEncoding, info.GetVectorSimilarityFunction());
    }

    public QuantizedByteVectorValues GetQuantizedVectorValues(string fieldName)
    {
        FieldEntry fieldEntry = fields[fieldName];
        if (fieldEntry == null || fieldEntry.vectorEncoding != VectorEncoding.FLOAT32)
        {
            return null;
        }

        return OffHeapQuantizedByteVectorValues.Load(fieldEntry.ordToDoc, fieldEntry.dimension, fieldEntry.size, fieldEntry.scalarQuantizer, fieldEntry.similarityFunction, vectorScorer, fieldEntry.compress, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, quantizedVectorData);
    }

    public ScalarQuantizer GetQuantizationState(string fieldName)
    {
        FieldEntry fieldEntry = fields[fieldName];
        if (fieldEntry == null || fieldEntry.vectorEncoding != VectorEncoding.FLOAT32)
        {
            return null;
        }

        return fieldEntry.scalarQuantizer;
    }

    private record FieldEntry(VectorSimilarityFunction similarityFunction, VectorEncoding vectorEncoding, int dimension, long vectorDataOffset, long vectorDataLength, ScalarQuantizer scalarQuantizer, int size, byte bits, bool compress, OrdToDocDISIReaderConfiguration ordToDoc)
    {
        internal static FieldEntry Create(IndexInput input, int versionMeta, VectorEncoding vectorEncoding, VectorSimilarityFunction similarityFunction)
        {
            var vectorDataOffset = input.ReadVLong();
            var vectorDataLength = input.ReadVLong();
            var dimension = input.ReadVInt();
            var size = input.ReadInt();
            ScalarQuantizer scalarQuantizer;
            byte bits;
            bool compress;
            if (size > 0)
            {
                if (versionMeta < Lucene99ScalarQuantizedVectorsFormat.VERSION_ADD_BITS)
                {
                    // confidenceInterval, unused
                    int floatBits = input.ReadInt();
                    if (floatBits == -1)
                    {
                        // indicates a null confidence interval
                        throw new Org.Apache.Lucene.Index.CorruptIndexException("Missing confidence interval for scalar quantizer", input);
                    }

                    float confidenceInterval = Float.IntBitsToFloat(floatBits);
                    // indicates a dynamic interval, which shouldn't be provided in this version
                    if (confidenceInterval == Lucene99ScalarQuantizedVectorsFormat.DYNAMIC_CONFIDENCE_INTERVAL)
                    {
                        throw new Org.Apache.Lucene.Index.CorruptIndexException("Invalid confidence interval for scalar quantizer: " + confidenceInterval, input);
                    }

                    bits = (byte)(7);
                    compress = false;
                    float minQuantile = Float.IntBitsToFloat(input.ReadInt());
                    float maxQuantile = Float.IntBitsToFloat(input.ReadInt());
                    scalarQuantizer = new ScalarQuantizer(minQuantile, maxQuantile, (byte)(7));
                }
                else
                {
                    // confidenceInterval, unused
                    input.ReadInt();
                    bits = input.ReadByte();
                    compress = input.ReadByte() == 1;
                    float minQuantile = Float.IntBitsToFloat(input.ReadInt());
                    float maxQuantile = Float.IntBitsToFloat(input.ReadInt());
                    scalarQuantizer = new ScalarQuantizer(minQuantile, maxQuantile, bits);
                }
            }
            else
            {
                scalarQuantizer = null;
                bits = (byte)(7);
                compress = false;
            }

            var ordToDoc = OrdToDocDISIReaderConfiguration.FromStoredMeta(input, size);
            return new FieldEntry(similarityFunction, vectorEncoding, dimension, vectorDataOffset, vectorDataLength, scalarQuantizer, size, bits, compress, ordToDoc);
        }
    }

    private sealed class QuantizedVectorValues : FloatVectorValues
    {
        private readonly FloatVectorValues rawVectorValues;
        private readonly QuantizedByteVectorValues quantizedVectorValues;
        internal QuantizedVectorValues(FloatVectorValues rawVectorValues, QuantizedByteVectorValues quantizedVectorValues)
        {
            this.rawVectorValues = rawVectorValues;
            this.quantizedVectorValues = quantizedVectorValues;
        }

        public override int Dimension()
        {
            return rawVectorValues.Dimension();
        }

        public override int Size()
        {
            return rawVectorValues.Count();
        }

        public override float[] VectorValue(int ord)
        {
            return rawVectorValues.VectorValue(ord);
        }

        public override int OrdToDoc(int ord)
        {
            return rawVectorValues.OrdToDoc(ord);
        }

        public override QuantizedVectorValues Copy()
        {
            return new QuantizedVectorValues(rawVectorValues.Copy(), quantizedVectorValues.Copy());
        }

        public override VectorScorer Scorer(float[] query)
        {
            return quantizedVectorValues.Scorer(query);
        }

        public override DocIndexIterator GetEnumerator()
        {
            return rawVectorValues.GetEnumerator();
        }
    }
}
