using Lucene.Codecs.Hnsw;
using Lucene.Index;

namespace Lucene.Codecs.Lucene99;

/// <summary>
/// <para>
/// Lucene 9.9 flat vector format, which encodes numeric vector values
///
/// <para><b>.vec (vector data) file</b></para>
/// </para>
/// <para>
/// For each field:
/// </para>
/// <list type="bullet">
/// <item><description>Vector data ordered by field, document ordinal, and vector dimension. When the
///       vectorEncoding is BYTE, each sample is stored as a single byte. When it is FLOAT32, each
///       sample is stored as an IEEE float in little-endian byte order.</description></item>
/// <item><description>DocIds encoded by <c>Lucene.Codecs.Lucene90.IndexedDISI.WriteBitSet(DocIdSetIterator, IndexOutput, byte)</c>,
///       note that only in sparse case</description></item>
/// <item><description>OrdToDoc was encoded by <c>Lucene.Util.Packed.DirectMonotonicWriter</c>, note
///       that only in sparse case</description></item>
/// </list>
/// <para>
/// <para><b>.vemf (vector metadata) file</b></para>
/// </para>
/// <para>
/// For each field:
/// </para>
/// <list type="bullet">
/// <item><description><b>[int32]</b> field number</description></item>
/// <item><description><b>[int32]</b> vector similarity function ordinal</description></item>
/// <item><description><b>[vlong]</b> offset to this field's vectors in the .vec file</description></item>
/// <item><description><b>[vlong]</b> length of this field's vectors, in bytes</description></item>
/// <item><description><b>[vint]</b> dimension of this field's vectors</description></item>
/// <item><description><b>[int]</b> the number of documents having values for this field</description></item>
/// <item><description><b>[int8]</b> if equals to -2, empty - no vector values. If equals to -1, dense – all
///       documents have values for a field. If equals to 0, sparse – some documents missing values.</description></item>
/// <item><description>DocIds were encoded by <c>Lucene.Codecs.Lucene90.IndexedDISI.WriteBitSet(DocIdSetIterator, IndexOutput, byte)</c></description></item>
/// <item><description>OrdToDoc was encoded by <c>Lucene.Util.Packed.DirectMonotonicWriter</c>, note
///       that only in sparse case</description></item>
/// </list>
/// <para>
/// NOTE: this format aligns the vector data of each field in the <c>.vec</c> file to 4096
/// bytes, for every encoding. A vector whose size divides 4096 bytes or is a multiple of it (e.g.
/// 1024-dim float32) then never straddles a page boundary, so reading one vector, as rescoring does,
/// touches no extra page. 4096 is also a multiple of 64 bytes, the alignment that Arm Neoverse
/// machines need to read vectors without overhead. If the vector size is not a multiple of 64 bytes,
/// most vectors in the file are not aligned to 64 bytes, and searching them may be slower on these
/// machines.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class Lucene99FlatVectorsFormat : FlatVectorsFormat
{
    internal static readonly string FormatName = "Lucene99FlatVectorsFormat";
    internal static readonly string MetaCodecName = "Lucene99FlatVectorsFormatMeta";
    internal static readonly string VectorDataCodecName = "Lucene99FlatVectorsFormatData";
    internal static readonly string MetaExtension = "vemf";
    internal static readonly string VectorDataExtension = "vec";
    public static readonly int VersionStart = 0;
    public static readonly int VersionCurrent = VersionStart;
    internal static readonly int DirectMonotonicBlockShift = 16;
    private readonly IFlatVectorsScorer vectorsScorer;
    /// <summary>
    /// Constructs a format
    /// </summary>
    public Lucene99FlatVectorsFormat(IFlatVectorsScorer vectorsScorer) : base(FormatName)
    {
        this.vectorsScorer = vectorsScorer;
    }

    public override FlatVectorsWriter GetFieldsWriter(SegmentWriteState state)
    {
        return new Lucene99FlatVectorsWriter(state, vectorsScorer);
    }

    public override FlatVectorsReader GetFieldsReader(SegmentReadState state)
    {
        return new Lucene99FlatVectorsReader(state, vectorsScorer);
    }

    public override string ToString()
    {
        return "Lucene99FlatVectorsFormat(" + "vectorsScorer=" + vectorsScorer + ')';
    }
}
