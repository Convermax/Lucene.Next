using J2N;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Tests.Index;

public class AllDeletedFilterReader : FilterLeafReader
{
    internal readonly Bits liveDocs;
    public AllDeletedFilterReader(LeafReader @in) : base(@in)
    {
        liveDocs = new Bits.MatchNoBits(@in.MaxDoc());
        if (Asserts.Enabled && !(MaxDoc() == 0 || HasDeletions()))
            throw new InvalidOperationException("MaxDoc()==0||HasDeletions()");
    }

    public override Bits GetLiveDocs()
    {
        return liveDocs;
    }

    public override int NumDocs()
    {
        return 0;
    }

    public override CacheHelper GetCoreCacheHelper()
    {
        return @in.GetCoreCacheHelper();
    }

    public override CacheHelper GetReaderCacheHelper()
    {
        return null;
    }
}
