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
using Xunit;
using Xunit.Abstractions;

namespace Org.Apache.Lucene.Codecs.Lucene90;
public sealed class Lucene90CompoundFormat : CompoundFormat
{
    /// <summary>
    /// Extension of compound file
    /// </summary>
    internal static readonly string DATA_EXTENSION = "cfs";
    /// <summary>
    /// Extension of compound file entries
    /// </summary>
    internal static readonly string ENTRIES_EXTENSION = "cfe";
    internal static readonly string DATA_CODEC = "Lucene90CompoundData";
    internal static readonly string ENTRY_CODEC = "Lucene90CompoundEntries";
    internal static readonly int VERSION_START = 0;
    internal static readonly int VERSION_CURRENT = VERSION_START;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene90CompoundFormat()
    {
    }

    public override CompoundDirectory GetCompoundReader(Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.SegmentInfo si, Org.Apache.Lucene.Store.IOContext context)
    {
        return new Lucene90CompoundReader(dir, si, context);
    }

    public override void Write(Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.SegmentInfo si, Org.Apache.Lucene.Store.IOContext context)
    {
        string dataFile = IndexFileNames.SegmentFileName(si.name, "", DATA_EXTENSION);
        string entriesFile = IndexFileNames.SegmentFileName(si.name, "", ENTRIES_EXTENSION);
        using (Org.Apache.Lucene.Store.IndexOutput data = dir.CreateOutput(dataFile, context))
        using (Org.Apache.Lucene.Store.IndexOutput entries = dir.CreateOutput(entriesFile, context))
        {
            CodecUtil.WriteIndexHeader(data, DATA_CODEC, VERSION_CURRENT, si.GetId(), "");
            CodecUtil.WriteIndexHeader(entries, ENTRY_CODEC, VERSION_CURRENT, si.GetId(), "");
            WriteCompoundFile(entries, data, dir, si);
            CodecUtil.WriteFooter(data);
            CodecUtil.WriteFooter(entries);
        }
    }

    private class SizedFile
    {
        private readonly string name;
        private readonly long length;
        private SizedFile(string name, long length)
        {
            this.name = name;
            this.length = length;
        }
    }

    private class SizedFileQueue : PriorityQueue<SizedFile>
    {
        internal SizedFileQueue(int maxSize) : base(maxSize)
        {
        }

        protected override bool LessThan(SizedFile sf1, SizedFile sf2)
        {
            return sf1.length < sf2.length;
        }
    }

    private void WriteCompoundFile(Org.Apache.Lucene.Store.IndexOutput entries, Org.Apache.Lucene.Store.IndexOutput data, Org.Apache.Lucene.Store.Directory dir, Org.Apache.Lucene.Index.SegmentInfo si)
    {
        // write number of files
        int numFiles = si.Files().Count;
        entries.WriteVInt(numFiles);
        // first put files in ascending size order so small files fit more likely into one page
        SizedFileQueue pq = new SizedFileQueue(numFiles);
        foreach (string filename in si.Files())
        {
            pq.Add(new SizedFile(filename, dir.FileLength(filename)));
        }

        while (pq.Count() > 0)
        {
            SizedFile sizedFile = pq.Pop();
            string file = sizedFile.name;
            // align file start offset
            long startOffset = data.AlignFilePointer(sizeof(long) );
            // write bytes for file
            using (Org.Apache.Lucene.Store.ChecksumIndexInput @in = dir.OpenChecksumInput(file))
            {
                // just copies the index header, verifying that its id matches what we expect
                CodecUtil.VerifyAndCopyIndexHeader(@in, data, si.GetId());
                // copy all bytes except the footer
                long numBytesToCopy = @in.Length() - CodecUtil.FooterLength() - @in.GetFilePointer();
                data.CopyBytes(@in, numBytesToCopy);
                // verify footer (checksum) matches for the incoming file we are copying
                long checksum = CodecUtil.CheckFooter(@in);
                // adding a public method to CodecUtil to do that is somewhat dangerous:
                CodecUtil.WriteBEInt(data, CodecUtil.FOOTER_MAGIC);
                CodecUtil.WriteBEInt(data, 0);
                CodecUtil.WriteBELong(data, checksum);
            }

            long endOffset = data.GetFilePointer();
            long length = endOffset - startOffset;
            // write entry for file
            entries.WriteString(IndexFileNames.StripSegmentName(file));
            entries.WriteLong(startOffset);
            entries.WriteLong(length);
        }
    }
}
