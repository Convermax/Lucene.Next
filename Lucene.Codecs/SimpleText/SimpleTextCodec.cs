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

    public override PostingsFormat PostingsFormat => postings;

    public override StoredFieldsFormat StoredFieldsFormat => storedFields;

    public override TermVectorsFormat TermVectorsFormat => vectorsFormat;

    public override FieldInfosFormat FieldInfosFormat => fieldInfosFormat;

    public override SegmentInfoFormat SegmentInfoFormat => segmentInfos;

    public override NormsFormat NormsFormat => normsFormat;

    public override LiveDocsFormat LiveDocsFormat => liveDocs;

    public override DocValuesFormat DocValuesFormat => dvFormat;

    public override CompoundFormat CompoundFormat => compoundFormat;

    public override PointsFormat PointsFormat => pointsFormat;

    public override KnnVectorsFormat KnnVectorsFormat => knnVectorsFormat;
}
