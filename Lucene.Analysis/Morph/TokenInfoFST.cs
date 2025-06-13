using Lucene.Util.Fst;
using Lucene.Util.Fst.FST;
using J2N;
using J2N.IO;
using J2N.Collections;
using J2N.Numerics;
using J2N.Text;
using J2N.Threading.Atomic;
using J2N.Threading;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Net;
using System.Collections.ObjectModel;
using System.Collections.Concurrent;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Lucene.Analysis.Morph;
public abstract class TokenInfoFST
{
    protected readonly FST<long> fst;
    private readonly int cacheCeiling;
    private readonly int cacheFloor;
    private readonly Arc<long>[] rootCache;
    public readonly long NO_OUTPUT;
    protected TokenInfoFST(FST<long> fst, int cacheCeiling, int cacheFloor)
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

    private Arc<long>[] CacheRootArcs()
    {
        Arc<long>[] rootCache = new Arc[1 + (cacheCeiling - cacheFloor)];
        Arc<long> firstArc = new Arc();
        fst.GetFirstArc(firstArc);
        Arc<long> arc = new Arc();
        FST.BytesReader fstReader = fst.GetBytesReader();
        // TODO: jump to cacheFloor, readNextRealArc to ceiling? (just be careful we don't add bugs)
        for (int i = 0; i < rootCache.Length; i++)
        {
            if (fst.FindTargetArc(cacheFloor + i, firstArc, arc, fstReader) != null)
            {
                rootCache[i] = new Arc<long>().CopyFrom(arc);
            }
        }

        return rootCache;
    }

    public virtual Arc<long> FindTargetArc(int ch, Arc<long> follow, Arc<long> arc, bool useCache, FST.BytesReader fstReader)
    {
        if (useCache && ch >= cacheFloor && ch <= cacheCeiling)
        {
            if (!(ch != FST.END_LABEL))
                Debug.Fail("ch!=FST.END_LABEL");
            Arc<long> result = rootCache[ch - cacheFloor];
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

    public virtual Arc<long> GetFirstArc(Arc<long> arc)
    {
        return fst.GetFirstArc(arc);
    }

    public virtual FST.BytesReader GetBytesReader()
    {
        return fst.GetBytesReader();
    }
}