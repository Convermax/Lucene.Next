using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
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
internal class CrankySegmentInfoFormat : SegmentInfoFormat
{
    internal readonly SegmentInfoFormat @delegate;
    internal readonly Random random;
    internal CrankySegmentInfoFormat(SegmentInfoFormat @delegate, Random random)
    {
        this.@delegate = @delegate;
        this.random = random;
    }

    public override Lucene.Index.SegmentInfo Read(Lucene.Store.Directory directory, string segmentName, byte[] segmentID, Lucene.Store.IOContext context)
    {
        return @delegate.Read(directory, segmentName, segmentID, context);
    }

    public override void Write(Lucene.Store.Directory dir, Lucene.Index.SegmentInfo info, Lucene.Store.IOContext ioContext)
    {
        if (random.NextInt(100) == 0)
        {
            throw new System.IO.IOException("Fake IOException from SegmentInfoFormat.write()");
        }

        @delegate.Write(dir, info, ioContext);
    }
}