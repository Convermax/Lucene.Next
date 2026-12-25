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
/// <item><description>2: indexed as DocsAndFreqs</description></item>
/// <item><description>3: indexed as DocsAndFreqsAndPositions</description></item>
/// <item><description>4: indexed as DocsAndFreqsAndPositionsAndOffsets</description></item>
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
/// <item><description>1: DotProduct similarity. (<c>VectorSimilarityFunction.DotProduct</c>)</description></item>
/// <item><description>2: COSINE similarity. (<c>VectorSimilarityFunction.COSINE</c>)</description></item>
/// <item><description>3: MaximumInnerProduct similarity. (<c>VectorSimilarityFunction.MaximumInnerProduct</c>)</description></item>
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
        string fileName = IndexFileNames.SegmentFileName(segmentInfo.name, segmentSuffix, Extension);
        using (ChecksumIndexInput input = directory.OpenChecksumInput(fileName))
        {
            Exception priorE = null;
            FieldInfo[] infos = null;
            try
            {
                int format = CodecUtil.CheckIndexHeader(input, Lucene94FieldInfosFormat.CodecName, Lucene94FieldInfosFormat.FormatStart, Lucene94FieldInfosFormat.FormatCurrent, segmentInfo.GetId(), segmentSuffix);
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
                    bool storeTermVector = (bits & StoreTermvector) != 0;
                    bool omitNorms = (bits & OmitNorms) != 0;
                    bool storePayloads = (bits & StorePayloads) != 0;
                    bool isSoftDeletesField = (bits & SoftDeletesField) != 0;
                    bool isParentField = format >= FormatParentField ? (bits & ParentFieldField) != 0 : false;
                    if ((bits & 0xC0) != 0)
                    {
                        throw new CorruptIndexException("unused bits are set \"" + Convert.ToString(bits, 2) + "\"", input);
                    }

                    if (format < FormatParentField && (bits & 0xF0) != 0)
                    {
                        throw new CorruptIndexException("parent field bit is set but shouldn't \"" + Convert.ToString(bits, 2) + "\"", input);
                    }

                    if (format < FormatDocvalueSkipper && (bits & DocvaluesSkipper) != 0)
                    {
                        throw new CorruptIndexException("doc values skipper bit is set but shouldn't \"" + Convert.ToString(bits, 2) + "\"", input);
                    }

                    IndexOptions indexOptions = GetIndexOptions(input, input.ReadByte());
                    // DV Types are packed in one byte
                    DocValuesType docValuesType = GetDocValuesType(input, input.ReadByte());
                    DocValuesSkipIndexType docValuesSkipIndex;
                    if (format >= FormatDocvalueSkipper)
                    {
                        docValuesSkipIndex = GetDocValuesSkipIndexType(input, input.ReadByte());
                    }
                    else
                    {
                        docValuesSkipIndex = DocValuesSkipIndexType.None;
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
            case DocValuesType.None:
                return 0;
            case DocValuesType.Numeric:
                return 1;
            case DocValuesType.Binary:
                return 2;
            case DocValuesType.Sorted:
                return 3;
            case DocValuesType.SortedSet:
                return 4;
            case DocValuesType.SortedNumeric:
                return 5;
            default:
                // BUG
                throw new InvalidOperationException("unhandled DocValuesType: " + type.Name());
        }
    }

    private static byte DocValuesSkipIndexByte(DocValuesSkipIndexType type)
    {
        switch (type)
        {
            case DocValuesSkipIndexType.None:
                return 0;
            case DocValuesSkipIndexType.Range:
                return 1;
            default:
                // BUG
                throw new InvalidOperationException("unhandled DocValuesSkipIndexType: " + type.Name());
        }
    }

    private static DocValuesType GetDocValuesType(IndexInput input, byte b)
    {
        switch (b)
        {
            case 0:
                return DocValuesType.None;
            case 1:
                return DocValuesType.Numeric;
            case 2:
                return DocValuesType.Binary;
            case 3:
                return DocValuesType.Sorted;
            case 4:
                return DocValuesType.SortedSet;
            case 5:
                return DocValuesType.SortedNumeric;
            default:
                throw new CorruptIndexException("invalid docvalues byte: " + b, input);
        }
    }

    private static DocValuesSkipIndexType GetDocValuesSkipIndexType(IndexInput input, byte b)
    {
        switch (b)
        {
            case 0:
                return DocValuesSkipIndexType.None;
            case 1:
                return DocValuesSkipIndexType.Range;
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
    internal static readonly IList<VectorSimilarityFunction> SimilarityFunctions = ListUtils.Of(VectorSimilarityFunction.Euclidean, VectorSimilarityFunction.DotProduct, VectorSimilarityFunction.Cosine, VectorSimilarityFunction.MaximumInnerProduct);
    internal static VectorSimilarityFunction DistOrdToFunc(byte i)
    {
        if (i < 0 || i >= SimilarityFunctions.Count)
        {
            throw new ArgumentException("invalid distance function: " + i);
        }

        return SimilarityFunctions[i];
    }

    internal static byte DistFuncToOrd(VectorSimilarityFunction func)
    {
        for (int i = 0; i < SimilarityFunctions.Count; i++)
        {
            if (SimilarityFunctions[i].Equals(func))
            {
                return (byte)i;
            }
        }

        throw new ArgumentException("invalid distance function: " + func.Name());
    }

    private static byte IndexOptionsByte(IndexOptions indexOptions)
    {
        switch (indexOptions)
        {
            case IndexOptions.None:
                return 0;
            case IndexOptions.Docs:
                return 1;
            case IndexOptions.DocsAndFreqs:
                return 2;
            case IndexOptions.DocsAndFreqsAndPositions:
                return 3;
            case IndexOptions.DocsAndFreqsAndPositionsAndOffsets:
                return 4;
            case IndexOptions.DocsAndCustomFreqs:
                return 5;
            default:
                // BUG:
                throw new InvalidOperationException("unhandled IndexOptions: " + indexOptions.Name());
        }
    }

    private static IndexOptions GetIndexOptions(IndexInput input, byte b)
    {
        switch (b)
        {
            case 0:
                return IndexOptions.None;
            case 1:
                return IndexOptions.Docs;
            case 2:
                return IndexOptions.DocsAndFreqs;
            case 3:
                return IndexOptions.DocsAndFreqsAndPositions;
            case 4:
                return IndexOptions.DocsAndFreqsAndPositionsAndOffsets;
            case 5:
                return IndexOptions.DocsAndCustomFreqs;
            default:
                // BUG
                throw new CorruptIndexException("invalid IndexOptions byte: " + b, input);
        }
    }

    public override void Write(Directory directory, SegmentInfo segmentInfo, string segmentSuffix, FieldInfos infos, IOContext context)
    {
        string fileName = IndexFileNames.SegmentFileName(segmentInfo.name, segmentSuffix, Extension);
        using (IndexOutput output = directory.CreateOutput(fileName, context))
        {
            CodecUtil.WriteIndexHeader(output, Lucene94FieldInfosFormat.CodecName, Lucene94FieldInfosFormat.FormatCurrent, segmentInfo.GetId(), segmentSuffix);
            output.WriteVInt(infos.Size());
            foreach (FieldInfo fi in infos)
            {
                fi.CheckConsistency();
                output.WriteString(fi.name);
                output.WriteVInt(fi.number);
                byte bits = 0x0;
                if (fi.HasTermVectors())
                    bits |= StoreTermvector;
                if (fi.OmitsNorms())
                    bits |= OmitNorms;
                if (fi.HasPayloads())
                    bits |= StorePayloads;
                if (fi.IsSoftDeletesField())
                    bits |= SoftDeletesField;
                if (fi.IsParentField())
                    bits |= ParentFieldField;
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
    internal static readonly string Extension = "fnm";
    // Codec header
    internal static readonly string CodecName = "Lucene94FieldInfos";
    internal static readonly int FormatStart = 0;
    // this doesn't actually change the file format but uses up one more bit an existing bit pattern
    internal static readonly int FormatParentField = 1;
    internal static readonly int FormatDocvalueSkipper = 2;
    internal static readonly int FormatCurrent = FormatDocvalueSkipper;
    // Field flags
    internal static readonly byte StoreTermvector = 0x1;
    internal static readonly byte OmitNorms = 0x2;
    internal static readonly byte StorePayloads = 0x4;
    internal static readonly byte SoftDeletesField = 0x8;
    internal static readonly byte ParentFieldField = 0x10;
    internal static readonly byte DocvaluesSkipper = 0x20;
}
