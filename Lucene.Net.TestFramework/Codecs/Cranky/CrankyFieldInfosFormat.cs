using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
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
internal class CrankyFieldInfosFormat : FieldInfosFormat
{
    internal readonly FieldInfosFormat @delegate;
    internal readonly Random random;
    internal CrankyFieldInfosFormat(FieldInfosFormat @delegate, Random random)
    {
        this.@delegate = @delegate;
        this.random = random;
    }

    public override FieldInfos Read(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo segmentInfo, string segmentSuffix, Org.Apache.Lucene.Store.IOContext iocontext)
    {
        return @delegate.Read(directory, segmentInfo, segmentSuffix, iocontext);
    }

    public override void Write(Org.Apache.Lucene.Store.Directory directory, Org.Apache.Lucene.Index.SegmentInfo segmentInfo, string segmentSuffix, FieldInfos infos, Org.Apache.Lucene.Store.IOContext context)
    {
        if (random.NextInt(100) == 0)
        {
            throw new System.IO.IOException("Fake IOException from FieldInfosFormat.getFieldInfosWriter()");
        }

        @delegate.Write(directory, segmentInfo, segmentSuffix, infos, context);
    }
}