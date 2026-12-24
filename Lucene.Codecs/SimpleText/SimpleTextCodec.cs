namespace Lucene.Codecs.SimpleText;

/// <summary>
/// <para>
/// plain text index format.
/// </para>
/// <para>
/// <b>FOR RECREATIONAL USE ONLY</b>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public sealed class SimpleTextCodec : Codec
{
    private readonly PostingsFormat postings = new SimpleTextPostingsFormat();
    private readonly StoredFieldsFormat storedFields = new SimpleTextStoredFieldsFormat();
    private readonly SegmentInfoFormat segmentInfos = new SimpleTextSegmentInfoFormat();
    private readonly FieldInfosFormat fieldInfosFormat = new SimpleTextFieldInfosFormat();
    private readonly TermVectorsFormat vectorsFormat = new SimpleTextTermVectorsFormat();
    private readonly NormsFormat normsFormat = new SimpleTextNormsFormat();
    private readonly LiveDocsFormat liveDocs = new SimpleTextLiveDocsFormat();
    private readonly DocValuesFormat dvFormat = new SimpleTextDocValuesFormat();
    private readonly CompoundFormat compoundFormat = new SimpleTextCompoundFormat();
    private readonly PointsFormat pointsFormat = new SimpleTextPointsFormat();
    private readonly KnnVectorsFormat knnVectorsFormat = new SimpleTextKnnVectorsFormat();
    public SimpleTextCodec() : base("SimpleText")
    {
    }

    public override PostingsFormat PostingsFormat()
    {
        return postings;
    }

    public override StoredFieldsFormat StoredFieldsFormat()
    {
        return storedFields;
    }

    public override TermVectorsFormat TermVectorsFormat()
    {
        return vectorsFormat;
    }

    public override FieldInfosFormat FieldInfosFormat()
    {
        return fieldInfosFormat;
    }

    public override SegmentInfoFormat SegmentInfoFormat()
    {
        return segmentInfos;
    }

    public override NormsFormat NormsFormat()
    {
        return normsFormat;
    }

    public override LiveDocsFormat LiveDocsFormat()
    {
        return liveDocs;
    }

    public override DocValuesFormat DocValuesFormat()
    {
        return dvFormat;
    }

    public override CompoundFormat CompoundFormat()
    {
        return compoundFormat;
    }

    public override PointsFormat PointsFormat()
    {
        return pointsFormat;
    }

    public override KnnVectorsFormat KnnVectorsFormat()
    {
        return knnVectorsFormat;
    }
}
