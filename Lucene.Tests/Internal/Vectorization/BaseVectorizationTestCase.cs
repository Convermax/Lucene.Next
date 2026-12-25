using Lucene.Tests.Util;

namespace Lucene.Internal.Vectorization;

public abstract class BaseVectorizationTestCase : LuceneTestCase
{
    protected static readonly VectorizationProvider LuceneProvider = DefaultProvider();
    protected static readonly VectorizationProvider PanamaOrNativeProvider = MaybePanamaOrNativeProvider();
    [BeforeClass]
    public static void BeforeClass()
    {
        AssumeTrue("Test only works when JDK's vector incubator module is enabled.", PanamaOrNativeProvider.GetType() != LuceneProvider.GetType());
    }

    public static VectorizationProvider DefaultProvider()
    {
        return new DefaultVectorizationProvider();
    }

    public static VectorizationProvider MaybePanamaOrNativeProvider()
    {
        return VectorizationProvider.Lookup(true);
    }
}
