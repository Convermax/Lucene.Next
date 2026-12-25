using Lucene.Store;
using Lucene.Codecs;
using Lucene.Index;
using Lucene.Search;
using Lucene.Tests.Util;
using Lucene.Util;

namespace Lucene.Tests.Codecs.Asserting;

public class AssertingLiveDocsFormat : LiveDocsFormat
{
    private readonly LiveDocsFormat @delegate;
    public AssertingLiveDocsFormat() : this(TestUtil.GetDefaultCodec().LiveDocsFormat)
    {
    }

    public AssertingLiveDocsFormat(LiveDocsFormat @delegate)
    {
        this.@delegate = @delegate;
    }

    public override IBits ReadLiveDocs(Directory dir, SegmentCommitInfo info, IOContext context)
    {
        IBits raw = @delegate.ReadLiveDocs(dir, info, context);
        if (Asserts.Enabled && !(raw != null))
            throw new InvalidOperationException("raw!=null");
        Check(raw, info.Info.MaxDoc, info.DelCount);
        if (raw is ILiveDocs)
        {
            return new AssertingLiveDocs((ILiveDocs)raw);
        }

        return new AssertingBits(raw);
    }

    public override void WriteLiveDocs(IBits bits, Directory dir, SegmentCommitInfo info, int newDelCount, IOContext context)
    {
        Check(bits, info.Info.MaxDoc, info.DelCount + newDelCount);
        @delegate.WriteLiveDocs(bits, dir, info, newDelCount, context);
    }

    private void Check(IBits bits, int expectedLength, int expectedDeleteCount)
    {
        if (Asserts.Enabled && !(bits.Length == expectedLength))
            throw new InvalidOperationException("bits.Length()==expectedLength");
        int deletedCount = 0;
        for (int i = 0; i < bits.Length; i++)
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

    internal class AssertingBits : IBits
    {
        internal readonly IBits @in;
        internal AssertingBits(IBits @in)
        {
            this.@in = @in;
            if (Asserts.Enabled && !(@in.Length >= 0))
                throw new InvalidOperationException("@in.Length()>=0");
        }

        public virtual bool Get(int index)
        {
            if (Asserts.Enabled && !(index >= 0))
                throw new InvalidOperationException("index>=0");
            if (Asserts.Enabled && !(index < @in.Length))
                throw new InvalidOperationException("index=" + index + " vs in.length()=" + @in.Length);
            return @in[index];
        }

        public virtual int Length => @in.Length;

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

    internal class AssertingLiveDocs : AssertingBits, ILiveDocs
    {
        private readonly ILiveDocs liveDocs;
        internal AssertingLiveDocs(ILiveDocs liveDocs) : base(liveDocs)
        {
            this.liveDocs = liveDocs;
        }

        public virtual int DeletedCount
        {
            get
            {
                int count = liveDocs.DeletedCount;
                if (Asserts.Enabled && !(count >= 0))
                    throw new InvalidOperationException("count>=0");
                if (Asserts.Enabled && !(count <= Length))
                    throw new InvalidOperationException("count<=Length()");
                return count;
            }
        }

        public virtual DocIdSetIterator GetLiveDocsIterator()
        {
            return liveDocs.GetLiveDocsIterator();
        }

        public virtual DocIdSetIterator GetDeletedDocsIterator()
        {
            return liveDocs.GetDeletedDocsIterator();
        }
    }
}
