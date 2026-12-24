using Lucene.Index;

namespace Lucene.Codecs.Lucene90;

/// <summary>
/// <para>
/// Lucene 9.0 Score normalization format.
/// </para>
/// <para>
/// Encodes normalization values by encoding each value with the minimum number of bytes needed to
/// represent the range (which can be zero).
/// </para>
/// <para>
/// Files:
/// </para>
/// <list type="number">
/// <item><description><c>.nvd</c>: Norms data</description></item>
/// <item><description><c>.nvm</c>: Norms metadata</description></item>
/// </list>
/// <list type="number">
/// <item><description>The Norms metadata or .nvm file.
///        For each norms field, this stores metadata, such as the offset into the Norms data
///       (.nvd)
///        Norms metadata (.dvm) --&gt; Header,&lt;Entry&gt;^NumFields,Footer
///       <list type="bullet">
/// <item><description>Header --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteIndexHeader">IndexHeader</see></description></item>
/// <item><description>Entry --&gt; FieldNumber, DocsWithFieldAddress, DocsWithFieldLength,
///             NumDocsWithField, BytesPerNorm, NormsAddress</description></item>
/// <item><description>FieldNumber --&gt; <see cref="Lucene.Store.DataOutput.WriteInt">Int32</see></description></item>
/// <item><description>DocsWithFieldAddress --&gt; <see cref="Lucene.Store.DataOutput.WriteLong">Int64</see></description></item>
/// <item><description>DocsWithFieldLength --&gt; <see cref="Lucene.Store.DataOutput.WriteLong">Int64</see></description></item>
/// <item><description>NumDocsWithField --&gt; <see cref="Lucene.Store.DataOutput.WriteInt">Int32</see></description></item>
/// <item><description>BytesPerNorm --&gt; <see cref="Lucene.Store.DataOutput.WriteByte">byte</see></description></item>
/// <item><description>NormsAddress --&gt; <see cref="Lucene.Store.DataOutput.WriteLong">Int64</see></description></item>
/// <item><description>Footer --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteFooter">CodecFooter</see></description></item>
/// </list>
/// <para>
///        FieldNumber of -1 indicates the end of metadata.
///        NormsAddress is the pointer to the start of the data in the norms data (.nvd), or the
///       singleton value when BytesPerValue = 0. If BytesPerValue is different from 0 then there are
///       NumDocsWithField values to read at that offset.
///        DocsWithFieldAddress is the pointer to the start of the bit set containing documents
///       that have a norm in the norms data (.nvd), or -2 if no documents have a norm value, or -1
///       if all documents have a norm value.
///        DocsWithFieldLength is the number of bytes used to encode the set of documents that have
///       a norm.</para></description></item>
/// <item><description>The Norms data or .nvd file.
///        For each Norms field, this stores the actual per-document data (the heavy-lifting)
///        Norms data (.nvd) --&gt; Header,&lt; Data &gt;^NumFields,Footer
///
/// <list type="bullet">
/// <item><description>Header --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteIndexHeader">IndexHeader</see></description></item>
/// <item><description>DocsWithFieldData --&gt; Bit set of MaxDoc bits</description></item>
/// <item><description>NormsData --&gt; <see cref="Lucene.Store.DataOutput.WriteByte(byte)">byte</see>^NumDocsWithField *
///             BytesPerValue</description></item>
/// <item><description>Footer --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteFooter">CodecFooter</see></description></item>
/// </list>
/// <para>
/// </para></description></item>
/// </list>
///
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class Lucene90NormsFormat : NormsFormat
{
    /// <summary>
    /// Sole Constructor
    /// </summary>
    public Lucene90NormsFormat()
    {
    }

    public override NormsConsumer NormsConsumer(SegmentWriteState state)
    {
        return new Lucene90NormsConsumer(state, DATA_CODEC, DATA_EXTENSION, METADATA_CODEC, METADATA_EXTENSION);
    }

    public override NormsProducer NormsProducer(SegmentReadState state)
    {
        return new Lucene90NormsProducer(state, DATA_CODEC, DATA_EXTENSION, METADATA_CODEC, METADATA_EXTENSION);
    }

    private static readonly string DATA_CODEC = "Lucene90NormsData";
    private static readonly string DATA_EXTENSION = "nvd";
    private static readonly string METADATA_CODEC = "Lucene90NormsMetadata";
    private static readonly string METADATA_EXTENSION = "nvm";
    internal static readonly int VERSION_START = 0;
    internal static readonly int VERSION_CURRENT = VERSION_START;
}
