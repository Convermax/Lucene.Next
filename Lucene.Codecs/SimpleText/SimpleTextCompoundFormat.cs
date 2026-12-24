using System.Globalization;
using System.Text;
using Lucene.Index;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.SimpleText;

/// <summary>
/// <para>
/// plain text compound format.
/// </para>
/// <para>
/// <b>FOR RECREATIONAL USE ONLY</b>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SimpleTextCompoundFormat : CompoundFormat
{
    /// <summary>
    /// Sole constructor.
    /// </summary>
    public SimpleTextCompoundFormat()
    {
    }

    public override CompoundDirectory GetCompoundReader(Directory dir, SegmentInfo si)
    {
        string dataFile = IndexFileNames.SegmentFileName(si.name, "", DATA_EXTENSION);
        IndexInput @in = dir.OpenInput(dataFile, IOContext.DEFAULT.WithHints(FileTypeHint.DATA));
        BytesRefBuilder scratch = new BytesRefBuilder();
        // first get to TOC:
        DecimalFormat df = new DecimalFormat(OFFSETPATTERN, DecimalFormatSymbols.GetInstance(Locale.ROOT));
        long pos = @in.Length() - TABLEPOS.length - OFFSETPATTERN.Length - 1;
        @in.Seek(pos);
        SimpleTextUtil.ReadLine(@in, scratch);
        if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), TABLEPOS))
            throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),TABLEPOS)");
        long tablePos = -1;
        try
        {
            tablePos = df.Parse(StripPrefix(scratch, TABLEPOS)).LongValue();
        }
        catch (ParseException e)
        {
            throw new CorruptIndexException("can't parse CFS trailer, got: " + scratch.Get().Utf8ToString(), @in, e);
        }

        // seek to TOC and read it
        @in.Seek(tablePos);
        SimpleTextUtil.ReadLine(@in, scratch);
        if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), TABLE))
            throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),TABLE)");
        int numEntries = int.Parse(StripPrefix(scratch, TABLE), CultureInfo.InvariantCulture);
        string[] fileNames = new string[numEntries];
        long[] startOffsets = new long[numEntries];
        long[] endOffsets = new long[numEntries];
        for (int i = 0; i < numEntries; i++)
        {
            SimpleTextUtil.ReadLine(@in, scratch);
            if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), TABLENAME))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),TABLENAME)");
            fileNames[i] = si.name + IndexFileNames.StripSegmentName(StripPrefix(scratch, TABLENAME));
            if (i > 0)
            {
                // files must be unique and in sorted order
                if (Asserts.Enabled && !(string.CompareOrdinal(fileNames[i], fileNames[i - 1]) > 0))
                    throw new InvalidOperationException("fileNames[i].CompareTo(fileNames[i-1])>0");
            }

            SimpleTextUtil.ReadLine(@in, scratch);
            if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), TABLESTART))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),TABLESTART)");
            startOffsets[i] = long.Parse(StripPrefix(scratch, TABLESTART), CultureInfo.InvariantCulture);
            SimpleTextUtil.ReadLine(@in, scratch);
            if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), TABLEEND))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),TABLEEND)");
            endOffsets[i] = long.Parse(StripPrefix(scratch, TABLEEND), CultureInfo.InvariantCulture);
        }

        return new AnonymousCompoundDirectory(fileNames, endOffsets, startOffsets, @in);
    }

    private sealed class AnonymousCompoundDirectory : CompoundDirectory
    {
        private int GetIndex(string name)
        {
            int index = Arrays.BinarySearch(fileNames, name);
            if (index < 0)
            {
                throw new FileNotFoundException("No sub-file found (fileName=" + name + " files: " + Arrays.ToString(fileNames) + ")");
            }

            return index;
        }

        public override string[] ListAll()
        {
            EnsureOpen();
            return (string[])fileNames.Clone();
        }

        public override long FileLength(string name)
        {
            EnsureOpen();
            int index = GetIndex(name);
            return endOffsets[index] - startOffsets[index];
        }

        public override IndexInput OpenInput(string name, IOContext context)
        {
            EnsureOpen();
            int index = GetIndex(name);
            return @in.Slice(name, startOffsets[index], endOffsets[index] - startOffsets[index], context);
        }

        public override void Dispose()
        {
            @in.Dispose();
        }

        public override ISet<string> GetPendingDeletions()
        {
            return Collections.EmptySet<string>();
        }

        public override void CheckIntegrity()
        {
        }

        private readonly string[] fileNames;
        private readonly long[] endOffsets;
        private readonly long[] startOffsets;
        private readonly IndexInput @in;
        public AnonymousCompoundDirectory(string[] fileNames, long[] endOffsets, long[] startOffsets, IndexInput @in)
        {
            this.fileNames = fileNames;
            this.endOffsets = endOffsets;
            this.startOffsets = startOffsets;
            this.@in = @in;
        }
    }

    public override void Write(Directory dir, SegmentInfo si, IOContext context)
    {
        string dataFile = IndexFileNames.SegmentFileName(si.name, "", DATA_EXTENSION);
        int numFiles = si.Files().Count;
        string[] names = si.Files().ToArray();
        Arrays.Sort(names);
        long[] startOffsets = new long[numFiles];
        long[] endOffsets = new long[numFiles];
        BytesRefBuilder scratch = new BytesRefBuilder();
        using (IndexOutput @out = dir.CreateOutput(dataFile, context))
        {
            for (int i = 0; i < names.Length; i++)
            {
                // write header for file
                SimpleTextUtil.Write(@out, HEADER);
                SimpleTextUtil.Write(@out, names[i], scratch);
                SimpleTextUtil.WriteNewline(@out);
                // write bytes for file
                startOffsets[i] = @out.GetFilePointer();
                using (IndexInput @in = dir.OpenInput(names[i], IOContext.READONCE))
                {
                    @out.CopyBytes(@in, @in.Length());
                }

                endOffsets[i] = @out.GetFilePointer();
            }

            long tocPos = @out.GetFilePointer();
            // write CFS table
            SimpleTextUtil.Write(@out, TABLE);
            SimpleTextUtil.Write(@out, Convert.ToString(numFiles, CultureInfo.InvariantCulture), scratch);
            SimpleTextUtil.WriteNewline(@out);
            for (int i = 0; i < names.Length; i++)
            {
                SimpleTextUtil.Write(@out, TABLENAME);
                SimpleTextUtil.Write(@out, names[i], scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, TABLESTART);
                SimpleTextUtil.Write(@out, Convert.ToString(startOffsets[i], CultureInfo.InvariantCulture), scratch);
                SimpleTextUtil.WriteNewline(@out);
                SimpleTextUtil.Write(@out, TABLEEND);
                SimpleTextUtil.Write(@out, Convert.ToString(endOffsets[i], CultureInfo.InvariantCulture), scratch);
                SimpleTextUtil.WriteNewline(@out);
            }

            DecimalFormat df = new DecimalFormat(OFFSETPATTERN, DecimalFormatSymbols.GetInstance(Locale.ROOT));
            SimpleTextUtil.Write(@out, TABLEPOS);
            SimpleTextUtil.Write(@out, df.Format(tocPos), scratch);
            SimpleTextUtil.WriteNewline(@out);
        }
    }

    // helper method to strip strip away 'prefix' from 'scratch' and return as String
    private string StripPrefix(BytesRefBuilder scratch, BytesRef prefix)
    {
        return Encoding.UTF8.GetString(scratch.Bytes(), prefix.length, scratch.Length() - prefix.length);
    }

    /// <summary>
    /// Extension of compound file
    /// </summary>
    internal static readonly string DATA_EXTENSION = "scf";
    internal static readonly BytesRef HEADER = new BytesRef("cfs entry for: ");
    internal static readonly BytesRef TABLE = new BytesRef("table of contents, size: ");
    internal static readonly BytesRef TABLENAME = new BytesRef("  filename: ");
    internal static readonly BytesRef TABLESTART = new BytesRef("    start: ");
    internal static readonly BytesRef TABLEEND = new BytesRef("    end: ");
    internal static readonly BytesRef TABLEPOS = new BytesRef("table of contents begins at offset: ");
    internal static readonly string OFFSETPATTERN;
    /// <summary>
    /// Sole constructor.
    /// </summary>
    static SimpleTextCompoundFormat()
    {
        int numDigits = Convert.ToString(long.MaxValue, CultureInfo.InvariantCulture).Length;
        char[] pattern = new char[numDigits];
        Arrays.Fill(pattern, '0');
        OFFSETPATTERN = new string(pattern);
    }
}
