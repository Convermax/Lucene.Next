using Lucene.Util.Fst;

namespace Lucene.Analysis.Morph;

/// <summary>
/// <para>
/// Thin wrapper around an FST with root-arc caching.
/// </para>
/// <para>
/// Root arcs between <c>cacheFloor</c> and <c>cacheFloor</c> are cached.
/// </para>
/// </summary>
public abstract class TokenInfoFST
{
    protected readonly FST<Long> fst;
    private readonly int cacheCeiling;
    private readonly int cacheFloor;
    private readonly FST.Arc<Long>[] rootCache;
    public readonly long NO_OUTPUT;
    protected TokenInfoFST(FST<Long> fst, int cacheCeiling, int cacheFloor)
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

    private FST.Arc<Long>[] CacheRootArcs()
    {
        FST.Arc<Long>[] rootCache = new FST.Arc<Long>[1 + (cacheCeiling - cacheFloor)];
        FST.Arc<Long> firstArc = new FST.Arc<Long>();
        fst.GetFirstArc(firstArc);
        FST.Arc<Long> arc = new FST.Arc<Long>();
        FST.BytesReader fstReader = fst.GetBytesReader();
        // TODO: jump to cacheFloor, readNextRealArc to ceiling? (just be careful we don't add bugs)
        for (int i = 0; i < rootCache.Length; i++)
        {
            if (fst.FindTargetArc(cacheFloor + i, firstArc, arc, fstReader) != null)
            {
                rootCache[i] = new FST.Arc<Long>().CopyFrom(arc);
            }
        }

        return rootCache;
    }

    public virtual FST.Arc<Long> FindTargetArc(int ch, FST.Arc<Long> follow, FST.Arc<Long> arc, bool useCache, FST.BytesReader fstReader)
    {
        if (useCache && ch >= cacheFloor && ch <= cacheCeiling)
        {
            if (Asserts.Enabled && !(ch != FST.END_LABEL))
                throw new InvalidOperationException("ch!=FST.END_LABEL");
            FST.Arc<Long> result = rootCache[ch - cacheFloor];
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

    public virtual FST.Arc<Long> GetFirstArc(FST.Arc<Long> arc)
    {
        return fst.GetFirstArc(arc);
    }

    public virtual FST.BytesReader GetBytesReader()
    {
        return fst.GetBytesReader();
    }
}
