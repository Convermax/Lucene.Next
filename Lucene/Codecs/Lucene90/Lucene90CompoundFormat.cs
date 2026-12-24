using Lucene.Store;
using Lucene.Index;

namespace Lucene.Codecs.Lucene90;

/// <summary>
/// <para>
/// Lucene 9.0 compound file format
/// </para>
/// <para>
/// Files:
/// </para>
/// <list type="bullet">
/// <item><description><c>.cfs</c>: An optional "virtual" file consisting of all the other index files for
///       systems that frequently run out of file handles.</description></item>
/// <item><description><c>.cfe</c>: The "virtual" compound file's entry table holding all entries in the
///       corresponding .cfs file.</description></item>
/// </list>
/// <para>
/// Description:
/// </para>
/// <list type="bullet">
/// <item><description>Compound (.cfs) --&gt; Header, FileData ^FileCount, Footer</description></item>
/// <item><description>Compound Entry Table (.cfe) --&gt; Header, FileCount, &lt;FileName, DataOffset,
///       DataLength&gt; ^FileCount</description></item>
/// <item><description>Header --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteIndexHeader">IndexHeader</see></description></item>
/// <item><description>FileCount --&gt; VInt</description></item>
/// <item><description>DataOffset,DataLength,Checksum --&gt; UInt64</description></item>
/// <item><description>FileName --&gt; String</description></item>
/// <item><description>FileData --&gt; raw file data</description></item>
/// <item><description>Footer --&gt; <see cref="Lucene.Codecs.CodecUtil.WriteFooter">CodecFooter</see></description></item>
/// </list>
/// <para>
/// Notes:
/// </para>
/// <list type="bullet">
/// <item><description>FileCount indicates how many files are contained in this compound file. The entry table
///       that follows has that many entries.</description></item>
/// <item><description>Each directory entry contains a long pointer to the start of this file's data section, the
///       files length, and a String with that file's name. The start of file's data section is
///       aligned to 64 bytes to not introduce additional unaligned accesses with mmap.</description></item>
/// </list>
/// </summary>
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
    // Align to LCM of all file alignments in code, which guarantees that they hold individually.
    private static readonly int ALIGNMENT_BYTES = 64;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public Lucene90CompoundFormat()
    {
    }

    public override CompoundDirectory GetCompoundReader(Directory dir, SegmentInfo si)
    {
        return new Lucene90CompoundReader(dir, si);
    }

    public override void Write(Directory dir, SegmentInfo si, IOContext context)
    {
        string dataFile = IndexFileNames.SegmentFileName(si.name, "", DATA_EXTENSION);
        string entriesFile = IndexFileNames.SegmentFileName(si.name, "", ENTRIES_EXTENSION);
        using (IndexOutput data = dir.CreateOutput(dataFile, context))
        using (IndexOutput entries = dir.CreateOutput(entriesFile, context))
        {
            CodecUtil.WriteIndexHeader(data, DATA_CODEC, VERSION_CURRENT, si.GetId(), "");
            CodecUtil.WriteIndexHeader(entries, ENTRY_CODEC, VERSION_CURRENT, si.GetId(), "");
            WriteCompoundFile(entries, data, dir, si);
            CodecUtil.WriteFooter(data);
            CodecUtil.WriteFooter(entries);
        }
    }

    private record SizedFile(string name, long length)
    {
    }

    private void WriteCompoundFile(IndexOutput entries, IndexOutput data, Directory dir, SegmentInfo si)
    {
        // write number of files
        int numFiles = si.Files().Count;
        entries.WriteVInt(numFiles);
        // first put files in ascending size order so small files fit more likely into one page
        IList<SizedFile> files = new List<SizedFile>(numFiles);
        foreach (string filename in si.Files())
        {
            files.Add(new SizedFile(filename, dir.FileLength(filename)));
        }

        files.Sort(Comparator.ComparingLong<SizedFile>(v => v.length));
        foreach (SizedFile sizedFile in files)
        {
            string file = sizedFile.name;
            // align file start offset
            long startOffset = data.AlignFilePointer(ALIGNMENT_BYTES);
            // write bytes for file
            using (ChecksumIndexInput @in = dir.OpenChecksumInput(file))
            {
                // just copies the index header, verifying that its id matches what we expect
                CodecUtil.VerifyAndCopyIndexHeader(@in, data, si.GetId());
                // copy all bytes except the footer
                long numBytesToCopy = @in.Length() - CodecUtil.FooterLength() - @in.GetFilePointer();
                data.CopyBytes(@in, numBytesToCopy);
                // verify footer (checksum) matches for the incoming file we are copying
                long checksum = CodecUtil.CheckFooter(@in);
                // this is poached from CodecUtil.writeFooter, but we need to use our own checksum, not
                // data.getChecksum(), but I think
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
