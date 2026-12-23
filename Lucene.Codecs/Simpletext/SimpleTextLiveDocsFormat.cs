using Lucene.Codecs;
using Lucene.Index;
using Lucene.Store;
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
using System.Globalization;

namespace Lucene.Codecs.Simpletext;
public class SimpleTextLiveDocsFormat : LiveDocsFormat
{
    internal static readonly string LIVEDOCS_EXTENSION = "liv";
    internal static readonly BytesRef SIZE = new BytesRef("size ");
    internal static readonly BytesRef DOC = new BytesRef("  doc ");
    internal static readonly BytesRef END = new BytesRef("END");
    public override Bits ReadLiveDocs(Lucene.Store.Directory dir, SegmentCommitInfo info, Lucene.Store.IOContext context)
    {
        if (Asserts.Enabled && !(info.HasDeletions()))
            throw new InvalidOperationException("info.HasDeletions()");
        BytesRefBuilder scratch = new BytesRefBuilder();
        CharsRefBuilder scratchUTF16 = new CharsRefBuilder();
        string fileName = IndexFileNames.FileNameFromGeneration(info.info.name, LIVEDOCS_EXTENSION, info.GetDelGen());
        using (Lucene.Store.ChecksumIndexInput @in = dir.OpenChecksumInput(fileName))
        {
            SimpleTextUtil.ReadLine(@in, scratch);
            if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), SIZE)))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SIZE)");
            int size = ParseIntAt(scratch.Get(), SIZE.length, scratchUTF16);
            System.BitSet bits = new System.BitSet(size);
            SimpleTextUtil.ReadLine(@in, scratch);
            while (!scratch.Get().Equals(END))
            {
                if (Asserts.Enabled && !(StringHelper.StartsWith(scratch.Get(), DOC)))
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

    public override void WriteLiveDocs(Bits bits, Lucene.Store.Directory dir, SegmentCommitInfo info, int newDelCount, Lucene.Store.IOContext context)
    {
        int size = bits.Length();
        BytesRefBuilder scratch = new BytesRefBuilder();
        string fileName = IndexFileNames.FileNameFromGeneration(info.info.name, LIVEDOCS_EXTENSION, info.GetNextDelGen());
        using (Lucene.Store.IndexOutput @out = dir.CreateOutput(fileName, context))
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
    record SimpleTextBits(System.BitSet bits, int size) : Bits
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