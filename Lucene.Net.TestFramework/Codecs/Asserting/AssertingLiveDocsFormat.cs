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
        int deletedCount = 0;
        for (int i = 0; i < bits.Length(); i++)
        {
            if (!bits[i])
            {
                deletedCount++;
            }
        }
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
        }

        public virtual bool Get(int index)
        {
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