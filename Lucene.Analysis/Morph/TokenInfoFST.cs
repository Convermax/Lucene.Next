using J2N;
using Lucene.Util.Fst;

namespace Lucene.Analysis.Morph;

public abstract class TokenInfoFST
{
    protected readonly FST<J2N.Numerics.Int64> fst;
    private readonly int cacheCeiling;
    private readonly int cacheFloor;
    private readonly FST.Arc<J2N.Numerics.Int64>[] rootCache;
    public readonly long NO_OUTPUT;
    protected TokenInfoFST(FST<J2N.Numerics.Int64> fst, int cacheCeiling, int cacheFloor)
    {
        if (cacheCeiling < cacheFloor)
        {
            throw new ArgumentException("cacheCeiling must be larger than cacheFloor; cacheCeiling=" + cacheCeiling + ", cacheFloor=" + cacheFloor);
        }

        this.fst = fst;
        this.cacheCeiling = cacheCeiling;
        this.cacheFloor = cacheFloor;
        NO_OUTPUT = fst.outputs.GetNoOutput();
        rootCache = CacheRootArcs();
    }

    private FST.Arc<J2N.Numerics.Int64>[] CacheRootArcs()
    {
        FST.Arc<J2N.Numerics.Int64>[] rootCache = new FST.Arc<J2N.Numerics.Int64>[1 + (cacheCeiling - cacheFloor)];
        FST.Arc<J2N.Numerics.Int64> firstArc = new FST.Arc<J2N.Numerics.Int64>();
        fst.GetFirstArc(firstArc);
        FST.Arc<J2N.Numerics.Int64> arc = new FST.Arc<J2N.Numerics.Int64>();
        FST.BytesReader fstReader = fst.GetBytesReader();
        // TODO: jump to cacheFloor, readNextRealArc to ceiling? (just be careful we don't add bugs)
        for (int i = 0; i < rootCache.Length; i++)
        {
            if (fst.FindTargetArc(cacheFloor + i, firstArc, arc, fstReader) != null)
            {
                rootCache[i] = new FST.Arc<J2N.Numerics.Int64>().CopyFrom(arc);
            }
        }

        return rootCache;
    }

    public virtual FST.Arc<J2N.Numerics.Int64> FindTargetArc(int ch, FST.Arc<J2N.Numerics.Int64> follow, FST.Arc<J2N.Numerics.Int64> arc, bool useCache, FST.BytesReader fstReader)
    {
        if (useCache && ch >= cacheFloor && ch <= cacheCeiling)
        {
            if (Asserts.Enabled && !(ch != FST.END_LABEL))
                throw new InvalidOperationException("ch!=FST.END_LABEL");
            FST.Arc<J2N.Numerics.Int64> result = rootCache[ch - cacheFloor];
            if (result == null)
            {
                return null;
            }
            else
            {
                arc.CopyFrom(result);
                return arc;
            }
        }
        else
        {
            return fst.FindTargetArc(ch, follow, arc, fstReader);
        }
    }

    public virtual FST.Arc<J2N.Numerics.Int64> GetFirstArc(FST.Arc<J2N.Numerics.Int64> arc)
    {
        return fst.GetFirstArc(arc);
    }

    public virtual FST.BytesReader GetBytesReader()
    {
        return fst.GetBytesReader();
    }
}
