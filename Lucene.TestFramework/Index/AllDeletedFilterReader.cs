using Lucene.Index;
using Lucene.Util;

namespace Lucene.Tests.Index;

public class AllDeletedFilterReader : FilterLeafReader
{
    internal readonly IBits liveDocs;
    public AllDeletedFilterReader(LeafReader @in) : base(@in)
    {
        liveDocs = new IBits.MatchNoBits(@in.MaxDoc);
        if (Asserts.Enabled && !(MaxDoc == 0 || HasDeletions))
            throw new InvalidOperationException("MaxDoc()==0||HasDeletions()");
    }

    public override IBits LiveDocs => liveDocs;

    public override int NumDocs => 0;

    public override ICacheHelper CoreCacheHelper => @in.CoreCacheHelper;

    public override ICacheHelper ReaderCacheHelper => null;
}
