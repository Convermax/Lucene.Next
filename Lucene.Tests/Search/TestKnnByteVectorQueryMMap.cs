using Lucene.Store;
using Lucene.Tests.Store;

namespace Lucene.Search;

public class TestKnnByteVectorQueryMMap : TestKnnByteVectorQuery
{
    protected override BaseDirectoryWrapper NewDirectoryForTest()
    {
        try
        {
            return new MockDirectoryWrapper(Random(), new MMapDirectory(CreateTempDir("TestKnnByteVectorQueryMMap")));
        }
        catch (System.IO.IOException e)
        {
            throw new System.IO.IOException(nameof(IOException), e);
        }
    }
}
