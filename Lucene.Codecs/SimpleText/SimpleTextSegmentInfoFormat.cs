using System.Globalization;
using System.Text;
using Lucene.Index;
using Lucene.Search;
using Lucene.Store;
using Lucene.Util;

namespace Lucene.Codecs.SimpleText;

/// <summary>
/// <para>
/// plain text segments file format.
/// </para>
/// <para>
/// <b>FOR RECREATIONAL USE ONLY</b>
/// </para>
/// </summary>
/// <remarks>This API is experimental and might change in incompatible ways in the next release.</remarks>
public class SimpleTextSegmentInfoFormat : SegmentInfoFormat
{
    internal static readonly BytesRef SiVersion = new BytesRef("    version ");
    internal static readonly BytesRef SiMinVersion = new BytesRef("    min version ");
    internal static readonly BytesRef SiDoccount = new BytesRef("    number of documents ");
    internal static readonly BytesRef SiUsecompound = new BytesRef("    uses compound file ");
    internal static readonly BytesRef SiHasBlocks = new BytesRef("    has blocks ");
    internal static readonly BytesRef SiNumDiag = new BytesRef("    diagnostics ");
    internal static readonly BytesRef SiDiagKey = new BytesRef("      key ");
    internal static readonly BytesRef SiDiagValue = new BytesRef("      value ");
    internal static readonly BytesRef SiNumAtt = new BytesRef("    attributes ");
    internal static readonly BytesRef SiAttKey = new BytesRef("      key ");
    internal static readonly BytesRef SiAttValue = new BytesRef("      value ");
    internal static readonly BytesRef SiNumFiles = new BytesRef("    files ");
    internal static readonly BytesRef SiFile = new BytesRef("      file ");
    internal static readonly BytesRef SiId = new BytesRef("    id ");
    internal static readonly BytesRef SiSort = new BytesRef("    sort ");
    internal static readonly BytesRef SiSortType = new BytesRef("      type ");
    internal static readonly BytesRef SiSortName = new BytesRef("      name ");
    internal static readonly BytesRef SiSortBytes = new BytesRef("      bytes ");
    public static readonly string SiExtension = "si";
    public override SegmentInfo Read(Directory directory, string segmentName, byte[] segmentID, IOContext context)
    {
        BytesRefBuilder scratch = new BytesRefBuilder();
        string segFileName = IndexFileNames.SegmentFileName(segmentName, "", SimpleTextSegmentInfoFormat.SiExtension);
        using (ChecksumIndexInput input = directory.OpenChecksumInput(segFileName))
        {
            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SiVersion))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_VERSION)");
            Version version;
            try
            {
                version = Version.Parse(ReadString(SiVersion.length, scratch));
            }
            catch (ParseException pe)
            {
                throw new CorruptIndexException("unable to parse version string: " + pe.GetMessage(), input, pe);
            }

            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SiMinVersion))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_MIN_VERSION)");
            Version minVersion;
            try
            {
                string versionString = ReadString(SiMinVersion.length, scratch);
                if (versionString.Equals("null"))
                {
                    minVersion = null;
                }
                else
                {
                    minVersion = Version.Parse(versionString);
                }
            }
            catch (ParseException pe)
            {
                throw new CorruptIndexException("unable to parse version string: " + pe.GetMessage(), input, pe);
            }

            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SiDoccount))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_DOCCOUNT)");
            int docCount = int.Parse(ReadString(SiDoccount.length, scratch), CultureInfo.InvariantCulture);
            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SiUsecompound))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_USECOMPOUND)");
            bool isCompoundFile = bool.Parse(ReadString(SiUsecompound.length, scratch));
            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SiHasBlocks))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_HAS_BLOCKS)");
            bool hasBlocks = bool.Parse(ReadString(SiHasBlocks.length, scratch));
            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SiNumDiag))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_NUM_DIAG)");
            int numDiag = int.Parse(ReadString(SiNumDiag.length, scratch), CultureInfo.InvariantCulture);
            Dictionary<string, string> diagnostics = new Dictionary<string, string>(numDiag);
            for (int i = 0; i < numDiag; i++)
            {
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SiDiagKey))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_DIAG_KEY)");
                string key = ReadString(SiDiagKey.length, scratch);
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SiDiagValue))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_DIAG_VALUE)");
                string value = ReadString(SiDiagValue.length, scratch);
                diagnostics.Put(key, value);
            }

            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SiNumAtt))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_NUM_ATT)");
            int numAtt = int.Parse(ReadString(SiNumAtt.length, scratch), CultureInfo.InvariantCulture);
            Dictionary<string, string> attributes = new Dictionary<string, string>(numAtt);
            for (int i = 0; i < numAtt; i++)
            {
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SiAttKey))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_ATT_KEY)");
                string key = ReadString(SiAttKey.length, scratch);
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SiAttValue))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_ATT_VALUE)");
                string value = ReadString(SiAttValue.length, scratch);
                attributes.Put(key, value);
            }

            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SiNumFiles))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_NUM_FILES)");
            int numFiles = int.Parse(ReadString(SiNumFiles.length, scratch), CultureInfo.InvariantCulture);
            HashSet<string> files = new HashSet<string>(numFiles);
            for (int i = 0; i < numFiles; i++)
            {
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SiFile))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_FILE)");
                string fileName = ReadString(SiFile.length, scratch);
                files.Add(fileName);
            }

            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SiId))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_ID)");
            byte[] id = SimpleTextUtil.FromBytesRefString(ReadString(SiId.length, scratch)).bytes;
            if (!Arrays.Equals(segmentID, id))
            {
                throw new CorruptIndexException("file mismatch, expected: " + StringHelper.IdToString(segmentID) + ", got: " + StringHelper.IdToString(id), input);
            }

            SimpleTextUtil.ReadLine(input, scratch);
            if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SiSort))
                throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_SORT)");
            int numSortFields = int.Parse(ReadString(SiSort.length, scratch), CultureInfo.InvariantCulture);
            SortField[] sortField = new SortField[numSortFields];
            for (int i = 0; i < numSortFields; ++i)
            {
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SiSortName))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_SORT_NAME)");
                string provider = ReadString(SiSortName.length, scratch);
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SiSortType))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_SORT_TYPE)");
                SimpleTextUtil.ReadLine(input, scratch);
                if (Asserts.Enabled && !StringHelper.StartsWith(scratch.Get(), SiSortBytes))
                    throw new InvalidOperationException("StringHelper.StartsWith(scratch.Get(),SI_SORT_BYTES)");
                BytesRef serializedSort = SimpleTextUtil.FromBytesRefString(ReadString(SiSortBytes.length, scratch));
                ByteArrayDataInput bytes = new ByteArrayDataInput(serializedSort.bytes, serializedSort.offset, serializedSort.length);
                sortField[i] = SortFieldProvider.ForName(provider).ReadSortField(bytes);
                if (Asserts.Enabled && !bytes.Eof())
                    throw new InvalidOperationException("bytes.Eof()");
            }

            Sort indexSort;
            if (sortField.Length == 0)
            {
                indexSort = null;
            }
            else
            {
                indexSort = new Sort(sortField);
            }

            SimpleTextUtil.CheckFooter(input);
            SegmentInfo info = new SegmentInfo(directory, version, minVersion, segmentName, docCount, isCompoundFile, hasBlocks, null, diagnostics, id, attributes, indexSort);
            info.SetFiles(files);
            return info;
        }
    }

    private string ReadString(int offset, BytesRefBuilder scratch)
    {
        return Encoding.UTF8.GetString(scratch.Bytes(), offset, scratch.Length() - offset);
    }

    public override void Write(Directory dir, SegmentInfo si, IOContext ioContext)
    {
        string segFileName = IndexFileNames.SegmentFileName(si.name, "", SimpleTextSegmentInfoFormat.SiExtension);
        using (IndexOutput output = dir.CreateOutput(segFileName, ioContext))
        {
            // Only add the file once we've successfully created it, else IFD assert can trip:
            si.AddFile(segFileName);
            BytesRefBuilder scratch = new BytesRefBuilder();
            SimpleTextUtil.Write(output, SiVersion);
            SimpleTextUtil.Write(output, si.GetVersion().ToString(), scratch);
            SimpleTextUtil.WriteNewline(output);
            SimpleTextUtil.Write(output, SiMinVersion);
            if (si.GetMinVersion() == null)
            {
                SimpleTextUtil.Write(output, "null", scratch);
            }
            else
            {
                SimpleTextUtil.Write(output, si.GetMinVersion().ToString(), scratch);
            }

            SimpleTextUtil.WriteNewline(output);
            SimpleTextUtil.Write(output, SiDoccount);
            SimpleTextUtil.Write(output, Convert.ToString(si.MaxDoc(), CultureInfo.InvariantCulture), scratch);
            SimpleTextUtil.WriteNewline(output);
            SimpleTextUtil.Write(output, SiUsecompound);
            SimpleTextUtil.Write(output, JavaText.Format(si.GetUseCompoundFile()), scratch);
            SimpleTextUtil.WriteNewline(output);
            SimpleTextUtil.Write(output, SiHasBlocks);
            SimpleTextUtil.Write(output, JavaText.Format(si.GetHasBlocks()), scratch);
            SimpleTextUtil.WriteNewline(output);
            IDictionary<string, string> diagnostics = si.GetDiagnostics();
            int numDiagnostics = diagnostics == null ? 0 : diagnostics.Count;
            SimpleTextUtil.Write(output, SiNumDiag);
            SimpleTextUtil.Write(output, Convert.ToString(numDiagnostics, CultureInfo.InvariantCulture), scratch);
            SimpleTextUtil.WriteNewline(output);
            if (numDiagnostics > 0)
            {
                foreach (KeyValuePair<string, string> diagEntry in diagnostics.EntrySet())
                {
                    SimpleTextUtil.Write(output, SiDiagKey);
                    SimpleTextUtil.Write(output, diagEntry.GetKey(), scratch);
                    SimpleTextUtil.WriteNewline(output);
                    SimpleTextUtil.Write(output, SiDiagValue);
                    SimpleTextUtil.Write(output, diagEntry.GetValue(), scratch);
                    SimpleTextUtil.WriteNewline(output);
                }
            }

            IDictionary<string, string> attributes = si.GetAttributes();
            SimpleTextUtil.Write(output, SiNumAtt);
            SimpleTextUtil.Write(output, Convert.ToString(attributes.Count, CultureInfo.InvariantCulture), scratch);
            SimpleTextUtil.WriteNewline(output);
            foreach (KeyValuePair<string, string> attEntry in attributes.EntrySet())
            {
                SimpleTextUtil.Write(output, SiAttKey);
                SimpleTextUtil.Write(output, attEntry.GetKey(), scratch);
                SimpleTextUtil.WriteNewline(output);
                SimpleTextUtil.Write(output, SiAttValue);
                SimpleTextUtil.Write(output, attEntry.GetValue(), scratch);
                SimpleTextUtil.WriteNewline(output);
            }

            ISet<string> files = si.Files();
            int numFiles = files == null ? 0 : files.Count;
            SimpleTextUtil.Write(output, SiNumFiles);
            SimpleTextUtil.Write(output, Convert.ToString(numFiles, CultureInfo.InvariantCulture), scratch);
            SimpleTextUtil.WriteNewline(output);
            if (numFiles > 0)
            {
                foreach (string fileName in files)
                {
                    SimpleTextUtil.Write(output, SiFile);
                    SimpleTextUtil.Write(output, fileName, scratch);
                    SimpleTextUtil.WriteNewline(output);
                }
            }

            SimpleTextUtil.Write(output, SiId);
            SimpleTextUtil.Write(output, new BytesRef(si.GetId()).ToString(), scratch);
            SimpleTextUtil.WriteNewline(output);
            Sort indexSort = si.GetIndexSort();
            SimpleTextUtil.Write(output, SiSort);
            int numSortFields = indexSort == null ? 0 : indexSort.GetSort().Length;
            SimpleTextUtil.Write(output, Convert.ToString(numSortFields, CultureInfo.InvariantCulture), scratch);
            SimpleTextUtil.WriteNewline(output);
            for (int i = 0; i < numSortFields; ++i)
            {
                SortField sortField = indexSort.GetSort()[i];
                IIndexSorter sorter = sortField.GetIndexSorter();
                if (sorter == null)
                {
                    throw new InvalidOperationException("Cannot serialize sort " + sortField);
                }

                SimpleTextUtil.Write(output, SiSortName);
                SimpleTextUtil.Write(output, sorter.GetProviderName(), scratch);
                SimpleTextUtil.WriteNewline(output);
                SimpleTextUtil.Write(output, SiSortType);
                SimpleTextUtil.Write(output, sortField.ToString(), scratch);
                SimpleTextUtil.WriteNewline(output);
                SimpleTextUtil.Write(output, SiSortBytes);
                BytesRefOutput b = new BytesRefOutput();
                SortFieldProvider.Write(sortField, b);
                SimpleTextUtil.Write(output, b.bytes.Get().ToString(), scratch);
                SimpleTextUtil.WriteNewline(output);
            }

            SimpleTextUtil.WriteChecksum(output, scratch);
        }
    }

    internal class BytesRefOutput : DataOutput
    {
        internal readonly BytesRefBuilder bytes = new BytesRefBuilder();
        public override void WriteByte(byte b)
        {
            bytes.Append(b);
        }

        public override void WriteBytes(byte[] b, int offset, int length)
        {
            bytes.Append(b, offset, length);
        }
    }
}
