using static Org.Apache.Lucene.Codecs.Lucene99.Lucene99HnswVectorsReader;
using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Codecs.Hnsw;
using Org.Apache.Lucene.Codecs.Lucene95;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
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

namespace Org.Apache.Lucene.Codecs.Lucene99;
public sealed class Lucene99FlatVectorsReader : FlatVectorsReader
{
    private static readonly long SHALLOW_SIZE = RamUsageEstimator.ShallowSizeOfInstance(typeof(Lucene99FlatVectorsFormat));
    private readonly Dictionary<string, FieldEntry> fields = new Dictionary();
    private readonly IndexInput vectorData;
    public Lucene99FlatVectorsReader(SegmentReadState state, FlatVectorsScorer scorer) : base(scorer)
    {
        int versionMeta = ReadMetadata(state);
        bool success = false;
        try
        {
            vectorData = OpenDataInput(state, versionMeta, Lucene99FlatVectorsFormat.VECTOR_DATA_EXTENSION, Lucene99FlatVectorsFormat.VECTOR_DATA_CODEC_NAME, state.context.WithReadAdvice(ReadAdvice.RANDOM));
            success = true;
        }
        finally
        {
            if (success == false)
            {
                IOUtils.CloseWhileHandlingException(this);
            }
        }
    }

    private int ReadMetadata(SegmentReadState state)
    {
        string metaFileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, Lucene99FlatVectorsFormat.META_EXTENSION);
        int versionMeta = -1;
        using (Org.Apache.Lucene.Store.ChecksumIndexInput meta = state.directory.OpenChecksumInput(metaFileName))
        {
            Exception priorE = null;
            try
            {
                versionMeta = CodecUtil.CheckIndexHeader(meta, Lucene99FlatVectorsFormat.META_CODEC_NAME, Lucene99FlatVectorsFormat.VERSION_START, Lucene99FlatVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
                ReadFields(meta, state.fieldInfos);
            }
            catch (Exception exception)
            {
                priorE = exception;
            }
            finally
            {
                CodecUtil.CheckFooter(meta, priorE);
            }
        }

        return versionMeta;
    }

