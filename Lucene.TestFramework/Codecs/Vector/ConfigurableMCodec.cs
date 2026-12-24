using Lucene.Codecs;
using Lucene.Codecs.Lucene99;
using Lucene.Tests.Util;

namespace Lucene.Tests.Codecs.Vector;

public class ConfigurableMCodec : FilterCodec
{
    private readonly KnnVectorsFormat knnVectorsFormat;
    public ConfigurableMCodec() : base("ConfigurableMCodec", TestUtil.GetDefaultCodec())
    {
        knnVectorsFormat = new Lucene99HnswVectorsFormat(128, 100);
    }

    public ConfigurableMCodec(int maxConn) : base("ConfigurableMCodec", TestUtil.GetDefaultCodec())
    {
        knnVectorsFormat = new Lucene99HnswVectorsFormat(maxConn, 100);
    }

    public override KnnVectorsFormat KnnVectorsFormat()
    {
        return knnVectorsFormat;
    }
}
