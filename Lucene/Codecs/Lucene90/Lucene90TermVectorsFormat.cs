using Lucene.Codecs.Compressing;
using Lucene.Codecs.Lucene90.Compressing;

namespace Lucene.Codecs.Lucene90;

public sealed class Lucene90TermVectorsFormat : Lucene90CompressingTermVectorsFormat
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene90TermVectorsFormat() : base("Lucene90TermVectorsData", "", CompressionMode.FAST, 1 << 12, 128, 10)
    {
    }
}
