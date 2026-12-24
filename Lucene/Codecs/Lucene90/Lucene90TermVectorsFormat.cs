using Lucene.Codecs.Compressing;
using Lucene.Codecs.Lucene90.Compressing;

namespace Lucene.Codecs.Lucene90;

/// <summary>
/// <para>
/// Lucene 9.0 <see cref="Lucene.Codecs.TermVectorsFormat">term vectors format</see>.
/// </para>
/// <para>
/// Very similarly to <see cref="Lucene90StoredFieldsFormat"/>, this format is based on compressed
/// chunks of data, with document-level granularity so that a document can never span across distinct
/// chunks. Moreover, data is made as compact as possible:
/// </para>
/// <list type="bullet">
/// <item><description>textual data is compressed using the very light, <see href="http://code.google.com/p/lz4/">LZ4</see> compression algorithm,</description></item>
/// <item><description>binary data is written using fixed-size blocks of <see cref="Lucene.Util.Packed.PackedInts">packed ints</see>.</description></item>
/// </list>
/// <para>
/// Term vectors are stored using two files
/// </para>
/// <list type="bullet">
/// <item><description>a data file where terms, frequencies, positions, offsets and payloads are stored,</description></item>
/// <item><description>an index file, loaded into memory, used to locate specific documents in the data file.</description></item>
/// </list>
/// <para>
/// Looking up term vectors for any document requires at most 1 disk seek.
/// </para>
/// <para>
/// <b>File formats</b>
/// </para>
/// <list type="number">
/// <item><description>A vector metadata file (extension <c>.tvm</c>).
///       <list type="bullet">
/// <item><description>VectorMeta (.tvm) --&gt; &lt;Header&gt;, PackedIntsVersion, ChunkSize,
///             ChunkIndexMetadata, ChunkCount, DirtyChunkCount, DirtyDocsCount, Footer</description></item>
/// <item><description>Header --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteIndexHeader">IndexHeader</see></description></item>
/// <item><description>PackedIntsVersion, ChunkSize --&gt; <see cref="Lucene.Store.DataOutput.WriteVInt">VInt</see></description></item>
/// <item><description>ChunkCount, DirtyChunkCount, DirtyDocsCount --&gt; <see cref="Lucene.Store.DataOutput.WriteVLong">VLong</see></description></item>
/// <item><description>ChunkIndexMetadata --&gt; <see cref="FieldsIndexWriter"/></description></item>
/// <item><description>Footer --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteFooter">CodecFooter</see></description></item>
/// </list>
/// <para>
///        Notes:
/// </para>
/// <list type="bullet">
/// <item><description>PackedIntsVersion is <see cref="Lucene.Util.Packed.PackedInts.VERSION_CURRENT"/>.</description></item>
/// <item><description>ChunkSize is the number of bytes of terms to accumulate before flushing.</description></item>
/// <item><description>ChunkCount is not known in advance and is the number of chunks necessary to store all
///             document of the segment.</description></item>
/// <item><description>DirtyChunkCount is the number of prematurely flushed chunks in the .tvd file.</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// <item><description>A vector data file (extension <c>.tvd</c>). This file stores terms, frequencies,
///       positions, offsets and payloads for every document. Upon writing a new segment, it
///       accumulates data into memory until the buffer used to store terms and payloads grows beyond
///       4KB. Then it flushes all metadata, terms and positions to disk using <see href="http://code.google.com/p/lz4/">LZ4</see> compression for terms and payloads and <see cref="Lucene.Util.Packed.BlockPackedWriter">blocks of packed ints</see> for positions.
///        Here is a more detailed description of the field data file format:
///
/// <list type="bullet">
/// <item><description>VectorData (.tvd) --&gt; &lt;Header&gt;, &lt;Chunk&gt;^ChunkCount, Footer</description></item>
/// <item><description>Header --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteIndexHeader">IndexHeader</see></description></item>
/// <item><description>Chunk --&gt; DocBase, ChunkDocs, &lt; NumFields &gt;, &lt; FieldNums &gt;, &lt;
///             FieldNumOffs &gt;, &lt; Flags &gt;, &lt; NumTerms &gt;, &lt; TermLengths &gt;, &lt;
///             TermFreqs &gt;, &lt; Positions &gt;, &lt; StartOffsets &gt;, &lt; Lengths &gt;, &lt;
///             PayloadLengths &gt;, &lt; TermAndPayloads &gt;</description></item>
/// <item><description>NumFields --&gt; DocNumFields^ChunkDocs</description></item>
/// <item><description>FieldNums --&gt; FieldNumDelta^TotalDistincFields</description></item>
/// <item><description>Flags --&gt; Bit &lt; FieldFlags &gt;</description></item>
/// <item><description>FieldFlags --&gt; if Bit==1: Flag^TotalDistinctFields else
///             Flag^TotalFields</description></item>
/// <item><description>NumTerms --&gt; FieldNumTerms^TotalFields</description></item>
/// <item><description>TermLengths --&gt; PrefixLength^TotalTerms
///             SuffixLength^TotalTerms</description></item>
/// <item><description>TermFreqs --&gt; TermFreqMinus1^TotalTerms</description></item>
/// <item><description>Positions --&gt; PositionDelta^TotalPositions</description></item>
/// <item><description>StartOffsets --&gt; (AvgCharsPerTerm^TotalDistinctFields)
///             StartOffsetDelta^TotalOffsets</description></item>
/// <item><description>Lengths --&gt; LengthMinusTermLength^TotalOffsets</description></item>
/// <item><description>PayloadLengths --&gt; PayloadLength^TotalPayloads</description></item>
/// <item><description>TermAndPayloads --&gt; LZ4-compressed representation of &lt; FieldTermsAndPayLoads
///             &gt;^TotalFields</description></item>
/// <item><description>FieldTermsAndPayLoads --&gt; Terms (Payloads)</description></item>
/// <item><description>DocBase, ChunkDocs, DocNumFields (with ChunkDocs==1) --&gt; <see cref="Lucene.Store.DataOutput.WriteVInt">VInt</see></description></item>
/// <item><description>AvgCharsPerTerm --&gt; <see cref="Lucene.Store.DataOutput.WriteInt">Int</see></description></item>
/// <item><description>DocNumFields (with ChunkDocs&gt;=1), FieldNumOffs --&gt; <see cref="Lucene.Util.Packed.PackedInts"/> array</description></item>
/// <item><description>FieldNumTerms, PrefixLength, SuffixLength, TermFreqMinus1, PositionDelta,
///             StartOffsetDelta, LengthMinusTermLength, PayloadLength --&gt; <see cref="Lucene.Util.Packed.BlockPackedWriter">blocks of 64 packed ints</see></description></item>
/// <item><description>Footer --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteFooter">CodecFooter</see></description></item>
/// </list>
/// <para>
///        Notes:
/// </para>
/// <list type="bullet">
/// <item><description>DocBase is the ID of the first doc of the chunk.</description></item>
/// <item><description>ChunkDocs is the number of documents in the chunk.</description></item>
/// <item><description>DocNumFields is the number of fields for each doc.</description></item>
/// <item><description>FieldNums is a delta-encoded list of the sorted unique field numbers present in the
///             chunk.</description></item>
/// <item><description>FieldNumOffs is the array of FieldNumOff; array size is the total number of fields in
///             the chunk.</description></item>
/// <item><description>FieldNumOff is the offset of the field number in FieldNums.</description></item>
/// <item><description>TotalFields is the total number of fields (sum of the values of NumFields).</description></item>
/// <item><description>Bit in Flags is a single bit which when true means that fields have the same options
///             for every document in the chunk.</description></item>
/// <item><description>Flag: a 3-bits int where:
///             <list type="bullet">
/// <item><description>the first bit means that the field has positions</description></item>
/// <item><description>the second bit means that the field has offsets</description></item>
/// <item><description>the third bit means that the field has payloads</description></item>
/// </list>
/// <para>
/// </para></description></item>
/// <item><description>FieldNumTerms is the number of terms for each field.</description></item>
/// <item><description>TotalTerms is the total number of terms (sum of NumTerms).</description></item>
/// <item><description>PrefixLength is 0 for the first term of a field, the common prefix with the previous
///             term otherwise.</description></item>
/// <item><description>SuffixLength is the length of the term minus PrefixLength for every term using.</description></item>
/// <item><description>TermFreqMinus1 is (frequency - 1) for each term.</description></item>
/// <item><description>TotalPositions is the sum of frequencies of terms of all fields that have positions.</description></item>
/// <item><description>PositionDelta is the absolute position for the first position of a term, and the
///             difference with the previous positions for following positions.</description></item>
/// <item><description>TotalOffsets is the sum of frequencies of terms of all fields that have offsets.</description></item>
/// <item><description>AvgCharsPerTerm is the average number of chars per term, encoded as a float on 4
///             bytes. They are not present if no field has both positions and offsets enabled.</description></item>
/// <item><description>StartOffsetDelta is the (startOffset - previousStartOffset - AvgCharsPerTerm *
///             PositionDelta). previousStartOffset is 0 for the first offset and AvgCharsPerTerm is
///             0 if the field has no positions.</description></item>
/// <item><description>LengthMinusTermLength is (endOffset - startOffset - termLength).</description></item>
/// <item><description>TotalPayloads is the sum of frequencies of terms of all fields that have payloads.</description></item>
/// <item><description>PayloadLength is the payload length encoded.</description></item>
/// <item><description>Terms is term bytes.</description></item>
/// <item><description>Payloads is payload bytes (if the field has payloads).</description></item>
/// </list></description></item>
/// <item><description>An index file (extension <c>.tvx</c>).
///
/// <list type="bullet">
/// <item><description>VectorIndex (.tvx) --&gt; &lt;Header&gt;, &lt;ChunkIndex&gt;, Footer</description></item>
/// <item><description>Header --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteIndexHeader">IndexHeader</see></description></item>
/// <item><description>ChunkIndex --&gt; <see cref="FieldsIndexWriter"/></description></item>
/// <item><description>Footer --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteFooter">CodecFooter</see></description></item>
/// </list>
/// <para>
/// </para></description></item>
/// </list>
///
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class Lucene90TermVectorsFormat : Lucene90CompressingTermVectorsFormat
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene90TermVectorsFormat() : base("Lucene90TermVectorsData", "", CompressionMode.FAST, 1 << 12, 128, 10)
    {
    }
}
