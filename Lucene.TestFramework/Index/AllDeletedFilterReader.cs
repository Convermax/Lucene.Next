using Lucene.Index;
using Lucene.Util;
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