using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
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

namespace Lucene.Tests.Codecs.Cranky;
internal class CrankyLiveDocsFormat : LiveDocsFormat
{
    internal readonly LiveDocsFormat @delegate;
    internal readonly Random random;
    internal CrankyLiveDocsFormat(LiveDocsFormat @delegate, Random random)
    {
        this.@delegate = @delegate;
        this.random = random;
    }

    public override Bits ReadLiveDocs(Lucene.Store.Directory dir, SegmentCommitInfo info, Lucene.Store.IOContext context)
    {
        return @delegate.ReadLiveDocs(dir, info, context);
    }

    public override void WriteLiveDocs(Bits bits, Lucene.Store.Directory dir, SegmentCommitInfo info, int newDelCount, Lucene.Store.IOContext context)
    {
        if (random.NextInt(100) == 0)
        {
            throw new System.IO.IOException("Fake IOException from LiveDocsFormat.writeLiveDocs()");
        }

        @delegate.WriteLiveDocs(bits, dir, info, newDelCount, context);
    }

    public override void Files(SegmentCommitInfo info, ICollection<string> files)
    {
        // TODO: is this called only from write? if so we should throw exception!
        @delegate.Files(info, files);
    }
}