using Lucene.Index;

namespace Lucene.Codecs.Lucene90;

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
