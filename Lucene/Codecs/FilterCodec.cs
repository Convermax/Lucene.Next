namespace Lucene.Codecs;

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
