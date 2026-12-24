using Lucene.Index;
using Lucene.Store;

namespace Lucene.Codecs.Lucene94;

/// <summary>
/// <para>
/// Lucene 9.0 Field Infos format.
/// </para>
/// <para>
/// Field names are stored in the field info file, with suffix <c>.fnm</c>.
/// </para>
/// <para>
/// FieldInfos (.fnm) --&gt; Header,FieldsCount, &lt;FieldName,FieldNumber,
/// FieldBits,DocValuesBits,DocValuesGen,Attributes,DimensionCount,DimensionNumBytes&gt;
/// ^FieldsCount,Footer
/// </para>
/// <para>
/// Data types:
/// </para>
/// <list type="bullet">
/// <item><description>Header --&gt; <see cref="Lucene.Codecs.CodecUtil.CheckIndexHeader">IndexHeader</see></description></item>
/// <item><description>FieldsCount --&gt; VInt</description></item>
/// <item><description>FieldName --&gt; String</description></item>
/// <item><description>FieldBits, IndexOptions, DocValuesBits --&gt; Byte</description></item>
/// <item><description>FieldNumber, DimensionCount, DimensionNumBytes --&gt; VInt</description></item>
/// <item><description>Attributes --&gt; Map&lt;String,String&gt;</description></item>
/// <item><description>DocValuesGen --&gt; Int64</description></item>
/// <item><description>Footer --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteFooter">CodecFooter</see></description></item>
/// </list>
/// <para>
/// Field Descriptions:
/// </para>
/// <list type="bullet">
/// <item><description>FieldsCount: the number of fields in this file.</description></item>
/// <item><description>FieldName: name of the field as a UTF-8 String.</description></item>
/// <item><description>FieldNumber: the field's number. Note that unlike previous versions of Lucene, the fields
///       are not numbered implicitly by their order in the file, instead explicitly.</description></item>
/// <item><description>FieldBits: a byte containing field options.
///       <list type="bullet">
/// <item><description>The low order bit (0x1) is one for fields that have term vectors stored, and zero for
///             fields without term vectors.</description></item>
/// <item><description>If the second lowest order-bit is set (0x2), norms are omitted for the indexed field.</description></item>
/// <item><description>If the third lowest-order bit is set (0x4), payloads are stored for the indexed
///             field.</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// <item><description>IndexOptions: a byte containing index options.
///
/// <list type="bullet">
/// <item><description>0: not indexed</description></item>
/// <item><description>1: indexed as DOCS_ONLY</description></item>
/// <item><description>2: indexed as DOCS_AND_FREQS</description></item>
/// <item><description>3: indexed as DOCS_AND_FREQS_AND_POSITIONS</description></item>
/// <item><description>4: indexed as DOCS_AND_FREQS_AND_POSITIONS_AND_OFFSETS</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// <item><description>DocValuesBits: a byte containing per-document value types. The type recorded as two
///       four-bit integers, with the high-order bits representing <c>norms</c> options, and
///       the low-order bits representing <c>DocValues</c> options. Each four-bit integer can be
///       decoded as such:
///
/// <list type="bullet">
/// <item><description>0: no DocValues for this field.</description></item>
/// <item><description>1: NumericDocValues. (<c>DocValuesType.NUMERIC</c>)</description></item>
/// <item><description>2: BinaryDocValues. (<c>DocValuesType#BINARY</c>)</description></item>
/// <item><description>3: SortedDocValues. (<c>DocValuesType#SORTED</c>)</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// <item><description>DocValuesGen is the generation count of the field's DocValues. If this is -1, there are no
///       DocValues updates to that field. Anything above zero means there are updates stored by
///       <see cref="Lucene.Codecs.DocValuesFormat"/>.</description></item>
/// <item><description>Attributes: a key-value map of codec-private attributes.</description></item>
/// <item><description>PointDimensionCount, PointNumBytes: these are non-zero only if the field is indexed as
///       points, e.g. using <c>Lucene.Documents.LongPoint</c></description></item>
/// <item><description>VectorDimension: it is non-zero if the field is indexed as vectors.</description></item>
/// <item><description>VectorEncoding: a byte containing the encoding of vector values:
///
/// <list type="bullet">
/// <item><description>0: BYTE. Samples are stored as signed bytes</description></item>
/// <item><description>1: FLOAT32. Samples are stored in IEEE 32-bit floating point format.</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// <item><description>VectorSimilarityFunction: a byte containing distance function used for similarity
///       calculation.
///
/// <list type="bullet">
/// <item><description>0: EUCLIDEAN distance. (<c>VectorSimilarityFunction.EUCLIDEAN</c>)</description></item>
/// <item><description>1: DOT_PRODUCT similarity. (<c>VectorSimilarityFunction.DOT_PRODUCT</c>)</description></item>
/// <item><description>2: COSINE similarity. (<c>VectorSimilarityFunction.COSINE</c>)</description></item>
/// <item><description>3: MAXIMUM_INNER_PRODUCT similarity. (<c>VectorSimilarityFunction.MAXIMUM_INNER_PRODUCT</c>)</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// </list>
///
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class Lucene94FieldInfosFormat : FieldInfosFormat
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene94FieldInfosFormat()
    {
    }

    public override FieldInfos Read(Directory directory, SegmentInfo segmentInfo, string segmentSuffix, IOContext context)
    {
        string fileName = IndexFileNames.SegmentFileName(segmentInfo.name, segmentSuffix, EXTENSION);
        using (ChecksumIndexInput input = directory.OpenChecksumInput(fileName))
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
                        throw new CorruptIndexException("invalid field number for field: " + name + ", fieldNumber=" + fieldNumber, input);
                    }

                    byte bits = input.ReadByte();
                    bool storeTermVector = (bits & STORE_TERMVECTOR) != 0;
                    bool omitNorms = (bits & OMIT_NORMS) != 0;
                    bool storePayloads = (bits & STORE_PAYLOADS) != 0;
                    bool isSoftDeletesField = (bits & SOFT_DELETES_FIELD) != 0;
                    bool isParentField = format >= FORMAT_PARENT_FIELD ? (bits & PARENT_FIELD_FIELD) != 0 : false;
                    if ((bits & 0xC0) != 0)
                    {
                        throw new CorruptIndexException("unused bits are set \"" + Convert.ToString(bits, 2) + "\"", input);
                    }

                    if (format < FORMAT_PARENT_FIELD && (bits & 0xF0) != 0)
                    {
                        throw new CorruptIndexException("parent field bit is set but shouldn't \"" + Convert.ToString(bits, 2) + "\"", input);
                    }

                    if (format < FORMAT_DOCVALUE_SKIPPER && (bits & DOCVALUES_SKIPPER) != 0)
                    {
                        throw new CorruptIndexException("doc values skipper bit is set but shouldn't \"" + Convert.ToString(bits, 2) + "\"", input);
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
                    if (Objects.Equals(attributes, lastAttributes))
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
                        throw new CorruptIndexException("invalid fieldinfo for field: " + name + ", fieldNumber=" + fieldNumber, input, e);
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

    /// <summary>
    /// Sole constructor.
    /// </summary>
    static Lucene94FieldInfosFormat()
    {
        // We "mirror" DocValues enum values with the constants below; let's try to ensure if we add a
        // new DocValuesType while this format is
        // still used for writing, we remember to fix this encoding:
        if (Asserts.Enabled && !(Enum.GetValues<DocValuesType>().Length == 6))
            throw new InvalidOperationException("DocValuesType.Values().length==6"); ;
        // still used for writing, we remember to fix this encoding:
        if (Asserts.Enabled && !(Enum.GetValues<IndexOptions>().Length == 6))
            throw new InvalidOperationException("IndexOptions.Values().length==6");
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
                throw new CorruptIndexException("invalid docvalues byte: " + b, input);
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
                throw new CorruptIndexException("invalid docvaluesskipindex byte: " + b, input);
        }
    }

    private static VectorEncoding GetVectorEncoding(IndexInput input, byte b)
    {
        VectorEncoding[] values = Enum.GetValues<VectorEncoding>();
        if (b < 0 || b >= values.Length)
        {
            throw new CorruptIndexException("invalid vector encoding: " + b, input);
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
            throw new CorruptIndexException("invalid distance function: " + b, input, e);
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
                return (byte)i;
            }
        }

        throw new ArgumentException("invalid distance function: " + func);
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
            case IndexOptions.DOCS_AND_CUSTOM_FREQS:
                return 5;
            default:
                // BUG:
                throw new InvalidOperationException("unhandled IndexOptions: " + indexOptions);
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
                throw new CorruptIndexException("invalid IndexOptions byte: " + b, input);
        }
    }

    public override void Write(Directory directory, SegmentInfo segmentInfo, string segmentSuffix, FieldInfos infos, IOContext context)
    {
        string fileName = IndexFileNames.SegmentFileName(segmentInfo.name, segmentSuffix, EXTENSION);
        using (IndexOutput output = directory.CreateOutput(fileName, context))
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
                output.WriteByte((byte)fi.GetVectorEncoding().Ordinal());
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
