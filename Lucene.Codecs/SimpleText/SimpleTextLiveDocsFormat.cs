using Lucene.Store;
using System.Globalization;
using Lucene.Index;
using Lucene.Util;

namespace Lucene.Codecs.SimpleText;

/// <summary>
/// <para>
/// reads/writes plaintext live docs
/// </para>
/// <para>
/// <b>FOR RECREATIONAL USE ONLY</b>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SimpleTextLiveDocsFormat : LiveDocsFormat
{
    internal static readonly string LIVEDOCS_EXTENSION = "liv";
    internal static readonly BytesRef SIZE = new BytesRef("size ");
    internal static readonly BytesRef DOC = new BytesRef("  doc ");
    internal static readonly BytesRef END = new BytesRef("END");
    public override IBits ReadLiveDocs(Directory dir, SegmentCommitInfo info, IOContext context)
    {
        if (Asserts.Enabled && !info.HasDeletions())
            throw new InvalidOperationException("info.HasDeletions()");
        BytesRefBuilder scratch = new BytesRefBuilder();
        CharsRefBuilder scratchUTF16 = new CharsRefBuilder();
        string fileName = IndexFileNames.FileNameFromGeneration(info.info.name, LIVEDOCS_EXTENSION, info.GetDelGen());
        using (ChecksumIndexInput @in = dir.OpenChecksumInput(fileName))
        {
            SimpleTextUtil.ReadLine(@in, scratch);
            if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SIZE))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SIZE)");
            int size = ParseIntAt(scratch.Get(), SIZE.length, scratchUTF16);
            JavaBitSet bits = new JavaBitSet(size);
            SimpleTextUtil.ReadLine(@in, scratch);
            while (!scratch.Get().Equals(END))
            {
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), DOC))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),DOC)");
                int docid = ParseIntAt(scratch.Get(), DOC.length, scratchUTF16);
                bits.Set(docid);
                SimpleTextUtil.ReadLine(@in, scratch);
            }

            SimpleTextUtil.CheckFooter(@in);
            return new SimpleTextBits(bits, size);
        }
    }

    private int ParseIntAt(BytesRef bytes, int offset, CharsRefBuilder scratch)
    {
        scratch.CopyUTF8Bytes(bytes.bytes, bytes.offset + offset, bytes.length - offset);
        return ArrayUtil.ParseInt(scratch.Chars(), 0, scratch.Length());
    }

    public override void WriteLiveDocs(IBits bits, Directory dir, SegmentCommitInfo info, int newDelCount, IOContext context)
    {
        int size = bits.Length();
        BytesRefBuilder scratch = new BytesRefBuilder();
        string fileName = IndexFileNames.FileNameFromGeneration(info.info.name, LIVEDOCS_EXTENSION, info.GetNextDelGen());
        using (IndexOutput @out = dir.CreateOutput(fileName, context))
        {
            SimpleTextUtil.Write(@out, SIZE);
            SimpleTextUtil.Write(@out, Convert.ToString(size, CultureInfo.InvariantCulture), scratch);
            SimpleTextUtil.WriteNewline(@out);
            for (int i = 0; i < size; ++i)
            {
                if (bits[i])
                {
                    SimpleTextUtil.Write(@out, DOC);
                    SimpleTextUtil.Write(@out, Convert.ToString(i, CultureInfo.InvariantCulture), scratch);
                    SimpleTextUtil.WriteNewline(@out);
                }
            }

            SimpleTextUtil.Write(@out, END);
            SimpleTextUtil.WriteNewline(@out);
            SimpleTextUtil.WriteChecksum(@out, scratch);
        }
    }

    public override void Files(SegmentCommitInfo info, ICollection<string> files)
    {
        if (info.HasDeletions())
        {
            files.Add(IndexFileNames.FileNameFromGeneration(info.info.name, LIVEDOCS_EXTENSION, info.GetDelGen()));
        }
    }

    // read-only
    record SimpleTextBits(JavaBitSet bits, int size) : IBits
    {
        public virtual bool Get(int index)
        {
            return bits[index];
        }

        public virtual int Length()
        {
            return size;
        }
    }
}
