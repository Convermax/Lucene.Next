using Org.Apache.Lucene.Codecs;
using Org.Apache.Lucene.Index;
using Org.Apache.Lucene.Store;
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
using System.Diagnostics;
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Simpletext;
public class SimpleTextLiveDocsFormat : LiveDocsFormat
{
    internal static readonly string LIVEDOCS_EXTENSION = "liv";
    internal static readonly BytesRef SIZE = new BytesRef("size ");
    internal static readonly BytesRef DOC = new BytesRef("  doc ");
    internal static readonly BytesRef END = new BytesRef("END");
    public override Bits ReadLiveDocs(Org.Apache.Lucene.Store.Directory dir, SegmentCommitInfo info, Org.Apache.Lucene.Store.IOContext context)
    {
        if (!(info.HasDeletions()))
            Debug.Fail("info.HasDeletions()");
        BytesRefBuilder scratch = new BytesRefBuilder();
        CharsRefBuilder scratchUTF16 = new CharsRefBuilder();
        string fileName = IndexFileNames.FileNameFromGeneration(info.info.name, LIVEDOCS_EXTENSION, info.GetDelGen());
        Org.Apache.Lucene.Store.ChecksumIndexInput @in = null;
        bool success = false;
        try
        {
            @in = dir.OpenChecksumInput(fileName);
            SimpleTextUtil.ReadLine(@in, scratch);
            if (!(StringHelper.StartsWith(scratch.Get(), SIZE)))
                Debug.Fail("StringHelper.StartsWith(scratch.Get(),SIZE)");
            int size = ParseIntAt(scratch.Get(), SIZE.length, scratchUTF16);
            Org.Apache.Lucene.Util.BitSet bits = new Org.Apache.Lucene.Util.BitSet(size);
            SimpleTextUtil.ReadLine(@in, scratch);
            while (!scratch.Get().Equals(END))
            {
                if (!(StringHelper.StartsWith(scratch.Get(), DOC)))
                    Debug.Fail("StringHelper.StartsWith(scratch.Get(),DOC)");
                int docid = ParseIntAt(scratch.Get(), DOC.length, scratchUTF16);
                bits.Set(docid);
                SimpleTextUtil.ReadLine(@in, scratch);
            }

            SimpleTextUtil.CheckFooter(@in);
            success = true;
            return new SimpleTextBits(bits, size);
        }
        finally
        {
            if (success)
            {
                IOUtils.Dispose(@in);
            }
            else
            {
                IOUtils.CloseWhileHandlingException(@in);
            }
        }
    }

    private int ParseIntAt(BytesRef bytes, int offset, CharsRefBuilder scratch)
    {
        scratch.CopyUTF8Bytes(bytes.bytes, bytes.offset + offset, bytes.length - offset);
        return ArrayUtil.ParseInt(scratch.Chars(), 0, scratch.Length());
    }

    public override void WriteLiveDocs(Bits bits, Org.Apache.Lucene.Store.Directory dir, SegmentCommitInfo info, int newDelCount, Org.Apache.Lucene.Store.IOContext context)
    {
        int size = bits.Length();
        BytesRefBuilder scratch = new BytesRefBuilder();
        string fileName = IndexFileNames.FileNameFromGeneration(info.info.name, LIVEDOCS_EXTENSION, info.GetNextDelGen());
        Org.Apache.Lucene.Store.IndexOutput @out = null;
        bool success = false;
        try
        {
            @out = dir.CreateOutput(fileName, context);
            SimpleTextUtil.Write(@out, SIZE);
            SimpleTextUtil.Write(@out, Convert.ToString(size), scratch);
            SimpleTextUtil.WriteNewline(@out);
            for (int i = 0; i < size; ++i)
            {
                if (bits[i])
                {
                    SimpleTextUtil.Write(@out, DOC);
                    SimpleTextUtil.Write(@out, Convert.ToString(i), scratch);
                    SimpleTextUtil.WriteNewline(@out);
                }
            }

            SimpleTextUtil.Write(@out, END);
            SimpleTextUtil.WriteNewline(@out);
            SimpleTextUtil.WriteChecksum(@out, scratch);
            success = true;
        }
        finally
        {
            if (success)
            {
                IOUtils.Dispose(@out);
            }
            else
            {
                IOUtils.CloseWhileHandlingException(@out);
            }
        }
    }

    public override void Files(SegmentCommitInfo info, Collection<string> files)
    {
        if (info.HasDeletions())
        {
            files.Add(IndexFileNames.FileNameFromGeneration(info.info.name, LIVEDOCS_EXTENSION, info.GetDelGen()));
        }
    }

    // read-only
    record SimpleTextBits(Org.Apache.Lucene.Util.BitSet bits, int size) : Bits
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