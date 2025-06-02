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
internal class CrankyCompoundFormat : CompoundFormat
{
    internal CompoundFormat @delegate;
    internal Random random;
    internal CrankyCompoundFormat(CompoundFormat @delegate, Random random)
    {
        this.@delegate = @delegate;
        this.random = random;
    }

    public override CompoundDirectory GetCompoundReader(Lucene.Store.Directory dir, Lucene.Index.SegmentInfo si, Lucene.Store.IOContext context)
    {
        return @delegate.GetCompoundReader(dir, si, context);
    }

    public override void Write(Lucene.Store.Directory dir, Lucene.Index.SegmentInfo si, Lucene.Store.IOContext context)
    {
        if (random.NextInt(100) == 0)
        {
            throw new System.IO.IOException("Fake IOException from CompoundFormat.write()");
        }

        @delegate.Write(dir, si, context);
    }
}