namespace Lucene.Codecs;

/// <summary>
/// <para>
/// A codec that forwards all its method calls to another codec.
/// </para>
/// <para>
/// Extend this class when you need to reuse the functionality of an existing codec. For example,
/// if you want to build a codec that redefines LuceneMN's <see cref="LiveDocsFormat"/>:
/// </para>
/// <code>
///   public final class CustomCodec extends FilterCodec {
///
///     public CustomCodec() {
///       super("CustomCodec", new LuceneMNCodec());
///     }
///
///     public LiveDocsFormat liveDocsFormat() {
///       return new CustomLiveDocsFormat();
///     }
///
///   }
/// </code>
/// <para>
/// <i>Please note:</i> Don't call <see cref="Codec.ForName"/> from the no-arg constructor of your own
/// codec. When the SPI framework loads your own Codec as SPI component, SPI has not yet fully
/// initialized! If you want to extend another Codec, instantiate it directly by calling its
/// constructor.
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public abstract class FilterCodec : Codec
{
    /// <summary>
    /// The codec to filter.
    /// </summary>
    protected readonly Codec @delegate;
    /// <summary>
    /// Sole constructor. When subclassing this codec, create a no-arg ctor and pass the delegate codec
    /// and a unique name to this ctor.
    /// </summary>
    protected FilterCodec(string name, Codec @delegate) : base(name)
    {
        this.@delegate = @delegate;
    }

    public override DocValuesFormat DocValuesFormat()
    {
        return @delegate.DocValuesFormat();
    }

    public override FieldInfosFormat FieldInfosFormat()
    {
        return @delegate.FieldInfosFormat();
    }

    public override LiveDocsFormat LiveDocsFormat()
    {
        return @delegate.LiveDocsFormat();
    }

    public override NormsFormat NormsFormat()
    {
        return @delegate.NormsFormat();
    }

    public override PostingsFormat PostingsFormat()
    {
        return @delegate.PostingsFormat();
    }

    public override SegmentInfoFormat SegmentInfoFormat()
    {
        return @delegate.SegmentInfoFormat();
    }

    public override StoredFieldsFormat StoredFieldsFormat()
    {
        return @delegate.StoredFieldsFormat();
    }

    public override TermVectorsFormat TermVectorsFormat()
    {
        return @delegate.TermVectorsFormat();
    }

    public override CompoundFormat CompoundFormat()
    {
        return @delegate.CompoundFormat();
    }

    public override PointsFormat PointsFormat()
    {
        return @delegate.PointsFormat();
    }

    public override KnnVectorsFormat KnnVectorsFormat()
    {
        return @delegate.KnnVectorsFormat();
    }
}
