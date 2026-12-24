using static Lucene.Codecs.Lucene104.Lucene104PostingsFormat;

namespace Lucene.Codecs.Lucene90.Tests;

public class MockTermStateFactory
{
    /// <summary>
    /// Creates an empty {@link IntBlockTermState}.
    /// </summary>
    public static IntBlockTermState Create()
    {
        return new IntBlockTermState();
    }
}
