using J2N;
using Lucene.Tests.Util;

namespace Lucene.Internal.Vectorization;

public abstract class BaseVectorizationTestCase : LuceneTestCase
{
    protected static readonly VectorizationProvider LUCENE_PROVIDER = DefaultProvider();
    protected static readonly VectorizationProvider PANAMA_OR_NATIVE_PROVIDER = MaybePanamaOrNativeProvider();
    [BeforeClass]
    public static void BeforeClass()
    {
        AssumeTrue("Test only works when JDK's vector incubator module is enabled.", PANAMA_OR_NATIVE_PROVIDER.GetType() != LUCENE_PROVIDER.GetType());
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
