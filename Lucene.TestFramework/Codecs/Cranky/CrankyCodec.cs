using Lucene.Codecs;

namespace Lucene.Tests.Codecs.Cranky;

public class CrankyCodec : FilterCodec
{
    internal readonly Random random;
    /// <summary>
    /// Wrap the provided codec with crankiness. Try passing Asserting for the most fun.
    /// </summary>
    public CrankyCodec(Codec @delegate, Random random) : base(@delegate.Name, @delegate)
    {
        this.random = random;
    }

    public override DocValuesFormat DocValuesFormat => new CrankyDocValuesFormat(@delegate.DocValuesFormat, random);

    public override FieldInfosFormat FieldInfosFormat => new CrankyFieldInfosFormat(@delegate.FieldInfosFormat, random);

    public override LiveDocsFormat LiveDocsFormat => new CrankyLiveDocsFormat(@delegate.LiveDocsFormat, random);

    public override NormsFormat NormsFormat => new CrankyNormsFormat(@delegate.NormsFormat, random);

    public override PostingsFormat PostingsFormat => new CrankyPostingsFormat(@delegate.PostingsFormat, random);

    public override SegmentInfoFormat SegmentInfoFormat => new CrankySegmentInfoFormat(@delegate.SegmentInfoFormat, random);

    public override StoredFieldsFormat StoredFieldsFormat => new CrankyStoredFieldsFormat(@delegate.StoredFieldsFormat, random);

    public override TermVectorsFormat TermVectorsFormat => new CrankyTermVectorsFormat(@delegate.TermVectorsFormat, random);

    public override CompoundFormat CompoundFormat => new CrankyCompoundFormat(@delegate.CompoundFormat, random);

    public override PointsFormat PointsFormat => new CrankyPointsFormat(@delegate.PointsFormat, random);

    public override string ToString()
    {
        return "Cranky(" + @delegate + ")";
    }
}
