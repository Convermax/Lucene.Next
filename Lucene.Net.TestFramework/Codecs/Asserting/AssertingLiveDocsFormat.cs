using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
using Org.Apache.Lucene.Tests.Util;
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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Tests.Codecs.Asserting;
public class AssertingLiveDocsFormat : LiveDocsFormat
{
    private readonly LiveDocsFormat @in = TestUtil.GetDefaultCodec().LiveDocsFormat();
    public override Bits ReadLiveDocs(Org.Apache.Lucene.Store.Directory dir, SegmentCommitInfo info, Org.Apache.Lucene.Store.IOContext context)
    {
        Bits raw = @in.ReadLiveDocs(dir, info, context);
        if (!(raw != null))
            throw new InvalidOperationException();
        Check(raw, info.info.MaxDoc(), info.GetDelCount());
        return new AssertingBits(raw);
    }

    public override void WriteLiveDocs(Bits bits, Org.Apache.Lucene.Store.Directory dir, SegmentCommitInfo info, int newDelCount, Org.Apache.Lucene.Store.IOContext context)
    {
        Check(bits, info.info.MaxDoc(), info.GetDelCount() + newDelCount);
        @in.WriteLiveDocs(bits, dir, info, newDelCount, context);
    }

    private void Check(Bits bits, int expectedLength, int expectedDeleteCount)
    {
        if (!(bits.Length() == expectedLength))
            throw new InvalidOperationException();
        int deletedCount = 0;
        for (int i = 0; i < bits.Length(); i++)
        {
            if (!bits[i])
            {
                deletedCount++;
            }
        }

        if (!(deletedCount == expectedDeleteCount))
            throw new InvalidOperationException("deleted: " + deletedCount + " != expected: " + expectedDeleteCount);
    }

    public override void Files(SegmentCommitInfo info, Collection<string> files)
    {
        @in.Files(info, files);
    }

    public override string ToString()
    {
        return "Asserting(" + @in + ")";
    }

    internal class AssertingBits : Bits
    {
        internal readonly Bits @in;
        internal AssertingBits(Bits @in)
        {
            this.@in = @in;
            if (!(@in.Length() >= 0))
                throw new InvalidOperationException();
        }

        public virtual bool Get(int index)
        {
            if (!(index >= 0))
                throw new InvalidOperationException();
            if (!(index < @in.Length()))
                throw new InvalidOperationException("index=" + index + " vs in.length()=" + @in.Length());
            return @in[index];
        }

        public virtual int Length()
        {
            return @in.Length();
        }

        public override string ToString()
        {
            return "Asserting(" + @in + ")";
        }
    }
}