using Lucene.Codecs;
using Lucene.Index;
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

namespace Lucene.Codecs.Lucene94;
public sealed class Lucene94FieldInfosFormat : FieldInfosFormat
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene94FieldInfosFormat()
    {
    }

    public override FieldInfos Read(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo segmentInfo, string segmentSuffix, Lucene.Store.IOContext context)
    {
        string fileName = IndexFileNames.SegmentFileName(segmentInfo.name, segmentSuffix, EXTENSION);
        using (Lucene.Store.ChecksumIndexInput input = directory.OpenChecksumInput(fileName))
        {
            Exception priorE = null;
            FieldInfo[] infos = null;
            try
            {
                int format = CodecUtil.CheckIndexHeader(input, Lucene94FieldInfosFormat.CODEC_NAME, Lucene94FieldInfosFormat.FORMAT_START, Lucene94FieldInfosFormat.FORMAT_CURRENT, segmentInfo.GetId(), segmentSuffix);
                // read in the size
                int size = input.ReadVInt();
                infos = new FieldInfo[size];
                // previous field's attribute map, we share when possible:
                IDictionary<string, string> lastAttributes = Collections.EmptyMap<string, string>();
                for (int i = 0; i < size; i++)
                {
                    string name = input.ReadString();
                    int fieldNumber = input.ReadVInt();
                    if (fieldNumber < 0)
                    {
                        throw new Lucene.Index.CorruptIndexException("invalid field number for field: " + name + ", fieldNumber=" + fieldNumber, input);
                    }

                    byte bits = input.ReadByte();
                    bool storeTermVector = (bits & STORE_TERMVECTOR) != 0;
                    bool omitNorms = (bits & OMIT_NORMS) != 0;
                    bool storePayloads = (bits & STORE_PAYLOADS) != 0;
                    bool isSoftDeletesField = (bits & SOFT_DELETES_FIELD) != 0;
                    bool isParentField = format >= FORMAT_PARENT_FIELD ? (bits & PARENT_FIELD_FIELD) != 0 : false;
                    if ((bits & 0xC0) != 0)
                    {
                        throw new Lucene.Index.CorruptIndexException("unused bits are set \"" + Convert.ToString(bits, 2) + "\"", input);
                    }

                    if (format < FORMAT_PARENT_FIELD && (bits & 0xF0) != 0)
                    {
                        throw new Lucene.Index.CorruptIndexException("parent field bit is set but shouldn't \"" + Convert.ToString(bits, 2) + "\"", input);
                    }

                    if (format < FORMAT_DOCVALUE_SKIPPER && (bits & DOCVALUES_SKIPPER) != 0)
                    {
                        throw new Lucene.Index.CorruptIndexException("doc values skipper bit is set but shouldn't \"" + Convert.ToString(bits, 2) + "\"", input);
                    }

                    IndexOptions indexOptions = GetIndexOptions(input, input.ReadByte());
                    // DV Types are packed in one byte
                    DocValuesType docValuesType = GetDocValuesType(input, input.ReadByte());
                    DocValuesSkipIndexType docValuesSkipIndex;
                    if (format >= FORMAT_DOCVALUE_SKIPPER)
                    {
                        docValuesSkipIndex = GetDocValuesSkipIndexType(input, input.ReadByte());
                    }
                    else
                    {
                        docValuesSkipIndex = DocValuesSkipIndexType.NONE;
                    }

                    long dvGen = input.ReadLong();
                    IDictionary<string, string> attributes = input.ReadMapOfStrings();
                    // just use the last field's map if its the same
                    if (attributes.Equals(lastAttributes))
                    {
                        attributes = lastAttributes;
                    }

                    lastAttributes = attributes;
                    int pointDataDimensionCount = input.ReadVInt();
                    int pointNumBytes;
                    int pointIndexDimensionCount = pointDataDimensionCount;
                    if (pointDataDimensionCount != 0)
                    {
                        pointIndexDimensionCount = input.ReadVInt();
                        pointNumBytes = input.ReadVInt();
                    }
                    else
                    {
                        pointNumBytes = 0;
                    }

                    int vectorDimension = input.ReadVInt();
                    VectorEncoding vectorEncoding = GetVectorEncoding(input, input.ReadByte());
                    VectorSimilarityFunction vectorDistFunc = GetDistFunc(input, input.ReadByte());
                    try
                    {
                        infos[i] = new FieldInfo(name, fieldNumber, storeTermVector, omitNorms, storePayloads, indexOptions, docValuesType, docValuesSkipIndex, dvGen, attributes, pointDataDimensionCount, pointIndexDimensionCount, pointNumBytes, vectorDimension, vectorEncoding, vectorDistFunc, isSoftDeletesField, isParentField);
                        infos[i].CheckConsistency();
                    }
                    catch (InvalidOperationException e)
                    {
                        throw new Lucene.Index.CorruptIndexException("invalid fieldinfo for field: " + name + ", fieldNumber=" + fieldNumber, input, e);
                    }
                }
            }
            catch (Exception exception)
            {
                priorE = exception;
            }
            finally
            {
                CodecUtil.CheckFooter(input, priorE);
            }

            return new FieldInfos(infos);
        }
    }

    static Lucene94FieldInfosFormat()
    {
        // We "mirror" DocValues enum values with the constants below; let's try to ensure if we add a
        // new DocValuesType while this format is
        // still used for writing, we remember to fix this encoding:
        if (!(Enum.GetValues<DocValuesType>().Length == 6))
            Trace.Fail("DocValuesType.Values().length==6"); ;
        // still used for writing, we remember to fix this encoding:
        if (!(Enum.GetValues<IndexOptions>().Length == 5))
            Trace.Fail("IndexOptions.Values().length==5");
    }

    private static byte DocValuesByte(DocValuesType type)
    {
        switch (type)
        {
            case DocValuesType.NONE:
                return 0;
            case DocValuesType.NUMERIC:
                return 1;
            case DocValuesType.BINARY:
                return 2;
            case DocValuesType.SORTED:
                return 3;
            case DocValuesType.SORTED_SET:
                return 4;
            case DocValuesType.SORTED_NUMERIC:
                return 5;
            default:
                // BUG
                throw new InvalidOperationException("unhandled DocValuesType: " + type);
                break;
        }
    }

    private static byte DocValuesSkipIndexByte(DocValuesSkipIndexType type)
    {
        switch (type)
        {
            case DocValuesSkipIndexType.NONE:
                return 0;
            case DocValuesSkipIndexType.RANGE:
                return 1;
            default:
                // BUG
                throw new InvalidOperationException("unhandled DocValuesSkipIndexType: " + type);
                break;
        }
    }

    private static DocValuesType GetDocValuesType(IndexInput input, byte b)
    {
        switch (b)
        {
            case 0:
                return DocValuesType.NONE;
            case 1:
                return DocValuesType.NUMERIC;
            case 2:
                return DocValuesType.BINARY;
            case 3:
                return DocValuesType.SORTED;
            case 4:
                return DocValuesType.SORTED_SET;
            case 5:
                return DocValuesType.SORTED_NUMERIC;
            default:
                throw new Lucene.Index.CorruptIndexException("invalid docvalues byte: " + b, input);
                break;
        }
    }

    private static DocValuesSkipIndexType GetDocValuesSkipIndexType(IndexInput input, byte b)
    {
        switch (b)
        {
            case 0:
                return DocValuesSkipIndexType.NONE;
            case 1:
                return DocValuesSkipIndexType.RANGE;
            default:
                throw new Lucene.Index.CorruptIndexException("invalid docvaluesskipindex byte: " + b, input);
                break;
        }
    }

    private static VectorEncoding GetVectorEncoding(IndexInput input, byte b)
    {
        VectorEncoding[] values = Enum.GetValues<VectorEncoding>();
        if (b < 0 || b >= values.Length)
        {
            throw new Lucene.Index.CorruptIndexException("invalid vector encoding: " + b, input);
        }

        return values[b];
    }

    private static VectorSimilarityFunction GetDistFunc(IndexInput input, byte b)
    {
        try
        {
            return DistOrdToFunc(b);
        }
        catch (ArgumentException e)
        {
            throw new Lucene.Index.CorruptIndexException("invalid distance function: " + b, input, e);
        }
    }

    // List of vector similarity functions. This list is defined here, in order
    // to avoid an undesirable dependency on the declaration and order of values
    // in VectorSimilarityFunction. The list values and order have been chosen to
    // match that of VectorSimilarityFunction in, at least, Lucene 9.10. Values
    internal static readonly IList<VectorSimilarityFunction> SIMILARITY_FUNCTIONS = ListUtils.Of(VectorSimilarityFunction.EUCLIDEAN, VectorSimilarityFunction.DOT_PRODUCT, VectorSimilarityFunction.COSINE, VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT);
    internal static VectorSimilarityFunction DistOrdToFunc(byte i)
    {
        if (i < 0 || i >= SIMILARITY_FUNCTIONS.Count)
        {
            throw new ArgumentException("invalid distance function: " + i);
        }

        return SIMILARITY_FUNCTIONS[i];
    }

    internal static byte DistFuncToOrd(VectorSimilarityFunction func)
    {
        for (int i = 0; i < SIMILARITY_FUNCTIONS.Count; i++)
        {
            if (SIMILARITY_FUNCTIONS[i].Equals(func))
            {
                return (byte)(i);
            }
        }

        throw new ArgumentException("invalid distance function: " + func);
    }

    static Lucene94FieldInfosFormat()
    {
        // We "mirror" IndexOptions enum values with the constants below; let's try to ensure if we add
        // a new IndexOption while this format is
        // still used for writing, we remember to fix this encoding:
        if (!(IndexOptions.Values().length == 6))
            Debug.Fail("IndexOptions.Values().length==6");
    }

    private static byte IndexOptionsByte(IndexOptions indexOptions)
    {
        switch (indexOptions)
        {
            case IndexOptions.NONE:
                return 0;
            case IndexOptions.DOCS:
                return 1;
            case IndexOptions.DOCS_AND_FREQS:
                return 2;
            case IndexOptions.DOCS_AND_FREQS_AND_POSITIONS:
                return 3;
            case IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS:
                return 4;
            case DOCS_AND_CUSTOM_FREQS:
                return 5;
            default:
                // BUG:
                throw new InvalidOperationException("unhandled IndexOptions: " + indexOptions);
                break;
        }
    }

    private static IndexOptions GetIndexOptions(IndexInput input, byte b)
    {
        switch (b)
        {
            case 0:
                return IndexOptions.NONE;
            case 1:
                return IndexOptions.DOCS;
            case 2:
                return IndexOptions.DOCS_AND_FREQS;
            case 3:
                return IndexOptions.DOCS_AND_FREQS_AND_POSITIONS;
            case 4:
                return IndexOptions.DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS;
            case 5:
                return IndexOptions.DOCS_AND_CUSTOM_FREQS;
            default:
                // BUG
                throw new Lucene.Index.CorruptIndexException("invalid IndexOptions byte: " + b, input);
                break;
        }
    }

    public override void Write(Lucene.Store.Directory directory, Lucene.Index.SegmentInfo segmentInfo, string segmentSuffix, FieldInfos infos, Lucene.Store.IOContext context)
    {
        string fileName = IndexFileNames.SegmentFileName(segmentInfo.name, segmentSuffix, EXTENSION);
        using (Lucene.Store.IndexOutput output = directory.CreateOutput(fileName, context))
        {
            CodecUtil.WriteIndexHeader(output, Lucene94FieldInfosFormat.CODEC_NAME, Lucene94FieldInfosFormat.FORMAT_CURRENT, segmentInfo.GetId(), segmentSuffix);
            output.WriteVInt(infos.Size());
            foreach (FieldInfo fi in infos)
            {
                fi.CheckConsistency();
                output.WriteString(fi.name);
                output.WriteVInt(fi.number);
                byte bits = 0x0;
                if (fi.HasTermVectors())
                    bits |= STORE_TERMVECTOR;
                if (fi.OmitsNorms())
                    bits |= OMIT_NORMS;
                if (fi.HasPayloads())
                    bits |= STORE_PAYLOADS;
                if (fi.IsSoftDeletesField())
                    bits |= SOFT_DELETES_FIELD;
                if (fi.IsParentField())
                    bits |= PARENT_FIELD_FIELD;
                output.WriteByte(bits);
                output.WriteByte(IndexOptionsByte(fi.GetIndexOptions()));
                // pack the DV type and hasNorms in one byte
                output.WriteByte(DocValuesByte(fi.GetDocValuesType()));
                output.WriteByte(DocValuesSkipIndexByte(fi.DocValuesSkipIndexType()));
                output.WriteLong(fi.GetDocValuesGen());
                output.WriteMapOfStrings(fi.Attributes());
                output.WriteVInt(fi.GetPointDimensionCount());
                if (fi.GetPointDimensionCount() != 0)
                {
                    output.WriteVInt(fi.GetPointIndexDimensionCount());
                    output.WriteVInt(fi.GetPointNumBytes());
                }

                output.WriteVInt(fi.GetVectorDimension());
                output.WriteByte((byte)(fi.GetVectorEncoding().Ordinal()));
                output.WriteByte(DistFuncToOrd(fi.GetVectorSimilarityFunction()));
            }

            CodecUtil.WriteFooter(output);
        }
    }

    /// <summary>
    /// Extension of field infos
    /// </summary>
    internal static readonly string EXTENSION = "fnm";
    // Codec header
    internal static readonly string CODEC_NAME = "Lucene94FieldInfos";
    internal static readonly int FORMAT_START = 0;
    // this doesn't actually change the file format but uses up one more bit an existing bit pattern
    internal static readonly int FORMAT_PARENT_FIELD = 1;
    internal static readonly int FORMAT_DOCVALUE_SKIPPER = 2;
    internal static readonly int FORMAT_CURRENT = FORMAT_DOCVALUE_SKIPPER;
    // Field flags
    internal static readonly byte STORE_TERMVECTOR = 0x1;
    internal static readonly byte OMIT_NORMS = 0x2;
    internal static readonly byte STORE_PAYLOADS = 0x4;
    internal static readonly byte SOFT_DELETES_FIELD = 0x8;
    internal static readonly byte PARENT_FIELD_FIELD = 0x10;
    internal static readonly byte DOCVALUES_SKIPPER = 0x20;
}