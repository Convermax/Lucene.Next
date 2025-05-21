using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Util;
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

namespace Org.Apache.Lucene.Tests.Codecs.Cranky;
internal class CrankyLiveDocsFormat : LiveDocsFormat
{
    internal readonly LiveDocsFormat @delegate;
    internal readonly Random random;
    internal CrankyLiveDocsFormat(LiveDocsFormat @delegate, Random random)
    {
        this.@delegate = @delegate;
        this.random = random;
    }

    public override Bits ReadLiveDocs(Org.Apache.Lucene.Store.Directory dir, SegmentCommitInfo info, Org.Apache.Lucene.Store.IOContext context)
    {
        return @delegate.ReadLiveDocs(dir, info, context);
    }

    public override void WriteLiveDocs(Bits bits, Org.Apache.Lucene.Store.Directory dir, SegmentCommitInfo info, int newDelCount, Org.Apache.Lucene.Store.IOContext context)
    {
        if (random.NextInt(100) == 0)
        {
            throw new System.IO.IOException("Fake IOException from LiveDocsFormat.writeLiveDocs()");
        }

        @delegate.WriteLiveDocs(bits, dir, info, newDelCount, context);
    }

    public override void Files(SegmentCommitInfo info, Collection<string> files)
    {
        // TODO: is this called only from write? if so we should throw exception!
        @delegate.Files(info, files);
    }
}