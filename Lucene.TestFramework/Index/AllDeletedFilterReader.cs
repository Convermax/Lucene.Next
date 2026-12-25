using Lucene.Index;
using Lucene.Util;

namespace Lucene.Tests.Index;

public class AllDeletedFilterReader : FilterLeafReader
{
    internal readonly IBits liveDocs;
    public AllDeletedFilterReader(LeafReader @in) : base(@in)
    {
        liveDocs = new IBits.MatchNoBits(@in.MaxDoc());
        if (Asserts.Enabled && !(MaxDoc() == 0 || HasDeletions()))
            throw new InvalidOperationException("MaxDoc()==0||HasDeletions()");
    }

    public override IBits GetLiveDocs()
    {
        return liveDocs;
    }

    public override int NumDocs()
    {
        return 0;
    }

    public override ICacheHelper GetCoreCacheHelper()
    {
        return @in.GetCoreCacheHelper();
    }

    public override ICacheHelper GetReaderCacheHelper()
    {
        return null;
    }
}