    private static IndexInput OpenDataInput(SegmentReadState state, int versionMeta, string fileExtension, string codecName, Org.Apache.Lucene.Store.IOContext context)
    {
        string fileName = IndexFileNames.SegmentFileName(state.segmentInfo.name, state.segmentSuffix, fileExtension);
        IndexInput @in = state.directory.OpenInput(fileName, context);
        bool success = false;
        try
        {
            int versionVectorData = CodecUtil.CheckIndexHeader(@in, codecName, Lucene99FlatVectorsFormat.VERSION_START, Lucene99FlatVectorsFormat.VERSION_CURRENT, state.segmentInfo.GetId(), state.segmentSuffix);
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

    private void ReadFields(Org.Apache.Lucene.Store.ChecksumIndexInput meta, FieldInfos infos)
    {
        for (int fieldNumber = meta.ReadInt(); fieldNumber != -1; fieldNumber = meta.ReadInt())
        {
            FieldInfo info = infos.FieldInfo(fieldNumber);
            if (info == null)
            {
                throw new Org.Apache.Lucene.Index.CorruptIndexException("Invalid field number: " + fieldNumber, meta);
            }

            FieldEntry fieldEntry = FieldEntry.Create(meta, info);
            fields.Put(info.name, fieldEntry);
        }
    }

    public override long RamBytesUsed()
    {
        return Lucene99FlatVectorsReader.SHALLOW_SIZE + RamUsageEstimator.SizeOfMap(fields, RamUsageEstimator.ShallowSizeOfInstance(typeof(FieldEntry)));
    }

    public override void CheckIntegrity()
    {
        CodecUtil.ChecksumEntireFile(vectorData);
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

        return OffHeapFloatVectorValues.Load(fieldEntry.similarityFunction, vectorScorer, fieldEntry.ordToDoc, fieldEntry.vectorEncoding, fieldEntry.dimension, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, vectorData);
    }

    public override ByteVectorValues GetByteVectorValues(string field)
    {
        FieldEntry fieldEntry = fields[field];
        if (fieldEntry == null)
        {
            throw new ArgumentException("field=\"" + field + "\" not found");
        }

        if (fieldEntry.vectorEncoding != VectorEncoding.BYTE)
        {
            throw new ArgumentException("field=\"" + field + "\" is encoded as: " + fieldEntry.vectorEncoding + " expected: " + VectorEncoding.BYTE);
        }

        return OffHeapByteVectorValues.Load(fieldEntry.similarityFunction, vectorScorer, fieldEntry.ordToDoc, fieldEntry.vectorEncoding, fieldEntry.dimension, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, vectorData);
    }

    public override RandomVectorScorer GetRandomVectorScorer(string field, float[] target)
    {
        FieldEntry fieldEntry = fields[field];
        if (fieldEntry == null || fieldEntry.vectorEncoding != VectorEncoding.FLOAT32)
        {
            return null;
        }

        return vectorScorer.GetRandomVectorScorer(fieldEntry.similarityFunction, OffHeapFloatVectorValues.Load(fieldEntry.similarityFunction, vectorScorer, fieldEntry.ordToDoc, fieldEntry.vectorEncoding, fieldEntry.dimension, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, vectorData), target);
    }

    public override RandomVectorScorer GetRandomVectorScorer(string field, byte[] target)
    {
        FieldEntry fieldEntry = fields[field];
        if (fieldEntry == null || fieldEntry.vectorEncoding != VectorEncoding.BYTE)
        {
            return null;
        }

        return vectorScorer.GetRandomVectorScorer(fieldEntry.similarityFunction, OffHeapByteVectorValues.Load(fieldEntry.similarityFunction, vectorScorer, fieldEntry.ordToDoc, fieldEntry.vectorEncoding, fieldEntry.dimension, fieldEntry.vectorDataOffset, fieldEntry.vectorDataLength, vectorData), target);
    }

    public override void Dispose()
    {
        IOUtils.Dispose(vectorData);
    }

    private record FieldEntry(VectorSimilarityFunction similarityFunction, VectorEncoding vectorEncoding, long vectorDataOffset, long vectorDataLength, int dimension, int size, OrdToDocDISIReaderConfiguration ordToDoc, FieldInfo info)
    {
        FieldEntry()
        {
            if (similarityFunction != info.GetVectorSimilarityFunction())
            {
                throw new InvalidOperationException("Inconsistent vector similarity function for field=\"" + info.name + "\"; " + similarityFunction + " != " + info.GetVectorSimilarityFunction());
            }

            int infoVectorDimension = info.GetVectorDimension();
            if (infoVectorDimension != dimension)
            {
                throw new InvalidOperationException("Inconsistent vector dimension for field=\"" + info.name + "\"; " + infoVectorDimension + " != " + dimension);
            }

            int byteSize = info.GetVectorEncoding() switch
            {
                BYTE => sizeof(byte),
                FLOAT32 => sizeof(float)
            };
            long vectorBytes = Math.MultiplyExact((long)(infoVectorDimension), byteSize);
            long numBytes = Math.MultiplyExact(vectorBytes, size);
            if (numBytes != vectorDataLength)
            {
                throw new InvalidOperationException("Vector data length " + vectorDataLength + " not matching size=" + size + " * dim=" + dimension + " * byteSize=" + byteSize + " = " + numBytes);
            }
        }

        internal static FieldEntry Create(IndexInput input, FieldInfo info)
        {
            VectorEncoding vectorEncoding = ReadVectorEncoding(input);
            VectorSimilarityFunction similarityFunction = ReadSimilarityFunction(input);
            var vectorDataOffset = input.ReadVLong();
            var vectorDataLength = input.ReadVLong();
            var dimension = input.ReadVInt();
            var size = input.ReadInt();
            var ordToDoc = OrdToDocDISIReaderConfiguration.FromStoredMeta(input, size);
            return new FieldEntry(similarityFunction, vectorEncoding, vectorDataOffset, vectorDataLength, dimension, size, ordToDoc, info);
        }
    }
}