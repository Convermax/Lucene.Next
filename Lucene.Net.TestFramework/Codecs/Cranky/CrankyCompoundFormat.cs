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
internal class CrankyCompoundFormat : CompoundFormat
{
    internal CompoundFormat @delegate;
    internal Random random;
    internal CrankyCompoundFormat(CompoundFormat @delegate, Random random)
    {
        this.@delegate = @delegate;
        this.random = random;
    }

    public override CompoundDirectory GetCompoundReader(Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.SegmentInfo si, Org.Apache.Lucene.Store.IOContext context)
    {
        return @delegate.GetCompoundReader(dir, si, context);
    }

    public override void Write(Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.SegmentInfo si, Org.Apache.Lucene.Store.IOContext context)
    {
        if (random.NextInt(100) == 0)
        {
            throw new System.IO.IOException("Fake IOException from CompoundFormat.write()");
        }

        @delegate.Write(dir, si, context);
    }
}