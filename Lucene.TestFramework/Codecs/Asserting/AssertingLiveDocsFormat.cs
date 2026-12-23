using Lucene.Codecs;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Tests.Util;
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

namespace Lucene.Tests.Codecs.Asserting;
public class AssertingLiveDocsFormat : LiveDocsFormat
{
    private readonly LiveDocsFormat @delegate;
    public AssertingLiveDocsFormat() : this(TestUtil.GetDefaultCodec().LiveDocsFormat())
    {
    }

    public AssertingLiveDocsFormat(LiveDocsFormat @delegate)
    {
        this.@delegate = @delegate;
    }

    public override Bits ReadLiveDocs(Lucene.Store.Directory dir, SegmentCommitInfo info, Lucene.Store.IOContext context)
    {
        Bits raw = @delegate.ReadLiveDocs(dir, info, context);
        if (Asserts.Enabled && !(raw != null))
            throw new InvalidOperationException("raw!=null");
        Check(raw, info.info.MaxDoc(), info.GetDelCount());
        if (raw is LiveDocs)
        {
            return new AssertingLiveDocs((LiveDocs)(raw));
        }

        return new AssertingBits(raw);
    }

    public override void WriteLiveDocs(Bits bits, Lucene.Store.Directory dir, SegmentCommitInfo info, int newDelCount, Lucene.Store.IOContext context)
    {
        Check(bits, info.info.MaxDoc(), info.GetDelCount() + newDelCount);
        @delegate.WriteLiveDocs(bits, dir, info, newDelCount, context);
    }

    private void Check(Bits bits, int expectedLength, int expectedDeleteCount)
    {
        if (Asserts.Enabled && !(bits.Length() == expectedLength))
            throw new InvalidOperationException("bits.Length()==expectedLength");
        int deletedCount = 0;
        for (int i = 0; i < bits.Length(); i++)
        {
            if (!bits[i])
            {
                deletedCount++;
            }
        }

        if (Asserts.Enabled && !(deletedCount == expectedDeleteCount))
            throw new InvalidOperationException("deleted: " + deletedCount + " != expected: " + expectedDeleteCount);
    }

    public override void Files(SegmentCommitInfo info, ICollection<string> files)
    {
        @delegate.Files(info, files);
    }

    public override string ToString()
    {
        return "AssertingLiveDocsFormat{" + "delegate=" + @delegate + "}";
    }

    internal class AssertingBits : Bits
    {
        internal readonly Bits @in;
        internal AssertingBits(Bits @in)
        {
            this.@in = @in;
            if (Asserts.Enabled && !(@in.Length() >= 0))
                throw new InvalidOperationException("@in.Length()>=0");
        }

        public virtual bool Get(int index)
        {
            if (Asserts.Enabled && !(index >= 0))
                throw new InvalidOperationException("index>=0");
            if (Asserts.Enabled && !(index < @in.Length()))
                throw new InvalidOperationException("index=" + index + " vs in.length()=" + @in.Length());
            return @in[index];
        }

        public virtual int Length()
        {
            return @in.Length();
        }

        public virtual void ApplyMask(FixedBitSet bitSet, int offset)
        {
            if (Asserts.Enabled && !(offset >= 0))
                throw new InvalidOperationException("offset>=0");
            @in.ApplyMask(bitSet, offset);
        }

        public override string ToString()
        {
            return "Asserting(" + @in + ")";
        }
    }

    internal class AssertingLiveDocs : AssertingBits, LiveDocs
    {
        private readonly LiveDocs liveDocs;
        internal AssertingLiveDocs(LiveDocs liveDocs) : base(liveDocs)
        {
            this.liveDocs = liveDocs;
        }

        public virtual int DeletedCount()
        {
            int count = liveDocs.DeletedCount();
            if (Asserts.Enabled && !(count >= 0))
                throw new InvalidOperationException("count>=0");
            if (Asserts.Enabled && !(count <= Length()))
                throw new InvalidOperationException("count<=Length()");
            return count;
        }

        public virtual DocIdSetIterator LiveDocsIterator()
        {
            return liveDocs.LiveDocsIterator();
        }

        public virtual DocIdSetIterator DeletedDocsIterator()
        {
            return liveDocs.DeletedDocsIterator();
        }
    }
}